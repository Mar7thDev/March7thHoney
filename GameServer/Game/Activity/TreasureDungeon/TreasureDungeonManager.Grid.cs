using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database.TreasureDungeon;
using March7thHoney.Proto;
using static March7thHoney.Proto.TreasureDungeonRecordType;

namespace March7thHoney.GameServer.Game.Activity.TreasureDungeon;

public sealed partial class TreasureDungeonManager
{
    private static bool IsEnemy(TreasureTile tile) => !tile.Empty &&
        Config.Grids.GetValueOrDefault(tile.Rule)?.Type == "Enemy";

    private static IEnumerable<int> Neighbors(int index)
    {
        for (var y = Math.Max(0, index / 5 - 1); y <= Math.Min(4, index / 5 + 1); y++)
        for (var x = Math.Max(0, index % 5 - 1); x <= Math.Min(4, index % 5 + 1); x++)
            if (y * 5 + x != index) yield return y * 5 + x;
    }

    private static bool IsLocked(TreasureRun run, int index)
    {
        var tile = run.Tiles[index];
        if (tile.Empty) return false;
        if (tile.Open) return Config.Grids[tile.Rule].Type switch
        {
            "KeyDoor" => !run.Key,
            "FinalDoor" => run.Tiles.Any(IsEnemy),
            _ => false
        };
        foreach (var n in Neighbors(index))
        {
            var other = run.Tiles[n];
            if (other.Open && IsEnemy(other) && Config.Grids[other.Rule].Effect == "LockAround") return true;
        }
        return false;
    }

    private static bool CanInteract(TreasureRun run, int index) =>
        run.Tiles[index] is { Open: true, Empty: false } && !IsLocked(run, index);

    private static uint Stacks(TreasureRun run, int index, TreasureGridBuffRule buff) =>
        buff.Type == "EnhanceByAroundUnopenGrid"
            ? (uint)Math.Min(buff.MaxLevel, Neighbors(index).Count(n => !run.Tiles[n].Open))
            : run.Tiles[index].Stacks;

    private static bool LoadFloor(TreasureRun run, TreasureRunRule rule, uint number, List<ENGHACADBKI> records)
    {
        if (!rule.Floors.TryGetValue(number, out var floor) || floor.Maps.Length == 0 ||
            floor.Buffs.Any(id => !Config.Buffs.ContainsKey(id))) return false;
        var map = floor.Maps[Random.Shared.Next(floor.Maps.Length)];
        if (!Config.Maps.TryGetValue(map, out var slots) || slots.Length != 25) return false;
        run.Map = map;
        run.Floor = number;
        run.Key = false;
        run.Actions = 0;
        run.Tiles.Clear();
        foreach (var id in run.Buffs.Keys.ToArray())
            if (Config.Buffs.GetValueOrDefault(id)?.Carry != true) run.Buffs.Remove(id);
        if (floor.Recovery > 0) RecoverExplore(run, rule, floor.Recovery, records);
        var exposed = new HashSet<uint>();
        foreach (var id in floor.Buffs)
        {
            var buff = Config.Buffs[id];
            run.Buffs[id] = buff.Uses;
            if (buff.Type == "ShowGridsAtBegining") exposed.UnionWith(buff.Show);
        }

        foreach (var id in slots)
        {
            var tile = CreateTile(id, run.World);
            if (tile == null) return false;
            run.Tiles.Add(tile);
            if (Config.Grids[id].Effect == "ShowAtBegining" || exposed.Contains(id))
                Reveal(run, run.Tiles.Count - 1, records);
        }
        return true;
    }

    private static TreasureTile? CreateTile(uint id, int world)
    {
        if (!Config.Grids.TryGetValue(id, out var grid)) return null;
        var tile = new TreasureTile { Rule = id, Param = grid.Param };
        switch (grid.Type)
        {
            case "Enemy":
                if (!Config.Enemies.TryGetValue(grid.Param, out var enemy) || enemy.Events.Length == 0) return null;
                tile.Event = enemy.Events[Random.Shared.Next(enemy.Events.Length)];
                if (!GameData.PlaneEventData.TryGetValue(tile.Event * 10 + world, out var row) ||
                    row.EventID != tile.Event || row.WorldLevel != world || row.StageID <= 0 ||
                    !GameData.StageConfigData.ContainsKey(row.StageID)) return null;
                tile.Param = (uint)row.StageID;
                break;
            case "TrialAvatarRandom":
            case "ItemRandom":
                if (grid.Choices.Length == 0) return null;
                tile.Param = grid.Choices[Random.Shared.Next(grid.Choices.Length)];
                if (grid.Type == "TrialAvatarRandom" ? !Config.Trials.ContainsKey(tile.Param) :
                    !Config.Items.ContainsKey(tile.Param)) return null;
                break;
            case "Item":
                if (!Config.Items.ContainsKey(tile.Param)) return null;
                break;
            case "KeyDoor" or "FinalDoor" or "Avatar" or "Normal" or "Key":
                break;
            default: return null;
        }
        return tile;
    }

    private static void Reveal(TreasureRun run, int index, List<ENGHACADBKI> records)
    {
        var tile = run.Tiles[index];
        var grid = Config.Grids[tile.Rule];
        tile.Open = true;
        tile.Empty = grid.Type is "Normal" or "Avatar";
        if (grid.Type == "Key" && !run.Key)
        {
            run.Key = true;
            records.Add(Record(TreasureDungeonRecordUnlockDoor, 1, index));
        }
        if (grid.OnOpen == 0 || !Config.GridBuffs.TryGetValue(grid.OnOpen, out var buff)) return;
        tile.Timer = buff.Params.FirstOrDefault();
        tile.Stacks = buff.Type == "EnhanceAfterAction" ? 0u : 1u;
    }

    internal Step Flip(OpenTreasureDungeonGridCsReq request)
    {
        var id = request.EICEKDBENKM;
        if (Player.BattleInstance != null || _encounter != null) return Busy;
        if (!Current(id, request.GDNEHLEOMOM, out var index, out var rule)) return Invalid;
        var data = Copy();
        var run = data.Runs[id];
        if (run.Tiles[index].Open || IsLocked(run, index)) return Invalid;
        List<ENGHACADBKI> records = [];
        Spend(run, rule, rule.Cost, records);
        if (Alive(run))
        {
            Reveal(run, index, records);
            if (!Tick(run, rule, index, records)) return Missing;
        }
        return Alive(run) ? Store(data, run, records) : End(data, run, false, records);
    }

    private bool Current(uint id, uint grid, out int index, out TreasureRunRule rule)
    {
        index = (int)grid;
        if (Config.Dungeons.TryGetValue(id, out var configured) && Unlocked(configured) &&
            Data.Progress.Active == id && Data.Progress.Runs.TryGetValue(id, out var run) && grid < 25 &&
            run.Tiles.Count == 25 && configured.Floors.ContainsKey(run.Floor))
        {
            rule = configured;
            return true;
        }
        rule = new TreasureRunRule();
        return false;
    }

    internal Step Interact(InteractTreasureDungeonGridCsReq request)
    {
        var id = request.EICEKDBENKM;
        if (Player.BattleInstance != null || _encounter != null) return Busy;
        if (!Current(id, request.GDNEHLEOMOM, out var index, out var rule)) return Invalid;
        var data = Copy();
        var run = data.Runs[id];
        var tile = run.Tiles[index];
        if (!CanInteract(run, index)) return Invalid;
        List<ENGHACADBKI> records = [];
        switch (Config.Grids[tile.Rule].Type)
        {
            case "KeyDoor" or "FinalDoor":
                data.Floors[id] = Math.Max(run.Floor, data.Floors.GetValueOrDefault(id));
                tile.Empty = true;
                if (run.Floor == rule.Floors.Count) return End(data, run, true, records);
                if (!LoadFloor(run, rule, run.Floor + 1, records)) return Missing;
                break;
            case "Key":
                tile.Empty = true;
                break;
            case "Item" or "ItemRandom":
                if (!Grant(data, run, rule, tile.Param, 1, records)) return Missing;
                tile.Empty = true;
                break;
            case "TrialAvatarRandom":
                if (!Config.Trials.TryGetValue(tile.Param, out var trial)) return Missing;
                if (run.Members.All(m => m.Id != trial))
                {
                    if (!TryAddMember(run, trial, true)) return Invalid;
                    if (run.Selected.Count < 4) run.Selected.Add(trial);
                    run.FoundTrials[trial] = run.FoundTrials.GetValueOrDefault(trial) + 1;
                    records.Add(Record(TreasureDungeonRecordAddTrialAvatar, (int)trial, index));
                }
                tile.Empty = true;
                break;
            default:
                return Invalid;
        }
        return Store(data, run, records);
    }

    internal Step Use(UseTreasureDungeonItemCsReq request)
    {
        var id = request.EICEKDBENKM;
        if (Player.BattleInstance != null || _encounter != null) return Busy;
        if (!Current(id, request.GDNEHLEOMOM, out var index, out var rule) ||
            Config.Items.GetValueOrDefault(request.ItemId)?.Type != "KillEnemy") return Invalid;
        var data = Copy();
        var run = data.Runs[id];
        var tile = run.Tiles[index];
        if (!CanInteract(run, index) || !IsEnemy(tile) || run.Items.GetValueOrDefault(request.ItemId) <= 0 ||
            Config.Enemies.GetValueOrDefault(Config.Grids[tile.Rule].Param)?.Level != 1) return Invalid;
        if (--run.Items[request.ItemId] == 0) run.Items.Remove(request.ItemId);
        List<ENGHACADBKI> records = [];
        if (!Defeat(run, index, records) || !Tick(run, rule, index, records)) return Missing;
        return Alive(run) ? Store(data, run, records) : End(data, run, false, records);
    }

    private static bool Defeat(TreasureRun run, int index, List<ENGHACADBKI> records)
    {
        var grid = Config.Grids[run.Tiles[index].Rule];
        run.Kills++;
        records.Add(Record(grid.SubType == 0 ? TreasureDungeonRecordKill : TreasureDungeonRecordSpecialMonsterKill,
            (int)grid.Param, index));
        if (Config.GridBuffs.GetValueOrDefault(grid.OnOpen)?.Type == "AuraAroundMazeBuff")
            records.Add(Record(TreasureDungeonRecordEnemyAuraRemove, (int)grid.OnOpen, index));
        if (CreateTile(grid.Replace, run.World) is not { } replacement) return false;
        run.Tiles[index] = replacement;
        Reveal(run, index, records);
        if (!run.Tiles.Any(IsEnemy)) records.Add(Record(TreasureDungeonRecordUnlockDoor, 1, index));
        return true;
    }
}
