using March7thHoney.Data;
using March7thHoney.Data.Excel;
using March7thHoney.Database;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Item;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Shop;

public class ShopManager(PlayerInstance player) : BasePlayerManager(player)
{
    /// <summary>Upper bound on one purchase of an item without a pile limit.</summary>
    private const int DefaultMaxBuyCount = 9999;
    private readonly SemaphoreSlim _skinPurchase = new(1, 1);

    /// <summary>
    ///     A world shop's reputation level and the reputation held within it. The level follows from the total of the
    ///     shop's reputation item: reaching level N takes TotalItem of level N - 1.
    /// </summary>
    public (int Level, int Exp) GetCityLevel(CityShopConfigExcel city)
    {
        var total = Player.InventoryManager?.GetItem(city.ItemID)?.Count ?? 0;
        var level = 1;
        var spent = 0;
        while (level < city.MaxLevel && GameData.CityShopRewardListData.GetValueOrDefault(
                   city.RewardListGroupID * 100 + level) is { } row && total >= row.TotalItem)
        {
            spent = row.TotalItem;
            level++;
        }

        return (level, total - spent);
    }

    public ulong GetCityTaken(int shopId) =>
        (ulong)Player.PlayerUnlockData!.CityShopTaken.GetValueOrDefault(shopId);

    public int GetGoodsBuyTimes(int goodsId) =>
        (Player.PlayerUnlockData!.ShopGoodsBought ?? []).GetValueOrDefault(goodsId);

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

        if (itemConfig.ItemSubType != ItemSubTypeEnum.FlyingSaucerSkin)
            return await BuyItemCore(goods, itemConfig, count);

        // Shop 379 sells appearance 451001 once. The bag item is also the ownership record for
        // appearances obtained elsewhere. Never charge again while the first purchase is syncing.
        if (count != 1) return (Retcode.RetSingleBuyLimit, []);
        await _skinPurchase.WaitAsync();
        try
        {
            if (OwnsSaucerSkin(goods.ItemID)) return (Retcode.RetBuyTimesLimit, []);
            using var hold = DatabaseHelper.HoldFlush(Player.Uid);
            return await BuyItemCore(goods, itemConfig, count);
        }
        finally
        {
            _skinPurchase.Release();
        }
    }

    public bool OwnsSaucerSkin(int itemId) =>
        GameData.ItemConfigData.GetValueOrDefault(itemId)?.ItemSubType == ItemSubTypeEnum.FlyingSaucerSkin &&
        Player.InventoryManager?.GetRemovableCount(itemId) > 0;

    private async ValueTask<(Retcode retcode, List<ItemData> items)> BuyItemCore(ShopGoodsConfigExcel goods,
        ItemConfigExcel itemConfig, long count)
    {
        var inventory = Player.InventoryManager!;
        var (maxCount, limitRetcode) = itemConfig.ItemMainType switch
        {
            ItemMainTypeEnum.Equipment => (GameConstants.INVENTORY_MAX_EQUIPMENT - inventory.Data.EquipmentItems.Count,
                Retcode.RetEquipmentExceedLimit),
            ItemMainTypeEnum.Relic => (GameConstants.INVENTORY_MAX_RELIC - inventory.Data.RelicItems.Count,
                Retcode.RetRelicExceedLimit),
            _ => (itemConfig.PileLimit > 0 ? itemConfig.PileLimit : DefaultMaxBuyCount, Retcode.RetFail)
        };
        if (count < 1) return (Retcode.RetFail, []);
        var bought = Player.PlayerUnlockData!.ShopGoodsBought?.GetValueOrDefault(goods.GoodsID) ?? 0;
        if (goods.LimitTimes > 0 && bought + count > goods.LimitTimes) return (Retcode.RetBuyTimesLimit, []);
        if (count > maxCount) return (limitRetcode, []);

        var costs = goods.CostList.Where(cost => cost.Value != 0).Select(cost => (cost.Key, (long)cost.Value * count));
        if (!await inventory.TryRemoveItems(costs)) return (Retcode.RetItemNotEnough, []);

        if (goods.LimitTimes > 0)
        {
            Player.PlayerUnlockData.ShopGoodsBought ??= [];
            Player.PlayerUnlockData.ShopGoodsBought[goods.GoodsID] = bought + (int)count;
            DatabaseHelper.MarkDirty(Player.Uid);
        }

        var items = new List<ItemData>();
        if (itemConfig.ItemMainType is ItemMainTypeEnum.Equipment or ItemMainTypeEnum.Relic)
        {
            for (var i = 0; i < count; i++)
            {
                var item = await Player.InventoryManager!.AddItem(itemConfig.ID, 1, false);
                if (item != null) items.Add(item);
            }
        }
        else
        {
            var item = await Player.InventoryManager!.AddItem(itemConfig.ID, (int)count, false);
            if (item != null)
            {
                if (GameData.ItemUseDataData.TryGetValue(item.ItemId, out var useData) && useData.IsAutoUse)
                {
                    var res = await Player.InventoryManager!.UseItem(item.ItemId);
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
