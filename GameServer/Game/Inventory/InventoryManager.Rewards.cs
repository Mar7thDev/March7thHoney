using March7thHoney.Data;
using March7thHoney.Data.Excel;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Item;
using March7thHoney.GameServer.Server.Packet.Send.PlayerSync;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Inventory;

public partial class InventoryManager
{
    public async ValueTask<List<ItemData>> HandleReward(int rewardId, bool notify = false, bool sync = true)
    {
        GameData.RewardDataData.TryGetValue(rewardId, out var rewardData);
        if (rewardData == null) return [];
        List<ItemData> items = [];

        foreach (var item in rewardData.GetItems())
        {
            var i = await AddItem(item.Item1, item.Item2, notify, sync: false);
            if (i != null) items.Add(i);
        }

        if (sync)
            await Player.SendPacket(new PacketPlayerSyncScNotify(items));

        var hCoin = await AddItem((int)VirtualItemEnum.Hcoin, rewardData.Hcoin, notify, sync: false);
        if (hCoin != null)
            items.Add(hCoin);

        return items;
    }

    public async ValueTask<List<ItemData>> HandleMappingInfo(int mappingId, int worldLevel, bool bonus = false)
    {
        // calculate drops
        List<ItemData> items = [];
        List<ItemData> resItems = [];
        var mapping = DropRow(mappingId, worldLevel);
        if (mapping != null)
        {
            // Trailblaze EXP is paid once per run from the table, ahead of the drops. Double-drop events repeat the
            // materials, not the EXP for the same stamina.
            var exp = bonus ? 0 : ClearExp(mappingId, worldLevel);
            if (exp > 0) items.Add(new ItemData { ItemId = (int)VirtualItemEnum.PlayerExp, Count = exp });

            foreach (var item in mapping.DropItemList)
            {
                if (item.ItemID == (int)VirtualItemEnum.PlayerExp) continue;
                var random = Random.Shared.Next(0, 101);

                if (random <= item.Chance)
                {
                    var amount = item.ItemNum > 0 ? item.ItemNum : Random.Shared.Next(item.MinCount, item.MaxCount + 1);

                    GameData.ItemConfigData.TryGetValue(item.ItemID, out var itemData);
                    if (itemData == null) continue;

                    items.Add(new ItemData
                    {
                        ItemId = item.ItemID,
                        Count = amount * ConfigManager.Config.ServerOption.ValidFarmingDropRate()
                    });
                }
            }

            // Generate relics
            var relicDrops = mapping.GenerateRelicDrops();

            // Let AddItem notify relics count exceeding limit
            items.AddRange(Data.RelicItems.Count + relicDrops.Count - 1 > GameConstants.INVENTORY_MAX_RELIC
                ? relicDrops[..(GameConstants.INVENTORY_MAX_RELIC - Data.RelicItems.Count + 1)]
                : relicDrops);

            foreach (var item in items)
            {
                var i = (await Player.InventoryManager!.AddItem(item.ItemId, item.Count,
                    item.ItemId == (int)VirtualItemEnum.PlayerExp))!;
                i.Count = item.Count; // return the all thing

                resItems.Add(i);
            }
        }

        return resItems;
    }

    /// <summary>
    ///     The row a farming run draws its drops from. The table lists nothing at some world levels of a stage (in
    ///     4.8.0 every calyx and Stagnant Shadow at 6, among others), while the run costs the same Trailblaze Power.
    ///     Such a level draws from the nearest lower level with drops, or else from the nearest higher one.
    /// </summary>
    public static MappingInfoExcel? DropRow(int mappingId, int worldLevel)
    {
        MappingInfoExcel? Row(int level) => GameData.MappingInfoData.GetValueOrDefault(mappingId * 10 + level);
        static bool HasDrops(MappingInfoExcel? row) => row != null && (row.DropRelicItemList.Count > 0 ||
            row.DropItemList.Any(item => item.ItemID != (int)VirtualItemEnum.PlayerExp));

        var own = Row(worldLevel);
        if (HasDrops(own)) return own;
        for (var level = worldLevel - 1; level >= 0; level--)
            if (HasDrops(Row(level)))
                return Row(level);
        for (var level = worldLevel + 1; level <= 6; level++)
            if (HasDrops(Row(level)))
                return Row(level);
        return own;
    }

    /// <summary>
    ///     The Trailblaze EXP a farming run pays: MappingInfo's preview item 22 (calyx 50, cavern 200, stagnant shadow
    ///     and echo of war 150). Some world level rows list no items at all, so those take the amount of another row
    ///     of the same stage.
    /// </summary>
    public static int ClearExp(int mappingId, int worldLevel)
    {
        int Listed(int level) => GameData.MappingInfoData.GetValueOrDefault(mappingId * 10 + level)?.DisplayItemList
            .FirstOrDefault(item => item.ItemID == (int)VirtualItemEnum.PlayerExp)?.ItemNum ?? 0;

        var exp = Listed(worldLevel);
        if (exp > 0 || !(GameData.CocoonConfigData.Values.Any(c => c.MappingInfoID == mappingId) ||
                         GameData.FarmElementByIdData.Values.Any(f => f.MappingInfoID == mappingId))) return exp;
        for (var level = 0; exp <= 0 && level <= 6; level++) exp = Listed(level);
        return exp;
    }
}
