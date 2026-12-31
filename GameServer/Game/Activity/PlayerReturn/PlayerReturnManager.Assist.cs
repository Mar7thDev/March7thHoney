using March7thHoney.Data;
using March7thHoney.Database;
using March7thHoney.Database.Lineup;
using March7thHoney.Database.PlayerReturn;
using March7thHoney.GameServer.Server.Packet.Send.Lineup;
using March7thHoney.Proto;
using March7thHoney.Util;
using LineupInfo = March7thHoney.Database.Lineup.LineupInfo;

namespace March7thHoney.GameServer.Game.Activity.PlayerReturn;

public sealed partial class PlayerReturnManager
{
    // PlayerReturnAssist lists the SpecialAvatar IDs, not the underlying formal characters.
    private static readonly Dictionary<uint, int[]> Groups = new()
    {
        [1] = [3721403, 3721409],
        [2] = [3721401, 3721414],
        [3] = [3721402, 3721217]
    };

    private bool SupportAvailable() => Groups.Values.SelectMany(pair => pair).All(id =>
        GameData.SpecialAvatarData.ContainsKey(id * 10 + Player.Data.WorldLevel));

    internal static bool IsReturnRole(int id) => Groups.Values.Any(pair => pair.Contains(id));

    internal static bool Handles(ReplaceLineupCsReq request) => request.Index == LineupInfo.ReturnTeamIndex ||
        request.LineupSlotList.Any(slot => slot.AvatarType == AvatarType.AvatarReturnAssistType ||
                                             IsReturnRole((int)slot.Id));

    private bool RetireTeam(ReturnWindow? window)
    {
        if (Player.LineupManager is not { } teams) return false;
        var data = teams.Data;
        var removed = data.Lineups.Remove(LineupInfo.ReturnTeamIndex);
        var active = data.CurLineup == LineupInfo.ReturnTeamIndex;
        if (active)
        {
            var previous = window?.PreviousLineup ?? 0;
            data.CurLineup = previous is >= 0 and < GameConstants.MAX_LINEUP_COUNT ? previous : 0;
            teams.EnsurePlayableCurLineup();
        }
        if (active || removed) DatabaseHelper.MarkDirty(Player.Uid);
        return active;
    }

    internal bool ValidateTeam()
    {
        lock (Data)
        {
            var current = Refresh();
            var saved = Player.LineupManager?.Data.Lineups.GetValueOrDefault(LineupInfo.ReturnTeamIndex);
            if (current != null && Groups.TryGetValue(current.AssistGroup, out var allowed) &&
                saved is { LineupType: 0, BaseAvatars.Count: > 0 } && SupportAvailable() &&
                saved.BaseAvatars.All(slot => slot.AssistUid == 0 && (slot.SpecialAvatarId == 0
                    ? Player.AvatarManager?.GetFormalAvatar(slot.BaseAvatarId) != null
                    : allowed.Contains(slot.SpecialAvatarId)))) return true;

            RetireTeam(Data.Current);
            return false;
        }
    }

    public async ValueTask<Retcode> SelectGroup(CEINLELLFLF request)
    {
        bool restore;
        lock (Data)
        {
            if (Refresh() is not { } window) return Retcode.RetPlayerReturnNotOpen;
            // BOEGKAIICMG.MJNOADLKLGD sends only the group. The resulting team is a separate
            // ReplaceLineup request. An injected identifier list cannot authorize any avatar.
            if (request.AvatarList.Count != 0 || !Groups.ContainsKey(request.ACDPGFLDFHK) ||
                !SupportAvailable()) return Retcode.RetReqParaInvalid;
            if (window.AssistGroup == request.ACDPGFLDFHK) return Retcode.RetSucc;
            if (Player.BattleInstance != null) return Retcode.RetPlayerReturnConditionInvalid;
            restore = RetireTeam(window);
            window.AssistGroup = request.ACDPGFLDFHK;
            DatabaseHelper.MarkDirty(Player.Uid);
        }
        if (restore && Player.LineupManager?.GetCurLineup() is { } team) await SyncTeam(team, true);
        return Retcode.RetSucc;
    }

    public async ValueTask<Retcode> ReplaceTeam(ReplaceLineupCsReq request)
    {
        LineupInfo team;
        bool active;
        lock (Data)
        {
            if (Refresh() is not { } window) return Retcode.RetPlayerReturnNotOpen;
            if (Player.LineupManager is not { } teams || Player.AvatarManager is not { } roster ||
                !Groups.TryGetValue(window.AssistGroup, out var allowed) || Player.BattleInstance != null ||
                request.Index != LineupInfo.ReturnTeamIndex || request.ExtraLineupType != ExtraLineupType.LineupNone ||
                request.LineupSlotList.Count is < 1 or > GameConstants.MAX_LINEUP_AVATAR_COUNT ||
                request.LeaderSlot >= request.LineupSlotList.Count)
                return Retcode.RetReqParaInvalid;

            var members = new List<LineupAvatarInfo>();
            foreach (var slot in request.LineupSlotList.OrderBy(slot => slot.Slot))
            {
                if (slot.AssistUid != 0 || slot.Id is 0 or > int.MaxValue || slot.Slot != members.Count)
                    return Retcode.RetReqParaInvalid;
                var id = (int)slot.Id;
                var member = new LineupAvatarInfo();
                if (slot.AvatarType == AvatarType.AvatarReturnAssistType)
                {
                    if (!allowed.Contains(id) ||
                        !GameData.SpecialAvatarData.TryGetValue(id * 10 + Player.Data.WorldLevel, out var config))
                        return Retcode.RetReqParaInvalid;
                    member.SpecialAvatarId = id;
                    member.BaseAvatarId = GameData.MultiplePathAvatarConfigData
                        .GetValueOrDefault(config.AvatarID)?.BaseAvatarID ?? config.AvatarID;
                }
                else if (slot.AvatarType is AvatarType.AvatarFormalType or AvatarType.AvatarFixedPathType
                             or AvatarType.AvatarUpgradeAvailableType &&
                         roster.Data.FindByAnyId(id) is { } owned && (owned.AvatarId == id || owned.BaseAvatarId == id))
                    member.BaseAvatarId = owned.BaseAvatarId;
                else return Retcode.RetReqParaInvalid;
                if (members.Any(existing => existing.BaseAvatarId == member.BaseAvatarId))
                    return Retcode.RetReqParaInvalid;
                members.Add(member);
            }

            foreach (var member in members.Where(slot => slot.SpecialAvatarId != 0))
            {
                var trial = roster.GetTrialAvatar(member.SpecialAvatarId);
                if (trial == null || trial.BaseAvatarId != member.BaseAvatarId) return Retcode.RetPlayerReturnConfigError;
                trial.CheckLevel(Player.Data.WorldLevel);
            }

            var data = teams.Data;
            active = data.GetCurLineupIndex() == LineupInfo.ReturnTeamIndex;
            team = new LineupInfo
            {
                Name = "", BaseAvatars = members, LeaderAvatarId = members[(int)request.LeaderSlot].BaseAvatarId,
                LineupData = data, AvatarData = roster.Data,
                Mp = data.Lineups.GetValueOrDefault(LineupInfo.ReturnTeamIndex)?.Mp ?? teams.GetCurLineup()?.Mp ?? 0
            };
            data.Lineups[LineupInfo.ReturnTeamIndex] = team;
            DatabaseHelper.MarkDirty(Player.Uid);
        }
        await SyncTeam(team, active);
        return Retcode.RetSucc;
    }

    public async ValueTask<Retcode> SwitchTeam()
    {
        LineupInfo team;
        lock (Data)
        {
            if (Player.LineupManager is not { } teams || !ValidateTeam() || Data.Current is not { } window ||
                teams.Data.CurExtraLineup != -1 || teams.GetCurLineup() is { IsVirtual: true } ||
                Player.BattleInstance != null) return Retcode.RetPlayerReturnConditionInvalid;
            if (teams.Data.CurLineup != LineupInfo.ReturnTeamIndex) window.PreviousLineup = teams.Data.CurLineup;
            teams.Data.CurLineup = LineupInfo.ReturnTeamIndex;
            team = teams.Data.Lineups[LineupInfo.ReturnTeamIndex];
            DatabaseHelper.MarkDirty(Player.Uid);
        }
        await SyncTeam(team, true);
        return Retcode.RetSucc;
    }

    private async ValueTask SyncTeam(LineupInfo team, bool active)
    {
        if (active)
        {
            Player.LineupManager?.RecalculateExtraMpCount();
            if (Player.SceneInstance is { } scene) await scene.SyncLineup();
        }
        await Player.SendPacket(new PacketSyncLineupNotify(team));
    }
}
