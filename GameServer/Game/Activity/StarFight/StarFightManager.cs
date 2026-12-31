using March7thHoney.Data;
using March7thHoney.Database;
using March7thHoney.Database.Avatar;
using March7thHoney.Database.Lineup;
using March7thHoney.Database.StarFight;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Battle;
using March7thHoney.GameServer.Game.Lineup;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.GameServer.Server.Packet.Send.StarFight;
using March7thHoney.Proto;
using March7thHoney.Util;
using LineupInfo = March7thHoney.Database.Lineup.LineupInfo;

namespace March7thHoney.GameServer.Game.Activity.StarFight;

public sealed record StarFightGroup(int Id, int ModuleId, int BuffId, int EasyEvent, int HardEvent, int UnlockQuest,
    IReadOnlyList<int> TrialIds);

internal readonly record struct StarFightStageSettled(int GroupId, int EventId, uint Difficulty, uint Waves, uint Turns);

/// <summary>Morning Starlight (星芒启明). The 4.8.51 StarFightModule creates Season320 groups only.</summary>
public sealed class StarFightManager(PlayerInstance player) : BasePlayerComponent(player)
{
    // ActivityStarFightGroup and StarFightStageConfig are absent from the resource snapshot. Group order
    // differs from module order and events 423006/423007 belong to groups 106/105 respectively.
    public static IReadOnlyList<StarFightGroup> Groups { get; } =
    [
        new(101, 5003301, 3140009, 423002, 423012, 6060104, [3321404, 3321403, 3321301]),
        new(100, 5003302, 3140002, 423001, 423011, 6060100, [3321407, 3321203, 3321403]),
        new(105, 5003303, 3140007, 423007, 423017, 6060120, [3321401, 3321405, 3321009]),
        new(106, 5003304, 3140006, 423006, 423016, 6060124, [3321402, 3321313, 3321217]),
        new(104, 5003305, 3140008, 423005, 423015, 6060116, [3321005, 3321307, 3321303]),
        new(102, 5003306, 3140005, 423003, 423013, 6060108, [3321405, 3321309, 3321403]),
        new(103, 5003307, 3140004, 423004, 423014, 6060112, [3321225, 3321310, 3321301])
    ];

    private static readonly int[] EasyTargets = [5001704];
    private static readonly int[] HardTargets = [5001701, 5001702, 5001703];
    private const int PanelLevel = 21;
    private const uint Easy = 1;
    private const uint Hard = 2;
    private readonly object _gate = new();
    private readonly Lazy<PlayerStarFightData> _data = new(() =>
        (DatabaseHelper.Instance ?? throw new InvalidOperationException("StarFight requires a player database."))
        .GetInstanceOrCreateNew<PlayerStarFightData>(player.Uid));

    public PlayerStarFightData Data => _data.Value;

    public IEnumerable<JFGCABMMKAB> Records()
    {
        var records = Data.Groups;
        foreach (var group in Groups)
            if (records.TryGetValue(group.Id, out var record)) yield return ToProto(group.Id, record);
    }

    // StarFightGroupData.SyncGroupInfo reads the fields at offsets 0x28, 0x1c, 0x24 and 0x20 respectively.
    public static JFGCABMMKAB ToProto(int groupId, StarFightGroupRecord record) => new()
    {
        GroupId = (uint)groupId,
        NDBGPGODBPH = record.HardChallenged,
        KDNBADEGDNK = record.HardMaxLeftTurn,
        EBDDDCBKPAC = record.MaxPassDifficulty,
        CEOEOEBOLNN = record.HardMaxWave
    };

    public (Retcode Code, BattleInstance? Battle) Start(uint groupId, uint difficulty,
        IReadOnlyList<EBGJAKBKPAN> team)
    {
        lock (_gate)
        {
            if (Player.BattleInstance != null) return (Retcode.RetInBattleNow, null);
            var group = Groups.FirstOrDefault(row => row.Id == groupId);
            if (group == null) return (Retcode.RetChallengeNotExist, null);
            if (difficulty is not (Easy or Hard)) return (Retcode.RetReqParaInvalid, null);
            if (Player.Data.Level < PanelLevel || !MissionManager.IsActivityModuleScheduled(group.ModuleId))
                return (Retcode.RetChallengeNotUnlock, null);
            var hard = difficulty == Hard;
            if (hard && Data.Groups.GetValueOrDefault(group.Id)?.MaxPassDifficulty is not (>= Easy) &&
                (!ConfigManager.Config.ServerOption.EnableQuest ||
                 Player.QuestManager?.GetQuestStatus(group.UnlockQuest) is not (QuestStatus.QuestFinish or QuestStatus.QuestClose)))
                return (Retcode.RetChallengeNotFinish, null);
            if (team.Count == 0) return (Retcode.RetChallengeLineupEmpty, null);
            if (team.Count > GameConstants.MAX_LINEUP_AVATAR_COUNT) return (Retcode.RetReqParaInvalid, null);

            var worldLevel = Player.Data.WorldLevel;
            var eventId = hard ? group.HardEvent : group.EasyEvent;
            var targets = hard ? HardTargets : EasyTargets;
            if (worldLevel is < 0 or > 6 ||
                !GameData.PlaneEventData.TryGetValue(eventId * 10 + worldLevel, out var plane) ||
                plane.EventID != eventId || plane.WorldLevel != worldLevel ||
                !GameData.StageConfigData.TryGetValue(plane.StageID, out var stage) || stage.MonsterList.Count == 0 ||
                !GameData.MazeBuffData.ContainsKey(group.BuffId * 10 + 1) ||
                !targets.All(GameData.BattleTargetConfigData.ContainsKey))
                return (Retcode.RetStageConfigNotExist, null);

            if (Player.AvatarManager is not { } avatars || Player.QuestManager is not { } quests)
                return (Retcode.RetFail, null);
            var roster = new List<AvatarLineupData>();
            var slots = new List<LineupAvatarInfo>();
            foreach (var member in team)
            {
                if (member.AvatarId is 0 or > int.MaxValue) return (Retcode.RetAvatarNotExist, null);
                var id = (int)member.AvatarId;
                BaseAvatarInfo? avatar;
                switch (member.AvatarType)
                {
                    case AvatarType.AvatarFormalType or AvatarType.AvatarUpgradeAvailableType:
                        avatar = avatars.GetFormalAvatar(id);
                        if (avatar != null && id != avatar.AvatarId && id != avatar.BaseAvatarId)
                            return (Retcode.RetAvatarNotExist, null);
                        break;
                    case AvatarType.AvatarTrialType when group.TrialIds.Contains(id):
                        avatar = ChallengeSupport.CreateTrial(id, worldLevel);
                        break;
                    default:
                        return (Retcode.RetChallengeLineupAvatarTypeInvalid, null);
                }
                if (avatar == null) return (Retcode.RetAvatarNotExist, null);
                if (slots.Any(slot => slot.BaseAvatarId == avatar.BaseAvatarId))
                    return (Retcode.RetLineupAvatarAlreadyIn, null);
                roster.Add(new AvatarLineupData(avatar, member.AvatarType,
                    avatar is FormalAvatarInfo ? avatar.AvatarId : null));
                slots.Add(new LineupAvatarInfo
                {
                    BaseAvatarId = avatar.BaseAvatarId,
                    SpecialAvatarId = avatar is SpecialAvatarInfo trial ? trial.SpecialAvatarId : 0
                });
            }

            var lineup = new LineupInfo
            {
                LineupType = (int)ExtraLineupType.LineupActivity,
                LeaderAvatarId = slots[0].BaseAvatarId,
                BaseAvatars = slots,
                AvatarData = avatars.Data
            };
            var attempt = new StarFightAttempt(group, eventId, difficulty);
            var battle = new BattleInstance(Player, lineup, [stage])
            {
                WorldLevel = worldLevel,
                LeaderIndexOverride = 0,
                RoundLimit = attempt.TurnLimit,
                ActivityLineupOverride = roster,
                ActivityResultValidator = attempt.Valid
            };
            // The hard-mode marker is already bound by the stage. The group supplies the independent event buff.
            battle.Buffs.Add(new MazeBuff(group.BuffId, 1, -1) { WaveFlag = -1 });
            foreach (var target in targets)
                battle.AddBattleTarget(5, target, 0, GameData.BattleTargetConfigData[target].TargetParam);
            quests.OnBattleStart(battle);
            battle.OnBattleEnd += (_, request) => Settle(attempt, request);
            Player.BattleInstance = battle;
            return (Retcode.RetSucc, battle);
        }
    }

    private sealed class StarFightAttempt(StarFightGroup group, int eventId, uint difficulty)
    {
        public StarFightGroup Group { get; } = group;
        public int EventId { get; } = eventId;
        public uint Difficulty { get; } = difficulty;
        public int TurnLimit => Difficulty == Hard ? 6 : 5;
        private int _settled;

        public bool Take() => Interlocked.Exchange(ref _settled, 1) == 0;

        public bool Valid(PVEBattleResultCsReq request)
        {
            if (request.EndStatus == BattleEndStatus.BattleEndQuit) return true;
            if (request.EndStatus is not (BattleEndStatus.BattleEndWin or BattleEndStatus.BattleEndLose) ||
                request.Stt is not { } stats) return false;
            // GamePlayStatic.CreateBattleStatsProto maps CleanWave to #10 and challengeTurnLeft to #41.
            // StageInfiniteGroup contains two waves on Easy and six on Hard, regardless of the two seed waves.
            return stats.CocoonDeadWave <= (Difficulty == Hard ? 6u : 2u) &&
                   stats.RoundCnt <= TurnLimit && stats.IEOGEFBLNEL <= TurnLimit;
        }
    }

    private async ValueTask Settle(StarFightAttempt attempt, PVEBattleResultCsReq request)
    {
        if (!attempt.Take() || request.EndStatus == BattleEndStatus.BattleEndQuit) return;
        var hard = attempt.Difficulty == Hard;
        var stats = request.Stt;
        var won = request.EndStatus == BattleEndStatus.BattleEndWin;
        var timedOut = stats.EndReason == BattleEndReason.TurnLimit;
        if (!hard && (!won || stats.CocoonDeadWave < 2)) return;
        var waves = won || timedOut ? stats.CocoonDeadWave : 0;
        var remaining = timedOut ? 0 : Math.Min(stats.IEOGEFBLNEL, (uint)attempt.TurnLimit - stats.RoundCnt);
        var groupId = attempt.Group.Id;
        StarFightGroupRecord record;
        lock (_gate)
        {
            var old = Data.Groups.GetValueOrDefault(groupId) ?? new StarFightGroupRecord();
            var improved = hard && waves > 0 && (waves > old.HardMaxWave ||
                waves == old.HardMaxWave && remaining > old.HardMaxLeftTurn);
            // StarFightLevelData.IsFinish checks the whole QuestList. On Hard, its final goal is five waves.
            var pass = hard ? waves >= 5 ? Hard : 0u : Easy;
            record = new StarFightGroupRecord
            {
                HardChallenged = old.HardChallenged || hard,
                MaxPassDifficulty = Math.Max(old.MaxPassDifficulty, pass),
                HardMaxWave = improved ? waves : old.HardMaxWave,
                HardMaxLeftTurn = improved ? remaining : old.HardMaxLeftTurn
            };
            Data.Groups = new Dictionary<int, StarFightGroupRecord>(Data.Groups) { [groupId] = record };
            DatabaseHelper.MarkDirty(Player.Uid);
        }
        await Player.SendPacket(new PacketStarFightDataChangeNotify(groupId, record));
        if (waves == 0 || Player.MissionManager is not { } missions) return;
        var settled = new StarFightStageSettled(groupId, attempt.EventId, attempt.Difficulty, waves, stats.RoundCnt);
        await missions.HandleFinishType(MissionFinishTypeEnum.StarFightStageFinishWithWave, settled);
        await missions.HandleFinishType(MissionFinishTypeEnum.StarFightStageFinish, settled);
    }
}
