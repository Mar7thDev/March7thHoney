using March7thHoney.Data;
using March7thHoney.Data.Excel;
using March7thHoney.Database;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.GameServer.Server.Packet.Send.ContentPackage;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity;

public partial class ActivityManager
{
    // EarlyAccessModule.SwitchContent transfers with SceneIdentifier.content_id. Querying a panel must
    // never accept its guide. Only a successful, explicitly selected transfer does so.
    private int? _transferring;
    private ContentPackageData? _published;

    public uint CurrentContentId => (uint)(_transferring ?? Data.CurrentContentId);

    private bool Released(int id, HashSet<int> path)
    {
        if (!path.Add(id) || !GameData.ContentAccess.TryGetValue(id, out var rule)) return false;
        var released = rule.ReleaseMissions.All(MainFinished) && rule.ParentPackages.All(parent => Released(parent, path));
        path.Remove(id);
        return released;
    }

    private bool MainFinished(int id) => Player.MissionManager?.GetMainMissionStatus(id) == MissionPhaseEnum.Finish;

    public ContentPackageStatus GetPackageStatus(int id) =>
        GameData.ContentPackageConfigData.TryGetValue(id, out var package) ? Status(package) : ContentPackageStatus.None;

    private ContentPackageStatus Status(ContentPackageConfigExcel package)
    {
        if (!GameData.ContentAccess.TryGetValue(package.ContentID, out var rule))
            return ContentPackageStatus.Finished;
        if (!Player.MissionEnabled || Released(package.ContentID, [])) return ContentPackageStatus.Release;
        if (package.MainMissionIDList.Count > 0 && package.MainMissionIDList.All(MainFinished))
            return ContentPackageStatus.Finished;
        if (Player.Data.Level < rule.Level || !rule.Prerequisites.All(MainFinished) ||
            (package.ActivityModuleID != 0 && !MissionManager.IsActivityModuleScheduled(package.ActivityModuleID)))
            return ContentPackageStatus.None;
        if (package.MainMissionIDList.Any(id => Player.MissionManager?.GetMainMissionStatus(id)
                is MissionPhaseEnum.Accept or MissionPhaseEnum.Finish) || package.ContentID == CurrentContentId)
            return ContentPackageStatus.Doing;
        return ContentPackageStatus.Init;
    }

    private ContentPackageData Snapshot()
    {
        var data = new ContentPackageData();
        foreach (var package in GameData.ContentPackageConfigData.Values.OrderBy(x => x.ContentID))
        {
            var status = Status(package);
            if (CurrentContentId == package.ContentID && status == ContentPackageStatus.Doing)
                data.CurContentId = CurrentContentId;
            data.ContentPackageList.Add(new ContentPackageInfo { ContentId = (uint)package.ContentID, Status = status });
        }
        return data;
    }

    public ContentPackageData ContentPackages()
    {
        // A story prerequisite can finish while offline. Reconcile the saved content before the
        // scene serializer publishes the same selection, including on the first login snapshot.
        var next = Snapshot();
        if (_transferring != null) return next;
        if (Data.CurrentContentId != next.CurContentId)
        {
            Data.CurrentContentId = (int)next.CurContentId;
            DatabaseHelper.MarkDirty(Player.Uid);
        }
        _published = next;
        return next;
    }

    public async ValueTask RefreshContentPackages()
    {
        if (_published == null || _transferring != null) return;
        var previous = _published;
        var next = ContentPackages();
        if (!previous.Equals(next))
            await Player.SendPacket(new PacketContentPackageSyncDataScNotify(next));
    }

    private bool CanTransfer(ContentPackageConfigExcel package, int entryId)
    {
        var status = Status(package);
        if (status == ContentPackageStatus.None || Player.BattleInstance != null ||
            !GameData.MapEntranceData.TryGetValue(entryId, out var entry)) return false;
        if (package.InitEntranceID == entryId) return true;
        if (status == ContentPackageStatus.Init && package.InitEntranceID != 0) return false;
        if (package.AfterGuideEntranceID == entryId) return true;
        // The client can prefer a running sub's waypoint over the package's default landing point.
        return Player.MissionManager?.GetRunningSubMissionList().Any(s =>
            package.MainMissionIDList.Contains(s.MainMissionID) &&
            (s.WayPointFloorID == entry.FloorID || s.LevelFloorID == entry.FloorID)) == true;
    }

    public async ValueTask<(bool Success, bool IsOverMap)> TransferContent(uint contentId, int entryId,
        int teleportId, int storyLineId, bool mapTransfer)
    {
        if (contentId > int.MaxValue || _transferring != null) return (false, false);
        ContentPackageConfigExcel? package = null;
        if (contentId != 0 && (!GameData.ContentPackageConfigData.TryGetValue((int)contentId, out package) ||
            !CanTransfer(package, entryId)))
        {
            // Only the start of a guide is bound to its entrance. With a released, finished or running package the
            // same id merely accompanies an ordinary map transfer.
            if (package == null || Status(package) is ContentPackageStatus.None or ContentPackageStatus.Init ||
                Player.BattleInstance != null) return (false, false);
            package = null;
        }
        var prior = Data.CurrentContentId;
        var early = package != null && Status(package) is ContentPackageStatus.Init or ContentPackageStatus.Doing;
        _transferring = early ? (int)contentId : 0;
        (bool Success, bool IsOverMap) result;
        try
        {
            result = await Player.TryEnterScene(entryId, teleportId, true, storyLineId, mapTransfer);
            if (!result.Success) return result;
            Data.CurrentContentId = _transferring.Value;
            if (prior != Data.CurrentContentId) DatabaseHelper.MarkDirty(Player.Uid);
        }
        finally
        {
            _transferring = null;
        }

        if (early && package?.MainMissionIDList is { Count: > 0 } ids && Player.MissionManager is { Enabled: true } missions)
        {
            var running = ids.FirstOrDefault(id => missions.GetMainMissionStatus(id) == MissionPhaseEnum.Accept);
            var guide = ids[0];
            if (running == 0 && missions.GetMainMissionStatus(guide) is MissionPhaseEnum.None or MissionPhaseEnum.Prepared &&
                missions.IsMainMissionScheduled(guide) && GameData.MainMissionData.TryGetValue(guide, out var main) &&
                main.MissionInfo.StartSubMissionList.Count > 0 && main.MissionInfo.StartSubMissionList.All(GameData.SubMissionInfoData.ContainsKey))
            {
                await missions.AcceptMainMission(guide);
                if (missions.GetMainMissionStatus(guide) == MissionPhaseEnum.Accept) running = guide;
            }
            if (running > 0) await missions.SetTrackingMainMissionId(running);
        }
        await RefreshContentPackages();
        return (true, result.IsOverMap || prior != Data.CurrentContentId);
    }
}
