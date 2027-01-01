using March7thHoney.Data;
using March7thHoney.Data.Excel;
using March7thHoney.Database;
using March7thHoney.Database.Inventory;
using March7thHoney.Database.Player;
using March7thHoney.Enums.Item;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.DailyActive;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Shop;

public class ShopManager(PlayerInstance player) : BasePlayerManager(player)
{
    /// <summary>Upper bound on one purchase of an item without a pile limit.</summary>
    private const int DefaultMaxBuyCount = 9999;
    private readonly SemaphoreSlim _limitedPurchase = new(1, 1);

    /// <summary>
    ///     A world shop's reputation level and the reputation held within it. The level follows from the total of the
    ///     shop's reputation item: reaching level N takes TotalItem of level N - 1.
    /// </summary>
    public (int Level, int Exp) GetCityLevel(CityShopConfigExcel city)
    {
        var total = (Player.PlayerUnlockData!.CityShopSpent ?? []).GetValueOrDefault(city.ShopID);
        var level = 1;
        var spent = 0L;
        while (level < city.MaxLevel && GameData.CityShopRewardListData.GetValueOrDefault(
                   city.RewardListGroupID * 100 + level) is { } row && total >= row.TotalItem)
        {
            spent = row.TotalItem;
            level++;
        }

        return (level, (int)Math.Min(total - spent, int.MaxValue));
    }

    public ulong GetCityTaken(int shopId) =>
        (ulong)Player.PlayerUnlockData!.CityShopTaken.GetValueOrDefault(shopId);

    /// <summary>How often a limited goods was bought in its current refresh period; 0 for goods without a limit.</summary>
    public int GetGoodsBuyTimes(ShopGoodsConfigExcel goods) => GetPurchases(goods).Count;

    private (int? Period, int Count) GetPurchases(ShopGoodsConfigExcel goods)
    {
        if (LimitPeriod(goods) is not { } period) return (null, 0);
        var bought = Player.PlayerUnlockData!.ShopGoodsBought.GetValueOrDefault(goods.GoodsID);
        return (period, bought?.Period == period ? bought.Count : 0);
    }

    /// <summary>
    ///     First day (yyyyMMdd) of the refresh period a goods limit counts in now, 0 when it never refreshes, or null
    ///     when the server does not limit the goods. CYCLE goods (shop 203, CycleDays 42) belong to the last group:
    ///     nothing states when a cycle begins, and the schedule of the same goods starts on 2023-12-25 in the 4.8.0
    ///     export but on 2023-10-30 in the 4.8.51 one, which is not a whole number of cycles apart.
    /// </summary>
    private int? LimitPeriod(ShopGoodsConfigExcel goods)
    {
        if (goods.LimitTimes <= 0) return null;
        var now = ServerTimeProvider.GetServerUnixSec(Player.Data);
        return goods.RefreshType switch
        {
            null or "" => 0,
            "DAILY" => DailyResetClock.DayKey(now, DailyResetClock.UtcOffsetHours, DailyResetClock.ResetHour),
            "WEEK" => DailyResetClock.WeekKey(now, DailyResetClock.UtcOffsetHours, DailyResetClock.ResetHour),
            "MONTH" => DailyResetClock.MonthKey(now, DailyResetClock.UtcOffsetHours, DailyResetClock.ResetHour),
            _ => null
        };
    }

    public async ValueTask<(Retcode retcode, List<ItemData> items)> TakeCityReward(int shopId, int level)
    {
        if (!GameData.CityShopConfigData.TryGetValue(shopId, out var city)) return (Retcode.RetShopNotOpen, []);
        if (level < 1 || level > city.MaxLevel || GameData.CityShopRewardListData.GetValueOrDefault(
                city.RewardListGroupID * 100 + level) is not { RewardID: > 0 } row) return (Retcode.RetFail, []);
        if (level > GetCityLevel(city).Level) return (Retcode.RetCityLevelNotMeet, []);
        var bit = 1L << level;
        var taken = Player.PlayerUnlockData!.CityShopTaken.GetValueOrDefault(shopId);
        if ((taken & bit) != 0) return (Retcode.RetCityLevelRewardTaken, []);

        // Recorded before the payout, so a repeated request cannot pay twice; saved together with the items.
        using var hold = DatabaseHelper.HoldFlush(Player.Uid);
        Player.PlayerUnlockData.CityShopTaken[shopId] = taken | bit;
        DatabaseHelper.MarkDirty(Player.Uid);
        return (Retcode.RetSucc, await Player.InventoryManager!.HandleReward(row.RewardID));
    }

    public async ValueTask<(Retcode retcode, List<ItemData> items)> BuyItem(int shopId, int goodsId, long count)
    {
        GameData.ShopConfigData.TryGetValue(shopId, out var shopConfig);
        if (shopConfig == null) return (Retcode.RetFail, []);
        var goods = shopConfig.Goods.Find(g => g.GoodsID == goodsId);
        if (goods == null) return (Retcode.RetFail, []);
        GameData.ItemConfigData.TryGetValue(goods.ItemID, out var itemConfig);
        if (itemConfig == null) return (Retcode.RetItemConfigNotExist, []);

        // Shop 379 sells appearance 451001 once. The bag item is also the ownership record for
        // appearances obtained elsewhere.
        var skin = itemConfig.ItemSubType == ItemSubTypeEnum.FlyingSaucerSkin;
        if (!skin && LimitPeriod(goods) == null) return await BuyItemCore(goods, itemConfig, count);
        if (skin && count != 1) return (Retcode.RetSingleBuyLimit, []);

        // Never check a limit while an earlier purchase is still syncing, and never save the charge without the goods
        // and the count.
        await _limitedPurchase.WaitAsync();
        try
        {
            if (skin && OwnsSaucerSkin(goods.ItemID)) return (Retcode.RetBuyTimesLimit, []);
            using var hold = DatabaseHelper.HoldFlush(Player.Uid);
            return await BuyItemCore(goods, itemConfig, count);
        }
        finally
        {
            _limitedPurchase.Release();
        }
    }

    public bool OwnsSaucerSkin(int itemId) =>
        GameData.ItemConfigData.GetValueOrDefault(itemId)?.ItemSubType == ItemSubTypeEnum.FlyingSaucerSkin &&
        Player.InventoryManager?.GetRemovableCount(itemId) > 0;

    private async ValueTask<(Retcode retcode, List<ItemData> items)> BuyItemCore(ShopGoodsConfigExcel goods,
        ItemConfigExcel itemConfig, long count)
    {
        var inventory = Player.InventoryManager!;
        // The request counts goods rows, and a row can hold several items: 10000 credits, 480 enemy materials.
        var size = Math.Max(goods.ItemCount, 1);
        var (maxCount, limitRetcode) = itemConfig.ItemMainType switch
        {
            ItemMainTypeEnum.Equipment => (
                (GameConstants.INVENTORY_MAX_EQUIPMENT - inventory.Data.EquipmentItems.Count) / size,
                Retcode.RetEquipmentExceedLimit),
            ItemMainTypeEnum.Relic => ((GameConstants.INVENTORY_MAX_RELIC - inventory.Data.RelicItems.Count) / size,
                Retcode.RetRelicExceedLimit),
            _ => (itemConfig.PileLimit > 0 ? itemConfig.PileLimit / size
                : Math.Min(DefaultMaxBuyCount, int.MaxValue / size), Retcode.RetFail)
        };
        if (count < 1) return (Retcode.RetFail, []);
        var (period, bought) = GetPurchases(goods);
        if (period != null && bought + count > goods.LimitTimes) return (Retcode.RetBuyTimesLimit, []);
        if (count > maxCount) return (limitRetcode, []);

        // Counted before the charge: if syncing the charge to the client fails, the purchase must not stay uncounted.
        ShopPurchaseCount? previous = null;
        if (period != null)
        {
            var records = Player.PlayerUnlockData!.ShopGoodsBought;
            previous = records.GetValueOrDefault(goods.GoodsID);
            records[goods.GoodsID] = new ShopPurchaseCount { Period = period.Value, Count = bought + (int)count };
            DatabaseHelper.MarkDirty(Player.Uid);
        }

        var costs = goods.CostList.Where(cost => cost.Value != 0).Select(cost => (cost.Key, (long)cost.Value * count));
        if (!await inventory.TryRemoveItems(costs))
        {
            // Nothing was removed, so nothing was bought.
            if (previous != null) Player.PlayerUnlockData!.ShopGoodsBought[goods.GoodsID] = previous;
            else if (period != null) Player.PlayerUnlockData!.ShopGoodsBought.Remove(goods.GoodsID);
            return (Retcode.RetItemNotEnough, []);
        }

        if (GameData.CityShopConfigData.TryGetValue(goods.ShopID, out var city) &&
            goods.CostList.TryGetValue(city.ItemID, out var unitCost) && unitCost > 0)
        {
            Player.PlayerUnlockData!.CityShopSpent ??= [];
            Player.PlayerUnlockData.CityShopSpent[city.ShopID] =
                Player.PlayerUnlockData.CityShopSpent.GetValueOrDefault(city.ShopID) + unitCost * count;
            DatabaseHelper.MarkDirty(Player.Uid);
        }

        var amount = (int)count * size;
        var items = new List<ItemData>();
        if (itemConfig.ItemMainType is ItemMainTypeEnum.Equipment or ItemMainTypeEnum.Relic)
        {
            for (var i = 0; i < amount; i++)
            {
                var item = await Player.InventoryManager!.AddItem(itemConfig.ID, 1, false);
                if (item != null) items.Add(item);
            }
        }
        else
        {
            var item = await Player.InventoryManager!.AddItem(itemConfig.ID, amount, false);
            if (item != null)
            {
                if (GameData.ItemUseDataData.TryGetValue(item.ItemId, out var useData) && useData.IsAutoUse)
                {
                    var res = await Player.InventoryManager!.UseItem(item.ItemId, amount);
                    if (res.returnItems != null) items.AddRange(res.returnItems);
                }
                else
                {
                    items.Add(item);
                }
            }
        }

        if (Player.MissionManager != null)
            await Player.MissionManager.HandleFinishType(MissionFinishTypeEnum.BuyShopGoods, goods);

        return (Retcode.RetSucc, items);
    }
}
