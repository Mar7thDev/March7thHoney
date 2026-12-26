using March7thHoney.Data;
using March7thHoney.Database;
using March7thHoney.Database.Inventory;
using March7thHoney.Database.SpaceZoo;
using March7thHoney.Enums.Item;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Inventory;

public partial class InventoryManager
{
    // The exchange buys one ingredient for credits. A mutation consumes one ingredient together with
    // the pending specimen. Both operations share the inventory lock used by fixed activity rewards.
    internal Retcode CommitSpaceZooItem(int itemId, int price, PlayerSpaceZooData owner, SpaceZooRecord? mutation,
        out ItemData? changed)
    {
        changed = null;
        if (owner.Uid != Player.Uid || !GameData.ItemConfigData.TryGetValue(itemId, out var config) ||
            config.ItemMainType is not (ItemMainTypeEnum.Material or ItemMainTypeEnum.Usable) ||
            (mutation == null ? price <= 0 : price != 0))
            return Retcode.RetSpaceZooActivityCatConfigNotFound;
        lock (_fixedRewardGate)
        {
            var player = Player.Data;
            var balance = player.Scoin;
            if (balance < price) return Retcode.RetSpaceZooActivityCatMoneyNotEnough;
            var before = Data.MaterialItems;
            var items = new List<ItemData>(before);
            var index = items.FindIndex(i => i.ItemId == itemId);
            var stack = index < 0 ? new ItemData { ItemId = itemId } : items[index].Clone();
            if (mutation == null)
            {
                if (stack.Count < 0 || stack.Count == int.MaxValue || config.PileLimit > 0 && stack.Count >= config.PileLimit)
                    return Retcode.RetSpaceZooActivityCatBagFull;
                stack.Count++;
            }
            else
            {
                if (stack.Count <= 0) return Retcode.RetSpaceZooActivityCatItemNotEnough;
                stack.Count--;
            }
            if (stack.Count == 0) items.RemoveAt(index);
            else if (index < 0) items.Add(stack);
            else items[index] = stack;
            var prior = owner.Collection;
            try
            {
                DatabaseHelper.UpdateInstancesAtomically(Player.Uid, () =>
                {
                    player.Scoin = balance - price;
                    Data.MaterialItems = items;
                    if (mutation != null) owner.Collection = mutation;
                }, () =>
                {
                    player.Scoin = balance;
                    Data.MaterialItems = before;
                    owner.Collection = prior;
                }, owner, Data, player);
                changed = stack;
                return Retcode.RetSucc;
            }
            catch (Exception error)
            {
                new Logger("Inventory").Error($"Cannot commit Critter Pick item for UID {Player.Uid}", error);
                return Retcode.RetSystemBusy;
            }
        }
    }
}
