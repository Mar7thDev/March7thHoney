using March7thHoney.Data;
using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Database.Quests;
using March7thHoney.Database.Scene;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Server.Packet.Send.PlayerSync;
using March7thHoney.GameServer.Server.Packet.Send.Scene;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Mission;

/// <summary>
///     Main missions with replayable endings (5.0: 2065000, 2065004, 2065008). Their subs carry a SubMissionType:
///     a Checkpoint is the talk with the choice, Endings close a branch, and Bridges are everything between. Every
///     ending leads to a sub that opens the ending page (GotoID 50000). There the player either goes back to a
///     checkpoint that was finished before, or settles one of the endings reached so far, which finishes the
///     MainMissionSettleRewindEnding sub of that ending and lets the main run on to its closing talk.
/// </summary>
/// <remarks>
///     Read from the 4.8.51 client (MissionModule._SendRewindRequest, GetMainMissionRewindData): both requests name a
///     sub that was finished in any pass, a settled main can no longer be rewound or settled again, and the page
///     draws its nodes from the ever-finished list and the settled ending in NFCOPPNAMEM. What the server puts back
///     is not visible in the client. Here it is the state the rewind subs own at the time the checkpoint was
///     finished: their phases, the main's custom values, the floor saved values their finish actions write, and the
///     saved state of their groups.
/// </remarks>
public partial class MissionManager
{
    private static bool IsRewindMain(MainMissionExcel main)
    {
        return main.MissionInfo?.SubMissionList.Any(IsRewindSub) == true;
    }

    private static bool IsRewindSub(SubMissionInfo sub)
    {
        return sub.SubMissionType != SubMissionTypeEnum.None;
    }

    /// <summary>
    ///     The rewind info the client keeps per main; null for a main without rewind subs. A rewind main needs the
    ///     message even while it is empty: the client refuses to open the ending page without it.
    /// </summary>
    public NFCOPPNAMEM? BuildRewindInfo(int mainMissionId)
    {
        if (!GameData.MainMissionData.TryGetValue(mainMissionId, out var main) || !IsRewindMain(main)) return null;

        // GLKBOFGOKCD is the settled ending, LFPKHHMLEAL the rewind subs finished in any pass.
        var info = new NFCOPPNAMEM { GLKBOFGOKCD = (uint)GetSettledRewindEnding(mainMissionId) };
        if (Data.MainMissionRewinds.TryGetValue(mainMissionId, out var record))
            info.LFPKHHMLEAL.AddRange(record.EverFinishedSubMissionIds.Select(id => (uint)id));
        return info;
    }

    /// <summary>The ending sub the main was settled with, 0 when it is still open.</summary>
    public int GetSettledRewindEnding(int mainMissionId)
    {
        return Data.MainMissionRewinds.TryGetValue(mainMissionId, out var record)
            ? record.SettledEndingSubMissionId
            : 0;
    }

    private void ForgetRewind(int mainMissionId)
    {
        if (Data.MainMissionRewinds.TryRemove(mainMissionId, out _)) MarkDirty();
    }

    private void NoteRewindSubFinished(MainMissionExcel main, SubMissionInfo? sub, MissionSync sync)
    {
        if (sub == null || !IsRewindSub(sub)) return;

        var record = CopyRewindRecord(main.MainMissionID);
        if (!record.EverFinishedSubMissionIds.Contains(sub.ID)) record.EverFinishedSubMissionIds.Add(sub.ID);
        if (sub.SubMissionType == SubMissionTypeEnum.Rewind_Checkpoint)
            record.Checkpoints[sub.ID] = CaptureCheckpoint(main, sub);
        Data.MainMissionRewinds[main.MainMissionID] = record;
        MarkDirty();

        MissionSyncBuilder.AttachRewindInfo(sync, main.MainMissionID, BuildRewindInfo(main.MainMissionID));
    }

    private MissionRewindRecord CopyRewindRecord(int mainMissionId)
    {
        if (!Data.MainMissionRewinds.TryGetValue(mainMissionId, out var record)) return new MissionRewindRecord();
        return new MissionRewindRecord
        {
            SettledEndingSubMissionId = record.SettledEndingSubMissionId,
            EverFinishedSubMissionIds = [.. record.EverFinishedSubMissionIds],
            Checkpoints = new Dictionary<int, MissionRewindCheckpoint>(record.Checkpoints)
        };
    }

    #region Checkpoints

    private MissionRewindCheckpoint CaptureCheckpoint(MainMissionExcel main, SubMissionInfo checkpointSub)
    {
        var checkpoint = new MissionRewindCheckpoint();
        var rewindSubs = main.MissionInfo.SubMissionList.Where(IsRewindSub).ToList();
        foreach (var sub in rewindSubs)
        {
            if (sub.ID == checkpointSub.ID) continue;
            switch (Data.GetSubMissionStatus(sub.ID))
            {
                case MissionPhaseEnum.Finish:
                    checkpoint.FinishedSubMissionIds.Add(sub.ID);
                    break;
                case MissionPhaseEnum.Accept:
                    checkpoint.RunningSubMissionIds.Add(sub.ID);
                    break;
                case MissionPhaseEnum.Cancel:
                    checkpoint.CancelledSubMissionIds.Add(sub.ID);
                    break;
            }
        }

        // The choice made at the checkpoint itself is what the rewind undoes.
        foreach (var value in GetMainMissionCustomValues(main.MainMissionID))
            if (checkpointSub.CustomValueList?.Contains(value.Key) != true)
                checkpoint.CustomValues.Add(CopyCustomValue(value, value.CustomValue));

        var scene = Player.SceneData;
        if (scene == null) return checkpoint;

        foreach (var (floorId, key) in rewindSubs.SelectMany(RewindFloorValues))
        {
            if (!scene.FloorSavedData.TryGetValue(floorId, out var saved) ||
                !saved.TryGetValue(key, out var value)) continue;
            if (!checkpoint.FloorSavedValues.TryGetValue(floorId, out var values))
                checkpoint.FloorSavedValues[floorId] = values = [];
            values[key] = value;
        }

        foreach (var (floorId, groupId) in rewindSubs.SelectMany(RewindGroups).Distinct())
        {
            var state = new MissionRewindGroupState { FloorId = floorId, GroupId = groupId };
            if (scene.GroupPropertyData.TryGetValue(floorId, out var properties) &&
                properties.TryGetValue(groupId, out var groupProperties))
                state.Properties = new Dictionary<string, int>(groupProperties);
            if (scene.ScenePropData.TryGetValue(floorId, out var props) &&
                props.TryGetValue(groupId, out var groupProps))
                state.Props = groupProps.Select(CopyProp).ToList();
            state.DefeatedMonsters = scene.DefeatedMonsters
                .Where(row => row.FloorId == floorId && row.GroupId == groupId).ToList();

            if (state.Properties.Count > 0 || state.Props.Count > 0 || state.DefeatedMonsters.Count > 0)
                checkpoint.Groups.Add(state);
        }

        return checkpoint;
    }

    /// <summary>RewindSubMissionRestoreCheckpointCsReq: puts the main back to where the checkpoint talk is open.</summary>
    public async ValueTask<Retcode> RestoreRewindCheckpoint(int subMissionId)
    {
        var retcode = CheckRewindRequest(subMissionId, SubMissionTypeEnum.Rewind_Checkpoint, out var main,
            out var record);
        if (retcode != Retcode.RetSucc) return retcode;
        if (!record!.Checkpoints.TryGetValue(subMissionId, out var checkpoint)) return Retcode.RetMissionNotFinish;

        var mainId = main!.MainMissionID;
        var rewindSubs = main.MissionInfo.SubMissionList.Where(IsRewindSub).ToList();
        var sync = new MissionSync();
        var accept = new List<int> { subMissionId };
        var changed = new List<SubMissionInfo>();
        foreach (var sub in rewindSubs)
        {
            var current = Data.GetSubMissionStatus(sub.ID);
            var target = sub.ID == subMissionId || checkpoint.RunningSubMissionIds.Contains(sub.ID)
                ? MissionPhaseEnum.Accept
                : checkpoint.FinishedSubMissionIds.Contains(sub.ID)
                    ? MissionPhaseEnum.Finish
                    : checkpoint.CancelledSubMissionIds.Contains(sub.ID)
                        ? MissionPhaseEnum.Cancel
                        : MissionPhaseEnum.None;
            if (current == target) continue;

            changed.Add(sub);
            if (target == MissionPhaseEnum.Finish)
            {
                // Another branch is open now and this one was played in an earlier pass.
                Data.SetSubMissionStatus(sub.ID, MissionPhaseEnum.Finish);
                Data.SubMissionProgressDict[sub.ID] = sub.Progress;
                sync.MissionList.Add(new Proto.Mission
                {
                    Id = (uint)sub.ID,
                    Status = MissionStatus.MissionFinish,
                    Progress = (uint)sub.Progress
                });
                continue;
            }

            Data.SetSubMissionStatus(sub.ID,
                target == MissionPhaseEnum.Cancel ? MissionPhaseEnum.Cancel : MissionPhaseEnum.None);
            Data.SubMissionProgressDict.TryRemove(sub.ID, out _);
            MissionSyncBuilder.NoteResetSub(sync, sub.ID);
            if (target == MissionPhaseEnum.Accept && sub.ID != subMissionId) accept.Add(sub.ID);
        }

        RestoreCustomValues(mainId, checkpoint, sync);
        await RestoreWorldState(rewindSubs, checkpoint);

        // Accepted last, so the tasks of these subs already see the restored values.
        foreach (var id in accept) MissionSyncBuilder.Merge(sync, await AcceptSubMission(id, false, false));

        MissionSyncBuilder.AttachRewindInfo(sync, mainId, BuildRewindInfo(mainId));
        MarkDirty();
        RefreshSubMissionSync(sync);
        await Player.SendPacket(new PacketPlayerSyncScNotify(sync));
        await ReloadRewindGroups(changed);
        if (Player.StoryLineManager != null) await Player.StoryLineManager.EvaluateTransitions();
        return Retcode.RetSucc;
    }

    private void RestoreCustomValues(int mainMissionId, MissionRewindCheckpoint checkpoint, MissionSync sync)
    {
        var current = GetMainMissionCustomValues(mainMissionId);
        if (current.Count == 0) return;

        // The client only overwrites the values a sync lists, so one that was not set yet goes back to 0 instead of
        // being dropped. 0 is the unset entry of every ValidValueParamList of these mains.
        var restored = current.Select(value => CopyCustomValue(value, checkpoint.CustomValues.Find(stored =>
            stored.Key == value.Key && (value.Key.Length > 0 || stored.Index == value.Index))?.CustomValue ?? 0)).ToList();
        Data.MainMissionCustomValues[mainMissionId] = restored;
        MissionSyncBuilder.AttachCustomValues(sync, mainMissionId, restored);
    }

    private async ValueTask RestoreWorldState(List<SubMissionInfo> rewindSubs, MissionRewindCheckpoint checkpoint)
    {
        var scene = Player.SceneData;
        if (scene == null) return;

        var currentFloorKeys = new HashSet<string>();
        foreach (var (floorId, key) in rewindSubs.SelectMany(RewindFloorValues).Distinct())
        {
            scene.FloorSavedData.TryGetValue(floorId, out var saved);
            if (checkpoint.FloorSavedValues.TryGetValue(floorId, out var values) &&
                values.TryGetValue(key, out var value))
            {
                if (saved == null) scene.FloorSavedData[floorId] = saved = [];
                saved[key] = value;
            }
            else
            {
                saved?.Remove(key);
            }

            if (Player.SceneInstance?.FloorId == floorId) currentFloorKeys.Add(key);
        }

        foreach (var (floorId, groupId) in rewindSubs.SelectMany(RewindGroups).Distinct())
        {
            var state = checkpoint.Groups.Find(group => group.FloorId == floorId && group.GroupId == groupId);

            if (scene.GroupPropertyData.TryGetValue(floorId, out var properties)) properties.Remove(groupId);
            if (state?.Properties.Count > 0)
            {
                if (properties == null) scene.GroupPropertyData[floorId] = properties = [];
                properties[groupId] = new Dictionary<string, int>(state.Properties);
            }

            if (scene.ScenePropData.TryGetValue(floorId, out var props)) props.Remove(groupId);
            if (state?.Props.Count > 0)
            {
                if (props == null) scene.ScenePropData[floorId] = props = [];
                props[groupId] = state.Props.Select(CopyProp).ToList();
            }

            // A mission fight stays defeated for good, so the replayed branch would have nobody to fight.
            scene.DefeatedMonsters.RemoveAll(row => row.FloorId == floorId && row.GroupId == groupId &&
                                                    state?.DefeatedMonsters.Exists(kept =>
                                                        kept.InstId == row.InstId &&
                                                        kept.DimensionId == row.DimensionId) != true);
        }

        if (currentFloorKeys.Count == 0) return;
        var update = Player.SceneInstance!.BuildClientFloorSavedData()
            .Where(pair => currentFloorKeys.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);
        if (update.Count > 0) await Player.SendPacket(new PacketUpdateFloorSavedValueNotify(update, Player));
    }

    /// <summary>
    ///     Rebuilds the groups of the given subs on the current floor. A loaded group is only dropped when its unload
    ///     condition turns true, which going back from "running" to "not accepted" does not do.
    /// </summary>
    private async ValueTask ReloadRewindGroups(List<SubMissionInfo> subs)
    {
        var scene = Player.SceneInstance;
        if (scene?.EntityLoader == null) return;

        foreach (var (floorId, groupId) in subs.SelectMany(RewindGroups).Distinct())
            if (floorId == scene.FloorId)
                await scene.EntityLoader.UnloadGroup(groupId);

        await scene.SyncGroupInfo();
        await LoadRunningMissionGroupsForCurrentFloor();
        await EnsureRunningKillMonsterTargetsVisible();
        await EnsureRunningFiveDimEntryPropsOpen();
    }

    /// <summary>The floor saved values the sub's own finish actions write.</summary>
    private static IEnumerable<(int FloorId, string Key)> RewindFloorValues(SubMissionInfo sub)
    {
        foreach (var action in sub.FinishActionList ?? [])
        {
            if (action.FinishActionType != FinishActionTypeEnum.SetFloorSavedValue) continue;
            var text = action.FinishActionParaString; // plane, floor, key, value
            if (text.Count >= 4 && int.TryParse(text[1], out var floorId)) yield return (floorId, text[2]);
        }
    }

    /// <summary>The groups the sub is played in, and the puzzle group a group-property step waits for.</summary>
    private static IEnumerable<(int FloorId, int GroupId)> RewindGroups(SubMissionInfo sub)
    {
        foreach (var groupId in sub.GroupIDList ?? []) yield return (sub.LevelFloorID, groupId);
        if (sub.ParamInt1 > 0 && sub.ParamStr1.StartsWith("SGP_", StringComparison.Ordinal))
            yield return (sub.LevelFloorID, sub.ParamInt1);
    }

    private static MissionCustomValueRecord CopyCustomValue(MissionCustomValueRecord source, uint value)
    {
        return new MissionCustomValueRecord { Index = source.Index, Key = source.Key, CustomValue = value };
    }

    private static ScenePropData CopyProp(ScenePropData source)
    {
        return new ScenePropData { PropId = source.PropId, State = source.State };
    }

    #endregion

    #region Endings

    /// <summary>RewindSubMissionSettleEndingCsReq: fixes the ending the main closes with.</summary>
    public async ValueTask<Retcode> SettleRewindEnding(int subMissionId)
    {
        var retcode = CheckRewindRequest(subMissionId, SubMissionTypeEnum.Rewind_Ending, out var main, out _);
        if (retcode != Retcode.RetSucc) return retcode;

        var mainId = main!.MainMissionID;
        var record = CopyRewindRecord(mainId);
        record.SettledEndingSubMissionId = subMissionId;
        Data.MainMissionRewinds[mainId] = record;
        var sync = new MissionSync();
        var changedChoice = RestoreSettledChoices(main, subMissionId, sync);
        MarkDirty();

        await HandleFinishType(MissionFinishTypeEnum.MainMissionSettleRewindEnding);
        if (changedChoice) await NotifyMissionCustomValueChange();

        // Nothing can be replayed any more. The step that points at the ending page has no finish type in 2065004
        // and 2065008, and the player may also settle in the middle of a replayed branch, so close what is left.
        var closed = main.MissionInfo.SubMissionList
            .Where(sub => IsRewindSub(sub) && Data.GetSubMissionStatus(sub.ID) == MissionPhaseEnum.Accept).ToList();
        foreach (var sub in closed) CloseRewindSub(sub.ID, sync);
        MissionSyncBuilder.AttachRewindInfo(sync, mainId, BuildRewindInfo(mainId));
        await Player.SendPacket(new PacketPlayerSyncScNotify(sync));
        if (closed.Count > 0) await ReloadRewindGroups(closed);
        return Retcode.RetSucc;
    }

    // A settled ending can be from an earlier playthrough. The current custom values then describe
    // the last replay, while town groups 353 and 355 read the selected ending's choice. Follow the
    // unique predecessor chain without accepting any of its steps or paying any of its rewards.
    private bool RestoreSettledChoices(MainMissionExcel main, int ending, MissionSync sync)
    {
        if (main.MainMissionID is not (2065000 or 2065004 or 2065008)) return false;
        var choices = new Dictionary<string, uint>();
        var visited = new HashSet<int>();
        var id = ending;
        while (visited.Add(id) && GetSubMissionInfo(id) is { } step && step.MainMissionID == main.MainMissionID)
        {
            if (step.TakeType == SubMissionTakeTypeEnum.AnySequence && step.TakeParamIntList is [var previous])
            {
                id = previous;
                continue;
            }
            if (step.TakeType != SubMissionTakeTypeEnum.CustomValue ||
                step.TakeParamStrList is not [var key, var choice, var prerequisite] ||
                !uint.TryParse(choice, out var value) || !int.TryParse(prerequisite, out id)) break;
            choices.TryAdd(key, value);
        }
        if (choices.Count == 0) return false;

        var current = GetMainMissionCustomValues(main.MainMissionID);
        var updates = new List<MissionCustomValue>();
        foreach (var slot in main.MissionInfo.MissionCustomValueList)
        {
            // A nested choice is unset when the settled route never reaches its checkpoint.
            if (string.IsNullOrEmpty(slot.Name) || slot.Index < 0) continue;
            var value = choices.GetValueOrDefault(slot.Name);
            if ((current.FirstOrDefault(item => item.Key == slot.Name)?.CustomValue ?? 0) == value) continue;
            updates.Add(new MissionCustomValue { BGDFHBAANLB = slot.Name, Index = (uint)slot.Index, CustomValue = value });
        }
        if (updates.Count == 0) return false;
        UpsertCustomValues(main.MainMissionID, updates);
        MissionSyncBuilder.AttachCustomValues(sync, main.MainMissionID, Data.MainMissionCustomValues[main.MainMissionID]);
        return true;
    }

    /// <summary>
    ///     Whether the sub belongs to an ending the settled main did not take: the settle step of another ending, what
    ///     only follows from such a step, or a rewind sub that was never played. Finishing the main leaves these
    ///     unfinished, because the client's route page tells endings apart by finished subs (ByFinishSubMission).
    /// </summary>
    private bool IsUnchosenEndingSub(int subMissionId)
    {
        if (!GameData.SubMissionInfoData.TryGetValue(subMissionId, out var data) || data.SubMissionInfo == null)
            return false;
        if (!Data.MainMissionRewinds.TryGetValue(data.MainMissionId, out var record) ||
            record.SettledEndingSubMissionId == 0) return false;
        return IsUnchosenEndingSub(data.SubMissionInfo, record, []);
    }

    private static bool IsUnchosenEndingSub(SubMissionInfo sub, MissionRewindRecord record, HashSet<int> visited)
    {
        if (IsRewindSub(sub)) return !record.EverFinishedSubMissionIds.Contains(sub.ID);
        if (sub.FinishType == MissionFinishTypeEnum.MainMissionSettleRewindEnding)
            return sub.ParamIntList?.Contains(record.SettledEndingSubMissionId) != true;
        if (sub.TakeType != SubMissionTakeTypeEnum.AnySequence || sub.TakeParamIntList is not { Count: > 0 } sources ||
            !visited.Add(sub.ID)) return false;
        return sources.All(id => GameData.SubMissionInfoData.TryGetValue(id, out var source) &&
                                 source.SubMissionInfo != null &&
                                 IsUnchosenEndingSub(source.SubMissionInfo, record, visited));
    }

    private void CloseUnchosenEndingSub(int subMissionId, MissionSync sync)
    {
        if (Data.GetSubMissionStatus(subMissionId) == MissionPhaseEnum.Accept) CloseRewindSub(subMissionId, sync);
    }

    private void CloseRewindSub(int subMissionId, MissionSync sync)
    {
        Data.SetSubMissionStatus(subMissionId, MissionPhaseEnum.Cancel);
        Data.SubMissionProgressDict.TryRemove(subMissionId, out _);
        MissionSyncBuilder.NoteResetSub(sync, subMissionId);
        MarkDirty();
    }

    #endregion

    /// <summary>The conditions the client checks before it sends either request.</summary>
    private Retcode CheckRewindRequest(int subMissionId, SubMissionTypeEnum type, out MainMissionExcel? main,
        out MissionRewindRecord? record)
    {
        main = null;
        record = null;
        if (!GameData.SubMissionInfoData.TryGetValue(subMissionId, out var sub) || sub.SubMissionInfo == null ||
            !GameData.MainMissionData.TryGetValue(sub.MainMissionId, out main)) return Retcode.RetMissionNotExist;
        if (sub.SubMissionInfo.SubMissionType != type) return Retcode.RetMissionSubMissionNotMatch;
        if (GetMainMissionStatus(sub.MainMissionId) != MissionPhaseEnum.Accept) return Retcode.RetMissionNotDoing;
        if (!Data.MainMissionRewinds.TryGetValue(sub.MainMissionId, out record) ||
            !record.EverFinishedSubMissionIds.Contains(subMissionId)) return Retcode.RetMissionNotFinish;
        return record.SettledEndingSubMissionId != 0 ? Retcode.RetMissionAlreadyDone : Retcode.RetSucc;
    }
}
