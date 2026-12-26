using March7thHoney.Data;
using March7thHoney.Database;
using March7thHoney.Database.Inventory;
using March7thHoney.Database.PlayerReturn;
using March7thHoney.Enums.Item;
using March7thHoney.GameServer.Server.Packet.Send.PlayerSync;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Inventory;

public partial class InventoryManager
{
    // A return sign request can combine several days with one optional light cone. The cone can
    // also arrive later, on its own. In both cases the same transaction must cover every receipt.
    internal Retcode CommitReturnRewards(IReadOnlyList<int> fixedRewards, int coneId, int extraJade,
        PlayerReturnData receipt, Action claim, Action undo, out List<ItemData> items)
    {
        items = [];
        lock (_fixedRewardGate)
        {
            if (receipt.Uid != Player.Uid || extraJade < 0 ||
                fixedRewards.Count == 0 && coneId == 0 && extraJade == 0)
                return Retcode.RetPlayerReturnConfigError;
            if (extraJade > 0 && (Player.Data.Hcoin > int.MaxValue - extraJade ||
                fixedRewards.Any(id => GameData.RewardDataData.GetValueOrDefault(id)?.Hcoin != 0)))
                return Retcode.RetPlayerReturnConfigError;

            var oldEquipment = Data.EquipmentItems;
            var oldUnique = Data.NextUniqueId;
            var oldJade = Player.Data.Hcoin;
            ItemData? cone = null;
            if (coneId != 0)
            {
                if (oldEquipment.Count >= GameConstants.INVENTORY_MAX_EQUIPMENT)
                    return Retcode.RetEquipmentExceedLimit;
                if (oldUnique is < 0 or int.MaxValue || oldEquipment.Any(item => item.UniqueId == oldUnique + 1) ||
                    !GameData.EquipmentConfigData.ContainsKey(coneId) ||
                    GameData.ItemConfigData.GetValueOrDefault(coneId) is not
                        { ItemMainType: ItemMainTypeEnum.Equipment, Rarity: ItemRarityEnum.VeryRare })
                    return Retcode.RetPlayerReturnConfigError;
                cone = new ItemData
                {
                    UniqueId = oldUnique + 1, ItemId = coneId, Count = 1, Level = 1, Rank = 1,
                    Locked = Player.Data.PrivacySettings.AutoLockHighRarityItems ?? true
                };
            }

            void Commit()
            {
                if (cone != null)
                {
                    Data.EquipmentItems = [.. oldEquipment, cone];
                    Data.NextUniqueId = cone.UniqueId;
                }
                Player.Data.Hcoin += extraJade;
                claim();
            }

            void Rollback()
            {
                Data.EquipmentItems = oldEquipment;
                Data.NextUniqueId = oldUnique;
                Player.Data.Hcoin = oldJade;
                undo();
            }

            if (fixedRewards.Count > 0)
            {
                var code = CommitFixedRewardsCore(fixedRewards, receipt, Commit, Rollback, out var granted, 0);
                if (code != Retcode.RetSucc) return code;
                items = granted;
            }
            else
            {
                try
                {
                    DatabaseHelper.UpdateInstancesAtomically(Player.Uid, Commit, Rollback, receipt, Data, Player.Data);
                }
                catch (Exception error)
                {
                    new Logger("Inventory").Error($"Unable to commit return rewards for UID {Player.Uid}", error);
                    return Retcode.RetSystemBusy;
                }
            }

            if (cone != null) items.Add(cone);
            if (extraJade > 0) items.Add(new ItemData { ItemId = (int)VirtualItemEnum.Hcoin, Count = extraJade });
            return Retcode.RetSucc;
        }
    }

    internal async ValueTask NotifyReturnRewards(List<ItemData> items)
    {
        foreach (var cone in items.Where(item => item.UniqueId > 0))
            await Player.SendPacket(new PacketPlayerSyncScNotify(cone));
        await NotifyFixedRewards(items, countReturnJade: false);
    }
}
