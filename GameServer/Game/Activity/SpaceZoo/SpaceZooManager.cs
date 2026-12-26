using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Inventory;
using March7thHoney.Database.SpaceZoo;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.GameServer.Server.Packet.Send.PlayerSync;
using March7thHoney.GameServer.Server.Packet.Send.SpaceZoo;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.SpaceZoo;

/// <summary>Critter Pick (异宠拾遗). The collection and research history survive deleting a specimen.</summary>
public sealed class SpaceZooManager(PlayerInstance player) : BasePlayerComponent(player)
{
    public const int ResearchItem = 281004;
    private const int Module = 3000801;
    private static SpaceZooConfig Config => GameData.SpaceZooConfig;
    private readonly PlayerSpaceZooData _data =
        DatabaseHelper.Instance!.GetInstanceOrCreateNew<PlayerSpaceZooData>(player.Uid);
    private readonly Lock _gate = new();

    public SpaceZooRecord Collection => _data.Collection;
    private bool Finished(int step) => step == 0 || Player.MissionManager is { } missions &&
        (missions.GetSubMissionStatus(step) == MissionPhaseEnum.Finish ||
         missions.GetMainMissionStatus(step / 100) == MissionPhaseEnum.Finish);
    private bool Open => MissionManager.IsActivityModuleScheduled(Module) && Config.Capacity > 0 &&
                         (!Player.MissionEnabled || Player.Data.Level >= 21 && Finished(801620103));

    private bool MaterialOpen(SpaceZooMaterial item) => item.Mission == 0 ||
        Player.MissionManager?.GetMainMissionStatus(item.Mission) is MissionPhaseEnum.Accept or MissionPhaseEnum.Finish;

    private void Save(SpaceZooRecord next)
    {
        _data.Collection = next;
        DatabaseHelper.MarkDirty(Player.Uid);
    }

    private static SpaceZooRecord Discover(SpaceZooRecord state, Critter cat)
    {
        var found = cat.Features.Where(id => Config.Features.GetValueOrDefault(id) > 0)
            .Except(state.Features).ToArray();
        var rare = cat.Special != 0 && !state.Specials.Contains(cat.Special);
        return state with
        {
            Features = [.. state.Features, .. found],
            Specials = rare ? [.. state.Specials, cat.Special] : state.Specials,
            Points = state.Points + found.Sum(id => Config.Features[id]) +
                     (rare ? Config.Specials[cat.Special].Points : 0)
        };
    }

    // The login query can precede the tutorial. Subsequent story grants use an add notification
    // so an already open page never needs to reconnect to see the new parents.
    private (SpaceZooRecord State, Critter[] Added) Reconcile()
    {
        lock (_gate)
        {
            var state = Collection;
            if (!Open) return (state, []);
            var added = new List<Critter>();
            if (state.Cattery.Length < Config.SlotMissions.Length)
                state = state with { Cattery = [.. state.Cattery, .. new uint[Config.SlotMissions.Length - state.Cattery.Length]] };
            foreach (var (id, row) in Config.Templates.OrderBy(row => row.Key))
            {
                if (!Finished(row.Mission) || state.Cats.Any(cat => cat.Template == id) ||
                    state.NextId == uint.MaxValue || row.Features.Length != 6 ||
                    row.Features.Any(f => !Config.Features.ContainsKey(f))) continue;
                var special = Config.Specials.FirstOrDefault(pair => pair.Value.Hidden &&
                    Matches(pair.Value.Pattern, row.Features)).Key;
                var cat = new Critter { Id = state.NextId, Template = id, Features = row.Features, Special = special };
                added.Add(cat);
                state = Discover(state with { NextId = state.NextId + 1, Cats = [.. state.Cats, cat] }, cat);
            }
            if (!ReferenceEquals(state, Collection)) Save(state);
            return (state, [.. added]);
        }
    }

    public async ValueTask<SpaceZooRecord> Query()
    {
        var (state, added) = Reconcile();
        if (added.Length > 0) await Advance(true);
        return state;
    }

    public async ValueTask OnMissionFinished(int id)
    {
        if (id != 414011902 && (id < 801620100 || id > 801620399)) return;
        if (!Config.Templates.Values.Any(row => row.Mission == id)) return;
        var (_, added) = Reconcile();
        if (added.Length == 0) return;
        await Player.SendPacket(SpaceZooPackets.Added(added));
        await Advance(true);
    }

    public int Progress(MissionFinishTypeEnum type, int parameter)
    {
        var state = Collection;
        return type switch
        {
            MissionFinishTypeEnum.SpaceZooHybridCount => state.Born,
            MissionFinishTypeEnum.SpaceZooUnlockSpecialCount => state.Specials.Length,
            MissionFinishTypeEnum.SpaceZooUnlockSpecialID => state.Specials.Contains((uint)parameter) ? 1 : 0,
            MissionFinishTypeEnum.SpaceZooOpCatteryCount => state.Placed,
            MissionFinishTypeEnum.SpaceZooExpPoint => state.Points,
            MissionFinishTypeEnum.SpaceZooExpLevel => Config.Levels.Count(points => points <= state.Points),
            MissionFinishTypeEnum.SpaceZooUnlockFeatureCount => state.Features.Length,
            _ => 0
        };
    }

    private static readonly MissionFinishTypeEnum[] Goals =
    [
        MissionFinishTypeEnum.SpaceZooHybridCount, MissionFinishTypeEnum.SpaceZooUnlockSpecialCount,
        MissionFinishTypeEnum.SpaceZooUnlockSpecialID, MissionFinishTypeEnum.SpaceZooOpCatteryCount,
        MissionFinishTypeEnum.SpaceZooExpPoint, MissionFinishTypeEnum.SpaceZooExpLevel,
        MissionFinishTypeEnum.SpaceZooUnlockFeatureCount
    ];

    public async ValueTask Advance(bool syncPoints)
    {
        if (syncPoints) await Player.SendPacket(SpaceZooPackets.Research(Collection.Points));
        if (Player.MissionManager is not { } missions) return;
        foreach (var type in Goals) await missions.HandleFinishType(type, null, false);
        if (Player.QuestManager is { } quests) await quests.SyncQuest();
    }

    private static bool CanInherit(Critter a, Critter b, uint[] target) => target.Length == 6 &&
        Enumerable.Range(0, 3).All(i => target[i] == 0 || a.Features[i] == target[i] || b.Features[i] == target[i]);

    private static uint[] ChildFeatures(SpaceZooRecord state, Critter a, Critter b, uint[]? pattern)
    {
        // Only the first three channels inherit. Prefer a combination not yet in the bag, as the
        // client marks a pairing exhausted when all its possible base combinations are present.
        uint[] Channel(int i) => pattern?[i] is > 0 and var feature ? [feature] :
            a.Features[i] == b.Features[i] ? [a.Features[i]] : [a.Features[i], b.Features[i]];
        var combinations = (from body in Channel(0)
            from color in Channel(1)
            from hat in Channel(2)
            select new uint[] { body, color, hat, 400, 500, 600 }).ToArray();
        var missing = combinations.Where(f => !state.Cats.Any(cat =>
            cat.Features.AsSpan(0, 3).SequenceEqual(f.AsSpan(0, 3)))).ToArray();
        var choices = missing.Length == 0 ? combinations : missing;
        return choices[Random.Shared.Next(choices.Length)];
    }

    private static bool Matches(uint[] pattern, uint[] features) =>
        pattern.Length == features.Length && !pattern.Where((id, i) => id != 0 && id != features[i]).Any();

    private bool Eligible(SpaceZooRare row) => !row.Hidden && Finished(row.Mission) &&
        Config.Materials.TryGetValue(row.Item, out var material) && MaterialOpen(material);

    public (Retcode Result, Critter? Child, SpaceZooRecord State) Breed(IReadOnlyList<uint> parents)
    {
        lock (_gate)
        {
            var state = Collection;
            if (!Open || !Finished(801620111)) return (Retcode.RetSpaceZooActivityCatCondNotMatch, null, state);
            if (parents.Count != 2 || parents[0] == parents[1]) return (Retcode.RetSpaceZooActivityCatParamInvalid, null, state);
            var a = state.Cats.FirstOrDefault(cat => cat.Id == parents[0]);
            var b = state.Cats.FirstOrDefault(cat => cat.Id == parents[1]);
            if (a == null || b == null) return (Retcode.RetSpaceZooActivityCatNotFound, null, state);
            if (state.Cats.Any(cat => cat.Options.Length > 0))
                return (Retcode.RetSpaceZooActivityCatStateError, null, state);
            var reserved = Config.Templates.Keys.Count(id => !state.Cats.Any(cat => cat.Template == id));
            if (state.Cats.Length + reserved >= Config.Capacity || state.NextId == uint.MaxValue)
                return (Retcode.RetSpaceZooActivityCatBagFull, null, state);
            if ((!Finished(801620105) && state.Born > 0) || (!Finished(801620107) && state.Born >= 2))
                return (Retcode.RetSpaceZooActivityCatCondNotMatch, null, state);

            var chances = new Dictionary<uint, uint>(state.Chances);
            var scripted = Player.MissionEnabled && !Finished(801620108) && state.Born < Config.Tutorial.Length;
            uint[]? pattern = scripted ? Config.Tutorial[state.Born] : null;
            if (pattern != null && !CanInherit(a, b, pattern)) return (Retcode.RetSpaceZooActivityCatCondNotMatch, null, state);

            // Breed weights are server data. Prefer a feasible undiscovered species, increasing its
            // chance on each compatible pairing until the client limit guarantees an event.
            uint potential = 0;
            var allowMutation = Finished(801620107) && (!scripted || state.Born + 1 == Config.Tutorial.Length);
            if (allowMutation)
            {
                var candidate = Config.Specials.Where(pair => Eligible(pair.Value) &&
                        CanInherit(a, b, pair.Value.Pattern) && (!scripted || pair.Key == 10001))
                    .OrderBy(pair => state.Specials.Contains(pair.Key)).ThenByDescending(pair => chances.GetValueOrDefault(pair.Key))
                    .FirstOrDefault();
                if (candidate.Value != null)
                {
                    var step = (uint)Math.Max(1, (int)Math.Ceiling(100d / Math.Max(1, Config.MutationLimit)));
                    var chance = Math.Min(100u, chances.GetValueOrDefault(candidate.Key) + step);
                    chances[candidate.Key] = chance;
                    if (scripted || Random.Shared.Next(100) < chance)
                    {
                        potential = candidate.Key;
                        pattern ??= candidate.Value.Pattern;
                    }
                }
            }
            var features = ChildFeatures(state, a, b, pattern);
            uint[] options = [];
            if (potential != 0)
                options = [Config.Specials[potential].Item];
            else if (allowMutation)
                options = Config.Materials.Where(row => MaterialOpen(row.Value) && row.Value.Hats.Contains(features[2]))
                    .Select(row => row.Key).ToArray();

            var cat = new Critter { Id = state.NextId, Features = features, Options = options, PotentialSpecial = potential };
            var next = Discover(state with
            {
                NextId = state.NextId + 1, Cats = [.. state.Cats, cat], Born = state.Born + 1, Chances = chances
            }, cat);
            Save(next);
            return (Retcode.RetSucc, cat, next);
        }
    }

    public (Retcode Result, Critter? Cat, SpaceZooRecord State, ItemData? Cost) Mutate(uint id, uint item)
    {
        lock (_gate)
        {
            var state = Collection;
            if (!Open) return (Retcode.RetSpaceZooActivityCatCondNotMatch, null, state, null);
            var index = Array.FindIndex(state.Cats, c => c.Id == id);
            if (index < 0) return (Retcode.RetSpaceZooActivityCatNotFound, null, state, null);
            var cat = state.Cats[index];
            if (cat.Options.Length == 0) return (Retcode.RetSpaceZooActivityCatNotToMutate, null, state, null);
            var features = cat.Features.ToArray();
            uint special = 0;
            if (item != 0)
            {
                if (!cat.Options.Contains(item) || !Config.Materials.TryGetValue(item, out var material) ||
                    !MaterialOpen(material) || !Config.Features.ContainsKey(material.Feature) ||
                    material.Feature / 100 is < 4 or > 6)
                    return (Retcode.RetSpaceZooActivityCatParamInvalid, null, state, null);
                features[material.Feature / 100 - 1] = material.Feature;
                if (cat.PotentialSpecial != 0 && Config.Specials.TryGetValue(cat.PotentialSpecial, out var row) &&
                    Eligible(row) && row.Item == item && Matches(row.Pattern, features))
                    special = cat.PotentialSpecial;
            }

            var changed = cat with { Options = [], Features = features, Special = special, PotentialSpecial = 0 };
            var cats = state.Cats.ToArray();
            cats[index] = changed;
            var chances = new Dictionary<uint, uint>(state.Chances);
            if (special != 0) chances[special] = 0;
            var next = Discover(state with { Cats = cats, Chances = chances }, changed);
            if (item == 0)
            {
                Save(next);
                return (Retcode.RetSucc, changed, next, null);
            }
            if (item > int.MaxValue || Player.InventoryManager is not { } inventory)
                return (Retcode.RetSpaceZooActivityCatParamInvalid, null, state, null);
            var rc = inventory.CommitSpaceZooItem((int)item, 0, _data, next, out var stack);
            return rc == Retcode.RetSucc ? (rc, changed, next, stack) : (rc, null, state, null);
        }
    }

    public async ValueTask<Retcode> Exchange(uint item)
    {
        ItemData? stack;
        lock (_gate)
        {
            if (!Open || !Config.Materials.TryGetValue(item, out var row) || item > int.MaxValue ||
                Player.InventoryManager is not { } inventory || !MaterialOpen(row) ||
                !Collection.Cats.Any(cat => cat.Options.Contains(item)))
                return Retcode.RetSpaceZooActivityCatCondNotMatch;
            // The prompt offers a purchase only while the player is missing the selected ingredient.
            if (inventory.GetRemovableCount((int)item) > 0) return Retcode.RetSpaceZooActivityCatStateError;
            var rc = inventory.CommitSpaceZooItem((int)item, row.Cost, _data, null, out stack);
            if (rc != Retcode.RetSucc || stack == null) return rc;
        }
        await Player.SendPacket(new PacketPlayerSyncScNotify(Player.ToProto()));
        await Player.SendPacket(new PacketPlayerSyncScNotify(stack));
        if (Player.MissionManager is { } missions)
            await missions.HandleFinishType(MissionFinishTypeEnum.GetItem,
                new ItemData { ItemId = (int)item, Count = 1 }.ToProto());
        return Retcode.RetSucc;
    }

    public (Retcode Result, uint[] Slots) Place(uint first, uint second, uint operation)
    {
        lock (_gate)
        {
            var state = Collection;
            var slots = state.Cattery;
            bool Slot(uint value) => value > 0 && value <= slots.Length && value <= Config.SlotMissions.Length;
            bool Unlocked(uint value) => Slot(value) && Finished(Config.SlotMissions[value - 1]);
            if (!Open || operation > 3 || first == second || !Slot(first) && !Slot(second))
                return (Retcode.RetSpaceZooActivityCatParamInvalid, slots);
            // Cattery IDs are one-based. Instance IDs start outside their domain, so a slot move,
            // a removal (empty occupant) and placing an owned cat are unambiguous by their operands.
            var (slot, target) = Slot(first) ? (first, second) : (second, first);
            if (!Unlocked(slot) || Slot(target) && !Unlocked(target))
                return (Retcode.RetSpaceZooActivityCatCatteryLocked, slots);
            var next = slots.ToArray();
            if (Slot(target))
            {
                (next[slot - 1], next[target - 1]) = (next[target - 1], next[slot - 1]);
            }
            else
            {
                if (target != 0)
                {
                    var cat = state.Cats.FirstOrDefault(c => c.Id == target);
                    if (cat == null) return (Retcode.RetSpaceZooActivityCatNotFound, slots);
                    if (cat.Options.Length > 0) return (Retcode.RetSpaceZooActivityCatStateError, slots);
                    var old = Array.IndexOf(next, target);
                    if (old >= 0) next[old] = next[slot - 1];
                }
                next[slot - 1] = target;
            }
            if (!next.SequenceEqual(slots))
                Save(state with { Cattery = next, Placed = Math.Max(state.Placed, next.Count(id => id != 0)) });
            return (Retcode.RetSucc, next);
        }
    }

    public Retcode Release(IReadOnlyList<uint> ids)
    {
        lock (_gate)
        {
            var state = Collection;
            var unique = ids.ToHashSet();
            if (!Open || ids.Count == 0 || unique.Count != ids.Count)
                return Retcode.RetSpaceZooActivityCatParamInvalid;
            var selected = state.Cats.Where(c => unique.Contains(c.Id)).ToArray();
            if (selected.Length != ids.Count) return Retcode.RetSpaceZooActivityCatNotFound;
            if (selected.Any(c => state.Cattery.Contains(c.Id))) return Retcode.RetSpaceZooActivityCatOutNow;
            if (selected.Any(c => c.Template != 0 || c.Options.Length != 0)) return Retcode.RetSpaceZooActivityCatStateError;
            Save(state with { Cats = state.Cats.Where(c => !unique.Contains(c.Id)).ToArray() });
            return Retcode.RetSucc;
        }
    }
}
