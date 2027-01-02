using March7thHoney.Database;
using March7thHoney.Database.Inventory;
using March7thHoney.Database.Museum;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.Museum;

/// <summary>
///     Everwinter City Museum: areas, staff, turns, targets and collection rewards. Random events are not implemented, so
///     targets that reward one give nothing. When a phase advances, when a target starts, how perfect turns are counted
///     and what the turn counters mean are inferred from the client and tables, not captured.
/// </summary>
public sealed class MuseumManager(PlayerInstance player) : BasePlayerComponent(player)
{
    private const int Positions = 3;

    public PlayerMuseumData Data { get; } = DatabaseHelper.Instance!.GetInstanceOrCreateNew<PlayerMuseumData>(player.Uid);

    private static MuseumTables Tables => MuseumTables.Instance;

    private bool MissionDone(int id) =>
        id <= 0 || Player.MissionManager?.GetMainMissionStatus(id) == MissionPhaseEnum.Finish;

    private List<int> Exhibits() => Tables.ExhibitMissions.Where(row => row.MissionID > 0 && MissionDone(row.MissionID))
        .Select(row => row.MuseumItemID).Distinct().ToList();

    private void Initialise()
    {
        var added = false;
        foreach (var staff in Tables.Staff.Where(row => row.IsInitial))
            added |= Data.Staff.TryAdd(staff.ItemID, 0);
        if (added) MarkDirty();
    }

    private void MarkDirty() => DatabaseHelper.MarkDirty(Player.Uid);

    private IEnumerable<FCCDKHNGIPH> Areas() => MuseumRules.OpenAreas(Tables, Data.Phase).Select(area =>
    {
        var row = new FCCDKHNGIPH
        {
            AreaId = (uint)area,
            Level = (uint)MuseumRules.AreaLevel(Data, area),
            FJPJFHPNKBH = (uint)MuseumRules.StatLevel(Data, area, 1),
            MLDLNLGBMHN = (uint)MuseumRules.StatLevel(Data, area, 2),
            PELHCNILCBP = (uint)MuseumRules.StatLevel(Data, area, 3)
        };
        row.DHIOHIOPCGP.AddRange(Data.Staff.Where(pair => pair.Value / 10 == area).Select(pair =>
            new BAEFMEJJIBI { CEAMLKCMMGD = (uint)pair.Key, Pos = (GBAEPOLFFMG)(pair.Value % 10) }));
        return row;
    });

    private IEnumerable<FEHHKDIIENA> StaffList() => Data.Staff.Select(pair =>
        new FEHHKDIIENA { CEAMLKCMMGD = (uint)pair.Key, PIKEPJNDJPE = (uint)(pair.Value / 10) });

    private static uint Clamp(long value) => (uint)Math.Clamp(value, 0, uint.MaxValue);

    public GetMuseumInfoScRsp GetInfo()
    {
        Initialise();
        var info = new GetMuseumInfoScRsp
        {
            Level = (uint)Data.Phase,
            CurFund = Clamp(Data.Funds),
            Exp = Clamp(Data.RenewPoints),
            KAADGPOLIEN = (uint)Data.FinishedTurns + 1,
            NEHFEBHDGIK = (uint)Data.FinishedTurns + 1,
            EKGPINKBLED = (uint)Data.FinishedTurns,
            Target = Target(),
            PKJCHLDHKBL = new CDNPKGOKEPK()
        };
        info.AreaList.AddRange(Areas());
        info.DHIOHIOPCGP.AddRange(StaffList());
        info.ONJEOMGPGLJ.AddRange(Exhibits().Select(id => (uint)id));
        return info;
    }

    private SyncMuseumInfoChangedScNotify Changed()
    {
        var notify = new SyncMuseumInfoChangedScNotify
        {
            Level = (uint)Data.Phase,
            CurFund = Clamp(Data.Funds),
            Exp = Clamp(Data.RenewPoints),
            KAADGPOLIEN = (uint)Data.FinishedTurns + 1,
            NEHFEBHDGIK = (uint)Data.FinishedTurns + 1,
            EKGPINKBLED = (uint)Data.FinishedTurns,
            Target = Target(),
            PKJCHLDHKBL = new CDNPKGOKEPK()
        };
        notify.AreaList.AddRange(Areas());
        notify.DHIOHIOPCGP.AddRange(StaffList());
        notify.ONJEOMGPGLJ.AddRange(Exhibits().Select(id => (uint)id));
        return notify;
    }

    private MuseumTargetRow? RunningTarget() => Tables.Targets.FirstOrDefault(row => row.TargetID == Data.Target);

    private KPCNNOGGIDO Target()
    {
        var row = RunningTarget();
        var target = new KPCNNOGGIDO();
        if (row == null) return target;
        target.KFGLDLFBFFB = (uint)row.TargetID;
        target.MJOKDHMJBEH = (uint)Data.TargetStartTurn;
        target.MGLEKDEAJBB = (uint)Data.PerfectTurns.Values.DefaultIfEmpty().Max();
        target.CLPAAFFFBKK = (uint)Data.AllPerfectTurns;
        target.CBEFDHFFNLN.AddRange(row.MuseumMissionList.Select(id =>
            new FGFJNANBJJI { CLLLEMMKDMB = (uint)id, IsFinish = Data.FinishedMissions.Contains(id) }));
        return target;
    }

    private async ValueTask CheckTarget()
    {
        if (RunningTarget() is not { } row) return;
        var exhibits = Exhibits().Count;
        var met = row.MuseumMissionList.Where(id => !Data.FinishedMissions.Contains(id) &&
            Tables.Missions.FirstOrDefault(x => x.MuseumMissionID == id) is { } mission &&
            MuseumRules.MissionMet(mission, Data, exhibits)).ToList();
        if (met.Count == 0) return;

        Data.FinishedMissions.AddRange(met);
        var won = row.MuseumMissionList.All(Data.FinishedMissions.Contains);
        var finished = new SyncMuseumTargetMissionFinishNotify { KFGLDLFBFFB = (uint)row.TargetID, MAOMPIDOMIJ = won };
        finished.CLLLEMMKDMB.AddRange(met.Select(id => (uint)id));
        await Player.SendPacket(BasePacket.Create(CmdIds.SyncMuseumTargetMissionFinishNotify, finished));
        if (!won) return;

        Data.FinishedTargets.Add(row.TargetID);
        Data.LastTargetEndTurn = Data.FinishedTurns;
        Data.Target = 0;
        if (row.RewardType != "Staff" || !Data.Staff.TryAdd(row.TypeParameter, 0)) return;
        await Player.SendPacket(BasePacket.Create(CmdIds.SyncGetStuffScNotify, new SyncGetStuffScNotify
        {
            CEAMLKCMMGD = (uint)row.TypeParameter, BAPBMHCHCIC = GetStuffType.MissionReward
        }));
        await Player.SendPacket(BasePacket.Create(CmdIds.SyncMuseumTargetRewardNotify, new SyncMuseumTargetRewardNotify
        {
            KFGLDLFBFFB = (uint)row.TargetID, ItemId = (uint)row.TypeParameter, ItemCount = 1
        }));
    }

    private async ValueTask StartTarget()
    {
        if (Data.Target != 0 || !MissionDone(Tables.TargetUnlockMission)) return;
        var next = Tables.Targets.Where(row => !Data.FinishedTargets.Contains(row.TargetID))
            .OrderBy(row => row.Order).FirstOrDefault();
        if (next == null || next.TriggerPhase > Data.Phase ||
            Data.FinishedTurns - Data.LastTargetEndTurn < next.TriggerTurns) return;

        Data.Target = next.TargetID;
        Data.TargetStartTurn = Data.FinishedTurns + 1;
        Data.FinishedMissions.Clear();
        Data.PerfectTurns.Clear();
        Data.AllPerfectTurns = 0;
        await Player.SendPacket(BasePacket.Create(CmdIds.SyncMuseumTargetStartNotify,
            new SyncMuseumTargetStartNotify { KFGLDLFBFFB = (uint)next.TargetID }));
    }

    private void CountPerfectTurn(List<int> exhibits)
    {
        if (Data.Target == 0) return;
        var all = true;
        foreach (var area in MuseumRules.OpenAreas(Tables, Data.Phase))
        {
            if (MuseumRules.RequirementsMet(Tables, Data, area, exhibits) == 3)
                Data.PerfectTurns[area] = Data.PerfectTurns.GetValueOrDefault(area) + 1;
            else all = false;
        }

        if (all) Data.AllPerfectTurns++;
    }

    /// <summary>Takes the one-time reward of an owned staff member or exhibit; null when there is none to take.</summary>
    public async ValueTask<List<ItemData>?> TakeCollectReward(int id)
    {
        var reward = Data.Staff.ContainsKey(id)
            ? Tables.Staff.FirstOrDefault(row => row.ItemID == id)?.CollectedReward
            : Exhibits().Contains(id)
                ? Tables.Exhibits.FirstOrDefault(row => row.ItemID == id)?.CollectedReward
                : null;
        if (reward is not > 0 || Data.ClaimedRewards.Contains(id)) return null;

        Data.ClaimedRewards.Add(id);
        MarkDirty();
        return await Player.InventoryManager!.HandleReward(reward.Value);
    }

    private async ValueTask Publish()
    {
        await CheckTarget();
        MarkDirty();
        await Player.SendPacket(BasePacket.Create(CmdIds.SyncMuseumInfoChangedScNotify, Changed()));
    }

    public async ValueTask<bool> Assign(int staff, int area, int position)
    {
        Initialise();
        if (!Data.Staff.ContainsKey(staff) || position is < 1 or > Positions ||
            !MuseumRules.OpenAreas(Tables, Data.Phase).Contains(area)) return false;

        var slot = area * 10 + position;
        foreach (var other in Data.Staff.Where(pair => pair.Value == slot).Select(pair => pair.Key).ToList())
            Data.Staff[other] = 0;
        Data.Staff[staff] = slot;
        await Publish();
        return true;
    }

    public async ValueTask<bool> Unassign(int staff)
    {
        if (!Data.Staff.ContainsKey(staff)) return false;
        Data.Staff[staff] = 0;
        await Publish();
        return true;
    }

    public async ValueTask<bool> Hire(int staff)
    {
        Initialise();
        var row = Tables.Staff.FirstOrDefault(x => x.ItemID == staff);
        if (row is not { RecruitPrice: > 0 } || Data.Staff.ContainsKey(staff) || row.UnlockPhase > Data.Phase ||
            !MissionDone(row.RecruitUnlockMission) || Data.Funds < row.RecruitPrice) return false;

        Data.Funds -= row.RecruitPrice;
        Data.Staff[staff] = 0;
        await Publish();
        return true;
    }

    public async ValueTask<bool> UpgradeArea(int area)
    {
        var level = MuseumRules.AreaLevel(Data, area);
        var row = Tables.Areas.FirstOrDefault(x => x.AreaID == area && x.Level == level);
        var next = Tables.Areas.FirstOrDefault(x => x.AreaID == area && x.Level == level + 1);
        if (!MuseumRules.OpenAreas(Tables, Data.Phase).Contains(area) || row == null || next == null ||
            row.PhaseLimit > Data.Phase || Data.Funds < row.FundCost) return false;

        Data.Funds -= row.FundCost;
        Data.AreaLevels[area] = level + 1;
        await Publish();
        return true;
    }

    public async ValueTask<bool> UpgradeStat(int area, int stat)
    {
        var level = MuseumRules.StatLevel(Data, area, stat);
        var rows = Tables.Stats.Where(x => x.AreaID == area && x.StatsType == stat).ToList();
        var row = rows.Find(x => x.Level == level);
        var next = rows.Find(x => x.Level == level + 1);
        if (!MuseumRules.OpenAreas(Tables, Data.Phase).Contains(area) || row == null || next == null ||
            row.PhaseLimit > Data.Phase || Data.Funds < row.FundCost) return false;

        Data.Funds -= row.FundCost;
        Data.StatLevels[area * 10 + stat] = level + 1;
        await Publish();
        return true;
    }

    public bool IsPhaseFinished(int phase) =>
        MuseumRules.IsPhaseFinished(Tables.Phases, phase, Data.Phase, Data.RenewPoints);

    public async ValueTask FinishTurn()
    {
        Initialise();
        var exhibits = Exhibits();
        var (funds, renew) = MuseumRules.Turn(Tables, Data, exhibits);
        CountPerfectTurn(exhibits);
        Data.Funds += funds;
        Data.RenewPoints += renew;
        Data.FinishedTurns++;

        // The client shows a phase as locked while its cost is met and its unlock mission is not finished.
        var current = Tables.Phases.FirstOrDefault(row => row.MuseumPhaseID == Data.Phase);
        var following = Tables.Phases.FirstOrDefault(row => row.MuseumPhaseID == Data.Phase + 1);
        if (current != null && following != null && Data.RenewPoints >= current.RenewPointCost &&
            MissionDone(current.UnlockMissionID))
        {
            Data.Phase++;
            Data.Funds += following.PhaseFund;
        }

        await Publish();
        await StartTarget();
        if (Data.Target != 0) await Publish();
        if (Player.MissionManager is not { } missions) return;
        await missions.TriggerCountEvent(MissionFinishTypeEnum.MuseumWorkDayCnt);
        await missions.HandleFinishType(MissionFinishTypeEnum.MuseumPhaseFinish);
    }
}
