using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Avatar;
using March7thHoney.Enums.Item;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Server.Packet.Send.Player;
using March7thHoney.GameServer.Server.Packet.Send.PlayerSync;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Inventory;

internal sealed record PlanarPayout(List<ItemData> Drops, List<ItemData> Bonus, ItemData? Keys, int Power,
    bool LevelChanged);

public partial class InventoryManager
{
    private const int Key = (int)VirtualItemEnum.RogueRewardKey;
    private const int InstantKey = (int)VirtualItemEnum.RogueSuperRewardKey;

    internal Retcode PricePlanar(int runs, bool instant, out int keys, out int power)
    {
        keys = power = 0;
        var rules = GameData.PlanarOrnaments;
        if (runs < 1 || runs > rules.MaximumRuns || rules.KeyCost <= 0 || rules.Stamina <= 0 ||
            (long)rules.KeyCost * runs > int.MaxValue || (long)rules.Stamina * runs > int.MaxValue)
            return Retcode.RetReqParaInvalid;
        var stock = Math.Max(0, GetVirtualItemCount(instant ? InstantKey : Key) ?? 0);
        if (instant)
        {
            keys = runs;
            return stock >= runs ? Retcode.RetSucc : Retcode.RetItemNotEnough;
        }
        var covered = Math.Min(runs, stock / rules.KeyCost);
        keys = covered * rules.KeyCost;
        power = (runs - covered) * rules.Stamina;
        return power <= Player.Data.Stamina ? Retcode.RetSucc : Retcode.RetRogueStaminaNotEnough;
    }

    internal async ValueTask<Retcode> ExchangeImmersifiers(uint count)
    {
        var cost = GameData.PlanarOrnaments.Stamina;
        if (count == 0 || cost <= 0 || (long)count * cost > int.MaxValue ||
            !GameData.ItemConfigData.TryGetValue(Key, out var row)) return Retcode.RetReqParaInvalid;
        var power = cost * (int)count;
        ItemData stack;
        lock (_fixedRewardGate)
        {
            var player = Player.Data;
            if (power > player.Stamina) return Retcode.RetRogueStaminaNotEnough;
            var before = Data.MaterialItems;
            var items = new List<ItemData>(before);
            var index = items.FindIndex(item => item.ItemId == Key);
            stack = index < 0 ? new ItemData { ItemId = Key } : items[index].Clone();
            if (stack.Count < 0 || stack.Count + (long)count > row.PileLimit) return Retcode.RetReqParaInvalid;
            stack.Count += (int)count;
            if (index < 0) items.Add(stack);
            else items[index] = stack;
            var prior = player.Stamina;
            try
            {
                DatabaseHelper.UpdateInstancesAtomically(Player.Uid, () =>
                {
                    Data.MaterialItems = items;
                    player.Stamina -= power;
                }, () =>
                {
                    Data.MaterialItems = before;
                    player.Stamina = prior;
                }, Data, player);
            }
            catch (Exception ex)
            {
                new Logger("Inventory").Error($"Cannot exchange Immersifiers for UID {Player.Uid}", ex);
                return Retcode.RetSystemBusy;
            }
        }
        await Player.SendPacket(new PacketPlayerSyncScNotify(stack));
        await NotifyPlanarPower(power);
        if (Player.MissionManager is { } missions)
            await missions.HandleFinishType(MissionFinishTypeEnum.GetItem,
                new ItemData { ItemId = Key, Count = (int)count }.ToProto());
        return Retcode.RetSucc;
    }

    // A 713xxx entry in RogueTournCocoonConfig.DropList selects a rarity within the displayed pair.
    // The optional server-only roll tables are absent. Never choose a cavern piece or another set.
    private static List<ItemData>? RollPlanar(PlanarStage stage, int runs, int rate, ref int next)
    {
        List<ItemData> drops = [];
        if (runs == 0) return drops;
        var sets = stage.Fight.Sets;
        var pools = GameData.RelicConfigData.Values.Where(r =>
                r.Type is RelicTypeEnum.NECK or RelicTypeEnum.OBJECT && sets.Contains(r.SetID))
            .GroupBy(r => (int)r.Rarity - (int)RarityEnum.CombatPowerRelicRarity2 + 2)
            .ToDictionary(g => g.Key, g => g.ToArray());
        for (var i = 0; i < runs * rate; i++)
        foreach (var rarity in stage.Level.Rarities)
        {
            if (!pools.TryGetValue(rarity, out var pool) || pool.Length == 0) return null;
            var relic = pool[Random.Shared.Next(pool.Length)];
            if (!GameData.ItemConfigData.TryGetValue(relic.ID, out var item) ||
                !GameData.RelicMainAffixData.TryGetValue(relic.MainAffixGroup, out var main) || main.Count == 0 ||
                !GameData.RelicSubAffixData.TryGetValue(relic.SubAffixGroup, out var subs) || subs.Count < 5)
                return null;
            var drop = new ItemData { ItemId = relic.ID, UniqueId = ++next, Count = 1 };
            drop.AddRandomRelicMainAffix();
            if (drop.MainAffix <= 0 || !main.TryGetValue(drop.MainAffix, out var primary) ||
                subs.Values.Count(s => s.Property != primary.Property) < 4) return null;
            drop.InitRandomRelicSubAffixesByRarity(item.Rarity);
            drops.Add(drop);
        }
        return drops;
    }

    internal (Retcode Result, PlanarPayout? Payout) CommitPlanar(PlanarStage stage, int runs, int extras, bool instant,
        Action consume, Action restore, params BaseDatabaseDataHelper[] owners)
    {
        lock (_fixedRewardGate)
        {
            var price = PricePlanar(runs, instant, out var keys, out var power);
            if (price != Retcode.RetSucc) return (price, null);
            if (extras < 0 || extras > runs || stage.Level.Rarities.Length == 0)
                return (Retcode.RetReqParaInvalid, null);
            var rate = ConfigManager.Config.ServerOption.ValidFarmingDropRate();
            var quantity = (long)(runs + extras) * stage.Level.Rarities.Length * rate;
            if (quantity <= 0 || quantity > GameConstants.INVENTORY_MAX_RELIC - Data.RelicItems.Count ||
                Data.NextUniqueId > int.MaxValue - quantity) return (Retcode.RetRelicExceedLimit, null);
            var last = Data.NextUniqueId;
            var drops = RollPlanar(stage, runs, rate, ref last);
            var bonus = RollPlanar(stage, extras, rate, ref last);
            if (drops == null || bonus == null) return (Retcode.RetItemConfigNotExist, null);
            var player = Player.Data;
            var previous = (player.Stamina, player.Scoin, player.Exp, player.Level, player.WorldLevel);
            var inventory = (Data.MaterialItems, Data.RelicItems, Data.NextUniqueId);
            var materials = new List<ItemData>(Data.MaterialItems);
            var relics = new List<ItemData>(Data.RelicItems);
            relics.AddRange(drops);
            relics.AddRange(bonus);
            ItemData? remaining = null;
            if (keys > 0)
            {
                var index = materials.FindIndex(i => i.ItemId == (instant ? InstantKey : Key));
                if (index < 0 || materials[index].Count < keys) return (Retcode.RetItemNotEnough, null);
                remaining = materials[index].Clone();
                remaining.Count -= keys;
                if (remaining.Count == 0) materials.RemoveAt(index);
                else materials[index] = remaining;
            }

            // Use the project's relic-farming credit range while the server credit pool is unavailable.
            int Credits(int count) => count == 0 ? 0 :
                Random.Shared.Next(50 + stage.Level.WorldLevel * 10, 101 + stage.Level.WorldLevel * 10)
                * (int)FarmTypeEnum.RELIC * rate * count;
            var coins = Credits(runs);
            var extraCoins = Credits(extras);
            var exp = stage.Level.Experience * runs;
            if ((long)player.Scoin + coins + extraCoins > int.MaxValue || (long)player.Exp + exp > int.MaxValue)
                return (Retcode.RetFail, null);
            drops.Add(new ItemData { ItemId = (int)VirtualItemEnum.Scoin, Count = coins });
            if (exp > 0) drops.Add(new ItemData { ItemId = (int)VirtualItemEnum.PlayerExp, Count = exp });
            if (extraCoins > 0) bonus.Add(new ItemData { ItemId = (int)VirtualItemEnum.Scoin, Count = extraCoins });
            try
            {
                DatabaseHelper.UpdateInstancesAtomically(Player.Uid, () =>
                {
                    Data.MaterialItems = materials;
                    Data.RelicItems = relics;
                    Data.NextUniqueId = last;
                    player.Stamina -= power;
                    player.Scoin += coins + extraCoins;
                    player.Exp += exp;
                    Player.OnAddExp();
                    consume();
                }, () =>
                {
                    (Data.MaterialItems, Data.RelicItems, Data.NextUniqueId) = inventory;
                    (player.Stamina, player.Scoin, player.Exp, player.Level, player.WorldLevel) = previous;
                    restore();
                }, [Data, player, .. owners]);
            }
            catch (Exception ex)
            {
                new Logger("Inventory").Error($"Cannot commit ornament extraction for UID {Player.Uid}", ex);
                return (Retcode.RetSystemBusy, null);
            }
            return (Retcode.RetSucc, new PlanarPayout(drops, bonus, remaining, power, previous.Level != player.Level));
        }
    }

    private async ValueTask NotifyPlanarPower(int power)
    {
        if (power <= 0) return;
        await Player.SendPacket(new PacketStaminaInfoScNotify(Player));
        if (Player.MissionManager is { } missions)
            await missions.HandleFinishType(MissionFinishTypeEnum.UseItem,
                new ItemData { ItemId = (int)VirtualItemEnum.Stamina, Count = power });
    }

    internal async ValueTask NotifyPlanar(PlanarPayout payout, int count)
    {
        var items = payout.Drops.Concat(payout.Bonus).Where(i => i.UniqueId > 0).ToList();
        if (payout.Keys != null) items.Add(payout.Keys);
        await Player.SendPacket(new PacketPlayerSyncScNotify(items));
        await Player.SendPacket(new PacketPlayerSyncScNotify(Player.ToProto()));
        await NotifyPlanarPower(payout.Power);
        if (payout.LevelChanged) await Player.OnLevelUp();
        if (Player.MissionManager is not { } missions) return;
        if (payout.Keys != null)
            await missions.HandleFinishType(MissionFinishTypeEnum.UseItem,
                new ItemData { ItemId = payout.Keys.ItemId, Count = count - payout.Power / GameData.PlanarOrnaments.Stamina });
        await missions.TriggerCountEvent(MissionFinishTypeEnum.RogueTournFinishRelicCnt, count);
        await missions.HandleFinishType(MissionFinishTypeEnum.GetItem);
    }
}
