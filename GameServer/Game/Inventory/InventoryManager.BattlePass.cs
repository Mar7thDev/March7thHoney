using March7thHoney.Data;
using March7thHoney.Database;
using March7thHoney.Database.BattlePass;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Item;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Server.Packet.Send.PlayerSync;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Inventory;

public partial class InventoryManager
{
    // A single request can span many levels. Plan the entire credit before writing the receipts.
    internal Retcode CommitPassRewards(List<int> rewards, BattlePassData pass, Action claim, Action undo,
        out List<ItemData> items)
    {
        items = [];
        var totals = new Dictionary<int, long>();
        foreach (var rewardId in rewards)
        {
            if (!GameData.RewardDataData.TryGetValue(rewardId, out var reward)) return Retcode.RetFail;
            var drops = reward.GetItems();
            if (reward.Hcoin != 0) drops.Add(((int)VirtualItemEnum.Hcoin, reward.Hcoin));
            if (drops.Count == 0) return Retcode.RetFail;
            foreach (var (id, count) in drops)
            {
                if (count <= 0) return Retcode.RetFail;
                totals[id] = totals.GetValueOrDefault(id) + count;
            }
        }

        var player = Player.Data;
        var oldBalances = (player.Hcoin, player.Scoin, player.Mcoin);
        var oldStacks = Data.MaterialItems;
        var stacks = new List<ItemData>(oldStacks);
        foreach (var (id, amount) in totals)
        {
            if (amount > int.MaxValue || !GameData.ItemConfigData.TryGetValue(id, out var config))
                return Retcode.RetFail;
            var count = (int)amount;
            if (config.ItemMainType == ItemMainTypeEnum.Virtual)
            {
                if ((VirtualItemEnum)id is not (VirtualItemEnum.Hcoin or VirtualItemEnum.Scoin or VirtualItemEnum.Mcoin) ||
                    amount + GetRemovableCount(id) > int.MaxValue) return Retcode.RetFail;
            }
            else
            {
                // Unlocks, rolls and auto-use effects cannot be represented as a simple stack credit.
                if (config.ItemMainType != ItemMainTypeEnum.Material &&
                    !(config.ItemMainType == ItemMainTypeEnum.Usable &&
                      config.ItemSubType is ItemSubTypeEnum.Gift or ItemSubTypeEnum.ForceOpitonalGift or ItemSubTypeEnum.Food))
                    return Retcode.RetFail;
                if (GameData.ItemUseDataData.GetValueOrDefault(id)?.IsAutoUse == true) return Retcode.RetFail;
                var index = stacks.FindIndex(i => i.ItemId == id);
                var stack = index < 0 ? new ItemData { ItemId = id } : stacks[index].Clone();
                if (stack.Count < 0 || stack.Count + amount > int.MaxValue ||
                    config.PileLimit > 0 && stack.Count + amount > config.PileLimit) return Retcode.RetFail;
                stack.Count += count;
                if (index < 0) stacks.Add(stack);
                else stacks[index] = stack;
            }
            items.Add(new ItemData { ItemId = id, Count = count });
        }

        try
        {
            DatabaseHelper.UpdateInstancesAtomically(Player.Uid, () =>
            {
                player.Hcoin += (int)totals.GetValueOrDefault((int)VirtualItemEnum.Hcoin);
                player.Scoin += (int)totals.GetValueOrDefault((int)VirtualItemEnum.Scoin);
                player.Mcoin += (int)totals.GetValueOrDefault((int)VirtualItemEnum.Mcoin);
                Data.MaterialItems = stacks;
                claim();
            }, () =>
            {
                (player.Hcoin, player.Scoin, player.Mcoin) = oldBalances;
                Data.MaterialItems = oldStacks;
                undo();
            }, pass, Data, player);
        }
        catch (Exception error)
        {
            new Logger("BattlePass").Error($"Unable to commit pass rewards for UID {Player.Uid}", error);
            return Retcode.RetSystemBusy;
        }
        return Retcode.RetSucc;
    }

    internal async ValueTask NotifyPassRewards(List<ItemData> items)
    {
        var ids = items.Select(i => i.ItemId).ToHashSet();
        var stacks = Data.MaterialItems.Where(i => ids.Contains(i.ItemId)).ToList();
        if (stacks.Count > 0) await Player.SendPacket(new PacketPlayerSyncScNotify(stacks));
        if (items.Any(i => GameData.ItemConfigData[i.ItemId].ItemMainType == ItemMainTypeEnum.Virtual))
            await Player.SendPacket(new PacketPlayerSyncScNotify(Player.ToProto()));
        if (Player.MissionManager is { } missions)
            foreach (var item in items)
                await missions.HandleFinishType(MissionFinishTypeEnum.GetItem, item.ToProto());
    }
}
