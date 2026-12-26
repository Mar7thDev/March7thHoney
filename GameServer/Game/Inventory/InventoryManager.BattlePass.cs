using March7thHoney.Data;
using March7thHoney.Database;
using March7thHoney.Database.BattlePass;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Item;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.PlayerReturn;
using March7thHoney.GameServer.Server.Packet.Send.PlayerSync;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Inventory;

public partial class InventoryManager
{
    private readonly object _fixedRewardGate = new();

    internal Retcode CommitPassRewards(List<int> rewards, BattlePassData pass, Action claim, Action undo,
        out List<ItemData> items) => CommitFixedRewards(rewards, pass, claim, undo, out items);

    /// <summary>
    ///     Commits stackable rewards and their owning account row in the same database transaction. The caller
    ///     validates eligibility and holds its claim lock. Different activities share a single inventory gate
    ///     so simultaneous plans cannot overwrite each other's balance or item changes.
    /// </summary>
    internal Retcode CommitFixedRewards(IReadOnlyList<int> rewards, BaseDatabaseDataHelper receipt,
        Action claim, Action undo, out List<ItemData> items, int deferredGiftId = 0)
    {
        lock (_fixedRewardGate)
        {
            var result = CommitFixedRewardsCore(rewards, receipt, claim, undo, out var planned, deferredGiftId);
            items = result == Retcode.RetSucc ? planned : [];
            return result;
        }
    }

    private Retcode CommitFixedRewardsCore(IReadOnlyList<int> rewards, BaseDatabaseDataHelper receipt,
        Action claim, Action undo, out List<ItemData> items, int deferredGiftId)
    {
        items = [];
        if (rewards.Count == 0 || receipt.Uid != Player.Uid) return Retcode.RetFail;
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
            var key = (VirtualItemEnum)id is VirtualItemEnum.RogueRewardKey or VirtualItemEnum.RogueSuperRewardKey;
            if (config.ItemMainType == ItemMainTypeEnum.Virtual && !key)
            {
                if ((VirtualItemEnum)id is not (VirtualItemEnum.Hcoin or VirtualItemEnum.Scoin or VirtualItemEnum.Mcoin) ||
                    amount + GetRemovableCount(id) > int.MaxValue) return Retcode.RetFail;
            }
            else
            {
                // Unlocks, rolls and auto-use effects cannot be represented as a simple stack credit.
                if (!key && config.ItemMainType != ItemMainTypeEnum.Material &&
                    !(config.ItemMainType == ItemMainTypeEnum.Usable &&
                      config.ItemSubType is ItemSubTypeEnum.Gift or ItemSubTypeEnum.ForceOpitonalGift or ItemSubTypeEnum.Food))
                    return Retcode.RetFail;
                // A version term can grant a sealed gift before its random loot pool is available.
                // Keep this opt-in separate from Battle Pass and other fixed reward paths.
                if (GameData.ItemUseDataData.GetValueOrDefault(id)?.IsAutoUse == true &&
                    !(id == deferredGiftId && config.ItemSubType == ItemSubTypeEnum.Gift &&
                      config.UseMethod == ItemUseMethodEnum.RandomRewardGift)) return Retcode.RetFail;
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
            }, receipt, Data, player);
        }
        catch (Exception error)
        {
            new Logger("Inventory").Error($"Unable to commit fixed rewards for UID {Player.Uid}", error);
            return Retcode.RetSystemBusy;
        }
        return Retcode.RetSucc;
    }

    internal ValueTask NotifyPassRewards(List<ItemData> items) => NotifyFixedRewards(items);

    internal async ValueTask NotifyFixedRewards(List<ItemData> items, bool countReturnJade = true)
    {
        if (countReturnJade && Player.GetComponentOrDefault<PlayerReturnManager>() is { } returning)
            foreach (var jade in items.Where(item => item.ItemId == (int)VirtualItemEnum.Hcoin))
                await returning.RecordJade(jade.Count);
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
