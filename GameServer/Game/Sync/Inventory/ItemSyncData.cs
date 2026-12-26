using March7thHoney.Data;
using March7thHoney.Data.Excel;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Item;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Sync;

/// <summary>Routes a single item into the right PlayerSync list (equipment / relic / material) by its main type.</summary>
public class ItemSyncData(ItemData item) : BaseSyncData
{
    /// <summary>
    ///     Skill cores and Aether Spirit fragments. The client builds them from the Aetherium Wars replies as their own
    ///     classes. A copy in a material list is stored as a plain ItemData, and AetherDivideModule._SyncInventory then
    ///     throws an InvalidCastException that aborts the whole reply.
    /// </summary>
    public static bool IsAetherItem(ItemConfigExcel item) =>
        item.ItemSubType is ItemSubTypeEnum.AetherSkill or ItemSubTypeEnum.AetherSpirit;

    public override void SyncData(in PlayerSyncScNotify notify)
    {
        GameData.ItemConfigData.TryGetValue(item.ItemId, out var itemConfig);
        if (itemConfig == null) return;
        switch (itemConfig.ItemMainType)
        {
            case ItemMainTypeEnum.Equipment:
                if (item.Count > 0)
                    notify.EquipmentList.Add(item.ToEquipmentProto());
                else
                    notify.DelEquipmentList.Add((uint)item.UniqueId);
                break;
            case ItemMainTypeEnum.Relic:
                if (item.Count > 0)
                    notify.RelicList.Add(item.ToRelicProto());
                else
                    notify.DelRelicList.Add((uint)item.UniqueId);
                break;
            // Pet items are left out of the inventory sync: the official server delivers pet instances only through
            // GetPetDataScRsp / PetDataChangeScNotify, and a pet in material form in material_list makes the Lua of
            // the 4.6 pet page raise a FindPetInstanceByItem error.
            case ItemMainTypeEnum.Virtual when (VirtualItemEnum)item.ItemId is
                VirtualItemEnum.RogueRewardKey or VirtualItemEnum.RogueSuperRewardKey:
            case ItemMainTypeEnum.Mission:
            case ItemMainTypeEnum.Material when !IsAetherItem(itemConfig):
            case ItemMainTypeEnum.Usable:
                notify.MaterialList.Add(item.ToMaterialProto());
                break;
        }
    }
}
