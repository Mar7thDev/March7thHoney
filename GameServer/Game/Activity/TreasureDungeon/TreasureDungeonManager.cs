using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.TreasureDungeon;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.GameServer.Server.Packet.Send.TreasureDungeon;
using March7thHoney.Proto;
using March7thHoney.Util;
using MemoryPack;

namespace March7thHoney.GameServer.Game.Activity.TreasureDungeon;

/// <summary>Underground Treasure Hunt keeps separate suspended runs and permanent relic stats per ruin.</summary>
public sealed partial class TreasureDungeonManager(PlayerInstance player) : BasePlayerComponent(player)
{
    private static TreasureDungeonConfig Config => GameData.TreasureDungeonConfig;

    public PlayerTreasureDungeonData Data { get; } =
        DatabaseHelper.Instance!.GetInstanceOrCreateNew<PlayerTreasureDungeonData>(player.Uid);

    internal SemaphoreSlim Requests { get; } = new(1, 1);

    private bool Open => Config.Module > 0 && Player.Data.Level >= Config.Level &&
                         MissionManager.IsActivityModuleScheduled(Config.Module) &&
                         Player.MissionManager?.GetSubMissionStatus(Config.Opener) == MissionPhaseEnum.Finish;

    public bool Passed(uint id) => Config.Dungeons.TryGetValue(id, out var rule) && rule.Floors.Count > 0 &&
                                   Data.Progress.Floors.GetValueOrDefault(id) >= rule.Floors.Count;

    private bool Unlocked(TreasureRunRule rule) => Open && (rule.Previous == 0 || Passed(rule.Previous)) &&
        (rule.Mission == 0 || Player.MissionManager?.GetMainMissionStatus(rule.Mission) == MissionPhaseEnum.Finish);

    private TreasureProgress Copy() =>
        MemoryPackSerializer.Deserialize<TreasureProgress>(MemoryPackSerializer.Serialize(Data.Progress)) ??
        throw new InvalidOperationException("Unable to copy an Underground Treasure Hunt run.");

    private void Commit(TreasureProgress next)
    {
        Data.Progress = next;
        DatabaseHelper.MarkDirty(Player.Uid);
    }

    internal readonly record struct Step(Retcode Code, PPONNIHFJAP? Level = null,
        TreasureDungeonFinishScNotify? Finish = null, bool ProgressChanged = false);

    private static readonly Step Invalid = new(Retcode.RetReqParaInvalid);
    private static readonly Step Missing = new(Retcode.RetStageConfigNotExist);
    private static readonly Step Locked = new(Retcode.RetChallengeNotUnlock);
    private static readonly Step Busy = new(Retcode.RetInBattleNow);

    internal Step Enter(EnterTreasureDungeonCsReq request)
    {
        var id = request.EICEKDBENKM;
        if (!Config.Dungeons.TryGetValue(id, out var rule) || !Config.Groups.ContainsKey(rule.Group))
            return Missing;
        if (!Unlocked(rule)) return Locked;
        if (Player.BattleInstance != null || _encounter != null) return Busy;
        if (Data.Progress.Active != 0 && Data.Progress.Active != id) return Invalid;

        var data = Copy();
        List<ENGHACADBKI> records = [];
        if (data.Runs.TryGetValue(id, out var run))
        {
            if (request.AvatarList.Count != 0 &&
                !MatchTeam(run, request.AvatarList, out _)) return Invalid;
            if (run.Tiles.Count != 25 || !rule.Floors.ContainsKey(run.Floor) ||
                run.Tiles.Any(tile => !Config.Grids.ContainsKey(tile.Rule))) return Missing;
        }
        else
        {
            if (request.AvatarList.Count is 0 or > GameConstants.MAX_LINEUP_AVATAR_COUNT ||
                Player.Data.WorldLevel is < 0 or > 6) return Invalid;
            run = new TreasureRun { Id = id, Explore = rule.InitialExplore, World = Player.Data.WorldLevel };
            foreach (var member in request.AvatarList)
            {
                var trial = member.AvatarType == AvatarType.AvatarTrialType;
                if (member.AvatarType is not (AvatarType.AvatarTrialType or AvatarType.AvatarFormalType) ||
                    trial && !rule.Trials.Contains(member.AvatarId) ||
                    !TryAddMember(run, member.AvatarId, trial)) return Invalid;
                run.Selected.Add(member.AvatarId);
            }
            if (!data.Groups.ContainsKey(rule.Group)) data.Groups[rule.Group] = new TreasureStats();
            data.Runs[id] = run;
            if (!LoadFloor(run, rule, 1, records)) return Missing;
        }
        data.Active = id;
        return Store(data, run, records);
    }

    internal Step Quit(QuitTreasureDungeonCsReq request)
    {
        if (Player.BattleInstance != null || _encounter != null) return Busy;
        var id = request.EICEKDBENKM;
        if (Data.Progress.Active != id || !Data.Progress.Runs.ContainsKey(id)) return Invalid;
        var data = Copy();
        data.Active = 0;
        // TreasureDungeonModule.TryQuitLevel forwards its IsGiveUp value as field 2.
        if (request.KEAAGAIAHLA) return End(data, data.Runs[id], false);
        Commit(data);
        return new Step(Retcode.RetSucc);
    }

    private Step Store(TreasureProgress data, TreasureRun run, List<ENGHACADBKI> records)
    {
        var level = Snapshot(data, run, records);
        var changed = data.Floors.GetValueOrDefault(run.Id) != Data.Progress.Floors.GetValueOrDefault(run.Id);
        Commit(data);
        return new Step(Retcode.RetSucc, level, ProgressChanged: changed);
    }

    private Step End(TreasureProgress data, TreasureRun run, bool won, List<ENGHACADBKI>? records = null)
    {
        var notify = new TreasureDungeonFinishScNotify
        {
            EICEKDBENKM = run.Id, MIAFMBHCMOG = run.Floor, IsWin = won,
            DEHGKCLNNAP = run.Kills, DJCNKLMCABG = run.Spent
        };
        notify.IMALNDJDDNO.Add(run.FoundItems);
        notify.NLMHKDPJEFO.Add(run.FoundTrials);
        var final = records == null ? null : Snapshot(data, run, records);
        data.Active = 0;
        data.Runs.Remove(run.Id);
        Commit(data);
        return new Step(Retcode.RetSucc, final, notify, won);
    }

    internal async ValueTask Report(Step step)
    {
        if (step.Finish != null)
            await Player.SendPacket(new PacketTreasureDungeonFinishScNotify(step.Finish));
        if (!step.ProgressChanged || Player.MissionManager is not { } missions) return;
        await missions.HandleFinishType(MissionFinishTypeEnum.TreasureDungeonFinishFloor, pushQuest: false);
        await missions.HandleFinishType(MissionFinishTypeEnum.TreasureDungeonAccomplish);
    }
}
