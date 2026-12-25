using March7thHoney.Data;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Item;
using March7thHoney.GameServer.Game.Pet;
using March7thHoney.GameServer.Server.Packet.Send.PlayerSync;

namespace March7thHoney.GameServer.Game.Inventory;

public partial class InventoryManager
{
    /// <summary>
    /// GM clear of one owned stack/currency, not item consumption. Never deletes characters,
    /// equipment, relics or permanent unlocks, and does not trigger UseItem quest rewards.
    /// </summary>
    public async ValueTask<(bool Supported, long Count)> ClearItemById(int itemId)
    {
        if (GameData.AvatarConfigData.ContainsKey(itemId) || GameData.EquipmentConfigData.ContainsKey(itemId) ||
            GameData.RelicConfigData.ContainsKey(itemId) ||
            !GameData.ItemConfigData.TryGetValue(itemId, out var config)) return (false, 0);

        if (config.ItemMainType == ItemMainTypeEnum.Virtual)
        {
            var balance = GetRemovableCount(itemId);
            if ((VirtualItemEnum)itemId is not (VirtualItemEnum.Hcoin or VirtualItemEnum.Scoin or
                VirtualItemEnum.Mcoin or VirtualItemEnum.TalentPoint)) return (false, 0);
            if (balance == 0) return (true, 0);
            var removedCurrency = await RemoveItem(itemId, (int)balance);
            return removedCurrency == null ? (false, 0) : (true, balance);
        }

        if (config.ItemMainType is not (ItemMainTypeEnum.Material or ItemMainTypeEnum.Mission or
            ItemMainTypeEnum.Usable or ItemMainTypeEnum.Pet)) return (false, 0);

        long removed;
        lock (Data)
        {
            // Remove every matching stack, including duplicate rows from an old save.
            removed = Data.MaterialItems.Where(item => item.ItemId == itemId)
                .Sum(item => (long)Math.Max(item.Count, 0));
            Data.MaterialItems.RemoveAll(item => item.ItemId == itemId);
        }
        MarkDirty();
        if (config.ItemMainType == ItemMainTypeEnum.Pet)
            Player.GetComponentOrDefault<PetManager>()?.Reconcile();
        // A zero-count update removes the client's stack, without granting an item or reward.
        await Player.SendPacket(new PacketPlayerSyncScNotify(new ItemData { ItemId = itemId, Count = 0 }));
        return (true, removed);
    }
}
