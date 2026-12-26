using March7thHoney.Data;
using March7thHoney.Database;
using March7thHoney.Database.AetherDivide;
using March7thHoney.Database.Inventory;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Inventory;

public partial class InventoryManager
{
    internal Retcode CaptureSpirit(PlayerAetherDivideData receipt, AetherRecord captured, int item)
    {
        if (receipt.Uid != Player.Uid || !GameData.ItemConfigData.TryGetValue(item, out var row))
            return Retcode.RetItemConfigNotExist;
        lock (_fixedRewardGate)
        {
            var before = Data.MaterialItems;
            var next = new List<ItemData>(before);
            var index = next.FindIndex(it => it.ItemId == item);
            var updated = index < 0 ? new ItemData { ItemId = item } : next[index].Clone();
            if (updated.Count < 0 || updated.Count >= row.PileLimit) return Retcode.RetItemCountInvalid;
            updated.Count++;
            if (index < 0) next.Add(updated);
            else next[index] = updated;
            var prior = receipt.Roster;
            try
            {
                DatabaseHelper.UpdateInstancesAtomically(Player.Uid, () =>
                {
                    Data.MaterialItems = next;
                    receipt.Roster = captured;
                }, () =>
                {
                    Data.MaterialItems = before;
                    receipt.Roster = prior;
                }, receipt, Data);
                return Retcode.RetSucc;
            }
            catch (Exception ex)
            {
                new Logger("Inventory").Error($"Cannot save Aether Spirit capture for UID {Player.Uid}", ex);
                return Retcode.RetSystemBusy;
            }
        }
    }

    internal Retcode TrainSpirit(PlayerAetherDivideData receipt, AetherRecord trained,
        int fragmentId, int fragments, int commonId, int common, out List<ItemData> changed)
    {
        changed = [];
        if (receipt.Uid != Player.Uid || fragmentId == commonId || fragments < 0 || common < 0 ||
            fragments == 0 && common == 0) return Retcode.RetReqParaInvalid;
        lock (_fixedRewardGate)
        {
            var before = Data.MaterialItems;
            var next = new List<ItemData>(before);
            foreach (var (id, cost, keep) in new[] { (fragmentId, fragments, 1), (commonId, common, 0) })
            {
                if (cost == 0) continue;
                var index = next.FindIndex(item => item.ItemId == id);
                if (index < 0 || next[index].Count < (long)cost + keep) return Retcode.RetItemNotEnough;
                var updated = next[index].Clone();
                updated.Count -= cost;
                if (updated.Count == 0) next.RemoveAt(index);
                else next[index] = updated;
                changed.Add(updated);
            }
            var old = receipt.Roster;
            try
            {
                DatabaseHelper.UpdateInstancesAtomically(Player.Uid, () =>
                {
                    Data.MaterialItems = next;
                    receipt.Roster = trained;
                }, () =>
                {
                    Data.MaterialItems = before;
                    receipt.Roster = old;
                }, receipt, Data);
                return Retcode.RetSucc;
            }
            catch (Exception ex)
            {
                new Logger("Inventory").Error($"Cannot store Aether Spirit training for UID {Player.Uid}", ex);
                changed = [];
                return Retcode.RetSystemBusy;
            }
        }
    }
}
