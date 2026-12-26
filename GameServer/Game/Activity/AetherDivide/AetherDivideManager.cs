using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.AetherDivide;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Mission;
using March7thHoney.Enums.Scene;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.GameServer.Server.Packet.Send.AetherDivide;
using March7thHoney.GameServer.Server.Packet.Send.PlayerSync;
using March7thHoney.Kcp;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Activity.AetherDivide;

/// <summary>Aetherium Wars (以太战线) keeps its spirits and chips separate from the player's regular party.</summary>
public sealed partial class AetherDivideManager(PlayerInstance player) : BasePlayerComponent(player)
{
    private readonly Lazy<PlayerAetherDivideData> _data = new(() => player.InitializeDatabase<PlayerAetherDivideData>());
    private readonly Lock _gate = new();
    private PlayerAetherDivideData Data => _data.Value;
    public AetherRecord State => Data.Roster;
    private static AetherDivideConfig Rules => GameData.AetherDivide;
    private const int Module = 5000501;

    private bool Finished(int main) => Player.MissionManager?.GetMainMissionStatus(main) == MissionPhaseEnum.Finish;
    private bool Done(int step) => Player.MissionManager?.GetSubMissionStatus(step) == MissionPhaseEnum.Finish;
    private bool Open => Player.Data.Level >= 21 && Finished(2010203) && MissionManager.IsActivityModuleScheduled(Module);
    private bool CanManage => Open && Player.BattleInstance == null;
    private int MaxLevel => 2 + Rules.UnlockLevels.Count(Done);

    public static bool ValidSlot(uint slot) => slot is >= 1 and <= 6;
    private static bool IsEndless(int id) => id is >= 201 and <= 209;
    private static bool IsMatch(int id) => id is >= 1 and <= 20;
    private int Owned(int item) => Math.Max(0, Player.InventoryManager?.GetItem(item)?.Count ?? 0);
    public int Fragments(int spirit) => Rules.Spirits.TryGetValue(spirit, out var rule)
        ? Math.Max(0, Owned(rule.Item) - 1) : 0;

    private void Save(AetherRecord next)
    {
        Data.Roster = next;
        DatabaseHelper.MarkDirty(Player.Uid);
    }

    public bool CanAccept(int main)
    {
        if (main is >= 8014101 and <= 8014106)
            return Open && (main == 8014101 || Finished(main - 1));
        if (main is >= 8014121 and <= 8014140)
            return CanDuel(main - 8014120, false);
        if (main is >= 8014141 and <= 8014149) return Open && main == State.EndlessMission && CanEndless();
        return true;
    }

    internal bool CanEnterGym(int entry)
    {
        if (!Rules.Gyms.TryGetValue(entry, out var row)) return false;
        return CanManage && Finished(row.RequiredMain) && MissionManager.IsActivityModuleScheduled(row.Module);
    }

    internal void Arrived(int priorEntry, int entry)
    {
        if (Rules.Gyms.ContainsKey(entry) && !Rules.Gyms.ContainsKey(priorEntry))
            lock (_gate) Save(State with { ReturnEntry = priorEntry });
    }

    internal async ValueTask<Retcode> LeaveGym()
    {
        if (Player.BattleInstance != null || Player.SceneInstance?.Excel.PlaneType != PlaneTypeEnum.AetherDivide)
            return Retcode.RetFail;
        var entry = State.ReturnEntry;
        if (entry <= 0 || Rules.Gyms.ContainsKey(entry) || !GameData.MapEntranceData.ContainsKey(entry))
            entry = 2013601;
        if (!(await Player.TryEnterScene(entry, 0, true)).Success) return Retcode.RetFail;
        lock (_gate) Save(State with { ReturnEntry = 0 });
        return Retcode.RetSucc;
    }

    public static bool IsRosterItem(int id) => id is >= 250201 and <= 250321 or >= 250401 and <= 250404;

    private static AetherRecord AddSpirit(AetherRecord current, int id, AetherSpiritRule rule)
    {
        var roster = new Dictionary<int, AetherSpirit>(current.Spirits)
        {
            [id] = new AetherSpirit { Id = id, Energy = rule.Energy }
        };
        var teams = current.Teams;
        var initial = teams.GetValueOrDefault(1) ?? [];
        if (initial.Length < 4 && !initial.Contains(id) &&
            (!rule.Elite || !initial.Any(member => Rules.Spirits.GetValueOrDefault(member)?.Elite == true)))
            teams = new Dictionary<int, int[]>(teams) { [1] = [.. initial, id] };
        return current with { Spirits = roster, Teams = teams };
    }

    // Story rewards 8004309 / 8004305 are ordinary bag items. A first copy unlocks the
    // corresponding spirit and only later copies are expendable fragments.
    private AetherRecord Reconcile()
    {
        lock (_gate)
        {
            var prior = State;
            var next = prior;
            foreach (var (id, rule) in Rules.Spirits.OrderBy(pair => pair.Key == 6010 ? 0 : 1))
            {
                if (next.Spirits.ContainsKey(id)) continue;
                var guideReward = id == 6010 && Done(801410109) || id == 6006 && Done(801410202);
                if (Owned(rule.Item) > 0 || guideReward && Open)
                    next = AddSpirit(next, id, rule);
            }
            var chips = Rules.Chips.Where(id => Owned(id) > 0).Except(prior.KnownChips).ToArray();
            if (chips.Length > 0) next = next with { KnownChips = [.. prior.KnownChips, .. chips] };
            var badges = Rules.BadgeItems.Where(id => Owned(id) > 0).Except(prior.Badges).ToArray();
            if (badges.Length > 0) next = next with { Badges = [.. prior.Badges, .. badges] };
            if (!ReferenceEquals(next, prior)) Save(next);
            return next;
        }
    }

    public int TrainerLevel => 1 + State.Badges.Length;

    public async ValueTask<AetherRecord> Query()
    {
        if (!Open) return new AetherRecord();
        var next = Reconcile();
        if (next.EndlessMission == 0 && CanEndless()) await NextOpponent(false);
        return State;
    }

    public async ValueTask Obtained(int itemId)
    {
        if (!IsRosterItem(itemId) || !Open) return;
        var old = State;
        var next = Reconcile();
        var spirits = next.Spirits.Values.Where(s => Rules.Spirits.GetValueOrDefault(s.Id)?.Item == itemId).ToList();
        if (spirits.Count > 0)
        {
            await Player.SendPacket(AetherPackets.Spirits(this, spirits));
            if (!ReferenceEquals(old.Teams, next.Teams)) await Player.SendPacket(AetherPackets.Lineup(next, 1));
        }
        if (next.KnownChips.Contains(itemId))
            await Player.SendPacket(BasePacket.Create(CmdIds.AetherDivideSkillItemScNotify,
                new AetherDivideSkillItemScNotify { ItemId = (uint)itemId, Num = (uint)Owned(itemId) }));
        if (next.Badges.Length != old.Badges.Length)
            await Player.SendPacket(BasePacket.Create(CmdIds.AetherDivideTainerInfoScNotify,
                new AetherDivideTainerInfoScNotify { FOCACJHLKDB = (uint)TrainerLevel }));
        if (!ReferenceEquals(old, next)) await Advance();
    }

    public (int Count, int Owner) Chip(int id)
    {
        var owner = State.Spirits.Values.FirstOrDefault(s => s.Chips.ContainsValue(id));
        return (Owned(id), owner?.Id ?? 0);
    }

    public Retcode SetTeam(uint slot, IEnumerable<uint> members)
    {
        lock (_gate)
        {
            var ids = members.Select(id => (int)id).ToArray();
            if (!CanManage || !ValidSlot(slot) || ids.Length > 4) return Retcode.RetAetherDivideLineupInvalid;
            var state = Reconcile();
            var selected = ids.Where(id => id != 0).ToArray();
            if (selected.Length == 0 && slot == state.CurrentSlot) return Retcode.RetAetherDivideNoLineup;
            if (selected.Distinct().Count() != selected.Length ||
                selected.Any(id => !state.Spirits.ContainsKey(id) || !Rules.Spirits.ContainsKey(id)) ||
                selected.Count(id => Rules.Spirits[id].Elite) > 1) return Retcode.RetAetherDivideLineupInvalid;
            Save(state with { Teams = new(state.Teams) { [(int)slot] = ids } });
            return Retcode.RetSucc;
        }
    }

    public Retcode Select(uint slot)
    {
        lock (_gate)
        {
            if (!CanManage || !ValidSlot(slot) || State.Teams.GetValueOrDefault((int)slot)?.Any(id => id > 0) != true)
                return Retcode.RetAetherDivideNoLineup;
            Save(State with { CurrentSlot = (int)slot });
            return Retcode.RetSucc;
        }
    }

    public (Retcode Result, AetherSpirit? Spirit, int Item) Equip(int id, int slot, int? chip)
    {
        lock (_gate)
        {
            var state = State;
            if (!CanManage || !state.Spirits.TryGetValue(id, out var spirit) ||
                !Rules.Spirits.TryGetValue(id, out var row) || slot <= 0 || slot > row.SlotLevels.Length ||
                spirit.Level < row.SlotLevels[slot - 1]) return (Retcode.RetReqParaInvalid, null, 0);
            var chips = new Dictionary<int, int>(spirit.Chips);
            var old = chips.GetValueOrDefault(slot);
            if (chip is { } item)
            {
                if (!Rules.Chips.Contains(item) || Owned(item) <= 0 || Chip(item).Owner != 0 || old != 0)
                    return (Retcode.RetReqParaInvalid, null, 0);
                chips[slot] = item;
            }
            else if (!chips.Remove(slot)) return (Retcode.RetReqParaInvalid, null, 0);
            var changed = spirit with { Chips = chips };
            Save(state with { Spirits = new(state.Spirits) { [id] = changed } });
            return (Retcode.RetSucc, changed, chip ?? old);
        }
    }

    public async ValueTask<(Retcode Result, AetherSpirit? Spirit)> Train(int id, uint first, uint second)
    {
        AetherSpirit promoted;
        List<ItemData> changed;
        lock (_gate)
        {
            if (!CanManage || !State.Spirits.TryGetValue(id, out var spirit) ||
                !Rules.Spirits.TryGetValue(id, out var row) || Player.InventoryManager is not { } bag ||
                (long)first + second is <= 0 or > int.MaxValue)
                return (Retcode.RetReqParaInvalid, null);
            var points = (int)(first + second);
            if (spirit.Level >= MaxLevel || spirit.Level + 1 > row.Costs.Length ||
                points > row.Costs.Skip(spirit.Level).Take(MaxLevel - spirit.Level).Sum() - spirit.Exp)
                return (Retcode.RetReqParaInvalid, null);
            var fragments = Fragments(id);
            var common = Owned(Rules.CommonExp);
            // Only accept a split that can actually be paid from the two stacks. A single
            // nonzero quantity with no matching fragments necessarily means common data.
            var specific = first <= fragments && second <= common ? (int)first :
                second <= fragments && first <= common ? (int)second : -1;
            if (specific < 0) return (Retcode.RetItemNotEnough, null);
            var exp = spirit.Exp + points;
            var level = spirit.Level;
            while (level < MaxLevel && level < row.Costs.Length && row.Costs[level] > 0 && exp >= row.Costs[level])
                exp -= row.Costs[level++];
            promoted = spirit with { Level = level, Exp = exp };
            var roster = State with { Spirits = new(State.Spirits) { [id] = promoted } };
            var rc = bag.TrainSpirit(Data, roster, row.Item, specific, Rules.CommonExp, points - specific, out changed);
            if (rc != Retcode.RetSucc) return (rc, null);
        }
        await Player.SendPacket(new PacketPlayerSyncScNotify(changed));
        await Advance();
        return (Retcode.RetSucc, promoted);
    }
}
