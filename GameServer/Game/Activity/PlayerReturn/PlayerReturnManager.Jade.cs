using March7thHoney.Database;
using March7thHoney.Database.Inventory;
using March7thHoney.Kcp;
using March7thHoney.Proto;
using static March7thHoney.GameServer.Game.Activity.PlayerReturn.PlayerReturnRules;

namespace March7thHoney.GameServer.Game.Activity.PlayerReturn;

public sealed partial class PlayerReturnManager
{
    // Count confirmed positive grants, never a balance delta. An import, a refund or a login
    // restoring the same balance must not count again. Return rewards bypass this hook.
    internal async ValueTask RecordJade(int amount)
    {
        if (amount <= 0) return;
        int earned;
        lock (Data)
        {
            if (Refresh() is not { ExtraJadeEligible: true } window ||
                window.EarnedJade >= ExtraJade[^1].Threshold) return;
            earned = (int)Math.Min(ExtraJade[^1].Threshold, window.EarnedJade + (long)amount);
            window.EarnedJade = earned;
            DatabaseHelper.MarkDirty(Player.Uid);
        }
        await Player.SendPacket(BasePacket.Create(CmdIds.PlayerReturnExtraHcoinProgressScNotify,
            new PlayerReturnExtraHcoinProgressScNotify { HBPKGODMJNK = (uint)earned }));
    }

    public async ValueTask<(Retcode Code, uint Taken, List<ItemData> Items)> ClaimExtraJade()
    {
        if (Player.InventoryManager is not { } inventory) return (Retcode.RetFail, 0, []);
        List<ItemData> items;
        int taken;
        lock (Data)
        {
            if (Refresh() is not { } window) return (Retcode.RetPlayerReturnNotOpen, 0, []);
            if (!window.ExtraJadeEligible) return (Retcode.RetPlayerReturnConditionInvalid, 0, []);
            var previous = window.JadeClaims;
            if (previous < 0 || previous >= ExtraJade.Length)
                return (Retcode.RetPlayerReturnRewardTaken, 0, []);
            var due = ExtraJade.Skip(previous).TakeWhile(entry => window.EarnedJade >= entry.Threshold).ToArray();
            if (due.Length == 0) return (Retcode.RetPlayerReturnConditionInvalid, 0, []);
            taken = previous + due.Length;
            var result = inventory.CommitReturnRewards(due.Where(entry => entry.Reward != 0)
                .Select(entry => entry.Reward).ToList(), 0, due.Sum(entry => entry.Jade), Data,
                () => window.JadeClaims = taken, () => window.JadeClaims = previous, out items);
            if (result != Retcode.RetSucc) return (result, 0, []);
        }
        await inventory.NotifyReturnRewards(items);
        return (Retcode.RetSucc, (uint)taken, items);
    }
}
