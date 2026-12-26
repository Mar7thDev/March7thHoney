using March7thHoney.Data.Custom;
using March7thHoney.Database.TreasureDungeon;
using March7thHoney.Proto;
using static March7thHoney.Proto.TreasureDungeonRecordType;

namespace March7thHoney.GameServer.Game.Activity.TreasureDungeon;

public sealed partial class TreasureDungeonManager
{
    private static bool Alive(TreasureRun run) => run.Members.Any(member => member.Hp > 0);

    private static void Spend(TreasureRun run, TreasureRunRule rule, int cost, List<ENGHACADBKI> records)
    {
        var fromExplore = Math.Min(run.Explore, cost);
        run.Spent += (uint)fromExplore;
        run.Explore -= fromExplore;
        if (fromExplore > 0) records.Add(Record(TreasureDungeonRecordSubExplore, fromExplore));
        if (fromExplore == cost) return;
        var damage = rule.Damage * (cost - fromExplore);
        foreach (var member in run.Members.Where(m => m.Hp > 0 && run.Selected.Contains(m.Id)))
        {
            member.Hp = Math.Max(0, member.Hp - damage);
            if (member.Hp == 0) RecordDeath(member, records);
        }
        records.Add(Record(TreasureDungeonRecordSubHpNoExplore, damage));
        UpdateSurvivors(run, records);
    }

    private static void RecordDeath(TreasureMember member, List<ENGHACADBKI> records) =>
        records.Add(Record(member.Trial ? TreasureDungeonRecordTrialAvatarDead : TreasureDungeonRecordAvatarDead,
            (int)member.Id));

    private static void UpdateSurvivors(TreasureRun run, List<ENGHACADBKI> records)
    {
        run.Selected.RemoveAll(id => run.Members.All(member => member.Id != id || member.Hp == 0));
        if (run.Selected.Count != 0) return;
        if (run.Members.FirstOrDefault(member => member.Hp > 0) is { } replacement)
            run.Selected.Add(replacement.Id);
        else
            records.Add(Record(TreasureDungeonRecordAllAvatarDead));
    }

    private static void RecoverExplore(TreasureRun run, TreasureRunRule rule, int value, List<ENGHACADBKI> records)
    {
        var gain = Math.Min(value, rule.MaxExplore - run.Explore);
        run.Explore += gain;
        if (gain > 0) records.Add(Record(TreasureDungeonRecordAddExplore, gain));
        if (gain == value) return;
        var group = Config.Groups[rule.Group];
        var overflow = value - gain;
        records.Add(Record(TreasureDungeonRecordAddExploreOverflow, overflow));
        Heal(run, Math.Min(group.MaxHpConversion, group.HpConversion * overflow), records);
    }

    private static void Heal(TreasureRun run, int value, List<ENGHACADBKI> records)
    {
        foreach (var member in run.Members.Where(m => m.Hp > 0))
            member.Hp = Math.Min(10000, member.Hp + value);
        records.Add(Record(TreasureDungeonRecordAddHp, value));
    }

    private static bool Grant(TreasureProgress data, TreasureRun run, TreasureRunRule rule, uint id, int count,
        List<ENGHACADBKI> records)
    {
        if (count is <= 0 or > 100 || !Config.Items.TryGetValue(id, out var item)) return false;
        var amount = item.Value * count;
        var stats = data.Groups[rule.Group];
        var group = Config.Groups[rule.Group];
        switch (item.Type)
        {
            case "ExploreRecovery":
                RecoverExplore(run, rule, amount, records);
                break;
            case "HPRecovery":
                Heal(run, amount, records);
                break;
            case "AttackAdd":
                var attack = Math.Min(amount, group.MaxAttack - stats.Attack);
                stats.Attack += attack;
                records.Add(Record(TreasureDungeonRecordAddAttack, attack));
                break;
            case "DefenceAdd":
                var defence = Math.Min(amount, group.MaxDefence - stats.Defence);
                stats.Defence += defence;
                records.Add(Record(TreasureDungeonRecordAddDefence, defence));
                break;
            case "KillEnemy":
                run.Items[id] = run.Items.GetValueOrDefault(id) + count;
                break;
            case "Buff":
                var buffId = (uint)item.Value;
                if (!Config.Buffs.TryGetValue(buffId, out var buff)) return false;
                if (buff.Group != 0)
                    foreach (var other in run.Buffs.Keys.Where(other =>
                                 Config.Buffs[other].Group == buff.Group).ToList())
                        run.Buffs.Remove(other);
                run.Buffs[buffId] = buff.Uses;
                records.Add(Record(TreasureDungeonRecordAddBuff, item.Value));
                break;
            case "ItemChest":
                if (item.Params is not [var child, var quantity] ||
                    Config.Items.GetValueOrDefault(child)?.Type == "ItemChest" || quantity is 0 or > 100) return false;
                records.Add(Record(TreasureDungeonRecordOpenItemChest, (int)child));
                return Grant(data, run, rule, child, (int)quantity * count, records);
            default: return false;
        }
        run.FoundItems[id] = run.FoundItems.GetValueOrDefault(id) + (uint)count;
        return true;
    }

    private static bool Tick(TreasureRun run, TreasureRunRule rule, int excluded, List<ENGHACADBKI> records)
    {
        run.Actions++;
        // Capture the board before applying summons. A newly created enemy never acts on its own turn.
        var candidates = Enumerable.Range(0, run.Tiles.Count).Where(i => i != excluded && run.Tiles[i].Open &&
            IsEnemy(run.Tiles[i]) && run.Tiles[i].Timer > 0).ToArray();
        foreach (var index in candidates)
        {
            var tile = run.Tiles[index];
            if (--tile.Timer != 0) continue;
            var grid = Config.Grids[tile.Rule];
            if (!Config.GridBuffs.TryGetValue(grid.OnOpen, out var buff) || buff.Params is not [var turns, var effect])
                return false;
            tile.Timer = turns;
            switch (buff.Type)
            {
                case "CostExploreAfterAction":
                    Spend(run, rule, (int)effect, records);
                    if (!Alive(run)) return true;
                    break;
                case "SummonAfterAction":
                    var free = Enumerable.Range(0, run.Tiles.Count).Where(i => run.Tiles[i].Empty).ToArray();
                    if (free.Length == 0) break;
                    var slot = free[Random.Shared.Next(free.Length)];
                    if (CreateTile(effect, run.World) is not { } summon) return false;
                    run.Tiles[slot] = summon;
                    Reveal(run, slot, records);
                    records.Add(Record(TreasureDungeonRecordSummon, (int)effect, slot));
                    break;
                case "EnhanceAfterAction":
                    tile.Stacks = Math.Min(tile.Stacks + 1, (uint)buff.MaxLevel);
                    records.Add(Record(TreasureDungeonRecordEnemyEnhance, (int)tile.Stacks, index));
                    break;
                case "ReplaceAfterAction":
                    // A fleeing key carrier must leave its key behind. No other victory loot is generated.
                    if (CreateTile(grid.Replace == 2 ? 2 : effect, run.World) is not { } replacement) return false;
                    run.Tiles[index] = replacement;
                    Reveal(run, index, records);
                    records.Add(Record(TreasureDungeonRecordSpecialMonsterRun, (int)grid.Param, index));
                    break;
                default: return false;
            }
        }
        return true;
    }
}
