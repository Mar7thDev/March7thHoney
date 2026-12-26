using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Activity;
using March7thHoney.GameServer.Game.Activity.PlayerReturn;
using March7thHoney.GameServer.Game.Inventory;
using March7thHoney.Kcp;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Activity;

public partial class ActivityManager
{
    // ActivityFarmMultipleDrop 30003 covers ROGUE only, distinct from cavern row 30001.
    private static readonly Bonus PlanarEvent = new(30003, 1002601, 12, null);

    internal bool HasPlanarCapacity(PlanarStage stage, int runs)
    {
        if (Player.InventoryManager is not { } bag || runs < 1) return false;
        var window = Window(PlanarEvent);
        var remaining = window == null ? 0 : PlanarEvent.Count - Used(PlanarEvent, window);
        if (remaining < runs)
            remaining += Player.GetComponentOrDefault<PlayerReturnManager>()?.PlanarAllowance()?.Remaining ?? 0;
        var needed = ((long)runs + Math.Min(runs, remaining)) * stage.Level.Rarities.Length *
                     ConfigManager.Config.ServerOption.ValidFarmingDropRate();
        return needed > 0 && needed <= GameConstants.INVENTORY_MAX_RELIC - bag.Data.RelicItems.Count;
    }

    internal async ValueTask<(Retcode Result, PlanarPayout? Payout)> SettlePlanar(
        PlanarStage stage, int runs, bool instant)
    {
        if (Player.InventoryManager is not { } inventory) return (Retcode.RetFail, null);
        var returning = Player.GetComponentOrDefault<PlayerReturnManager>();
        PlanarPayout? payout;
        int versionCount, personalCount;
        await _dropGate.WaitAsync();
        try
        {
            var window = Window(PlanarEvent);
            var previous = window == null ? PlanarEvent.Count : Used(PlanarEvent, window);
            versionCount = Math.Min(runs, PlanarEvent.Count - previous);
            var allowance = runs > versionCount ? returning?.PlanarAllowance() : null;
            personalCount = Math.Min(runs - versionCount, allowance?.Remaining ?? 0);
            var oldPersonal = allowance?.Window.RelicUsed ?? 0;
            var counts = Data.MultipleDropCounts ??= new();
            var prior = counts.GetValueOrDefault(PlanarEvent.Row);
            void Consume()
            {
                if (versionCount > 0 && window != null)
                    counts[PlanarEvent.Row] = new MultipleDropCount { Start = window.BeginTime, Used = previous + versionCount };
                if (allowance is { } active) active.Window.RelicUsed = oldPersonal + personalCount;
            }
            void Undo()
            {
                if (prior == null) counts.TryRemove(PlanarEvent.Row, out _);
                else counts[PlanarEvent.Row] = prior;
                if (allowance is { } active) active.Window.RelicUsed = oldPersonal;
            }
            List<BaseDatabaseDataHelper> owners = [Data];
            if (allowance is { } reward) owners.Add(reward.Data);
            var result = inventory.CommitPlanar(stage, runs, versionCount + personalCount, instant,
                Consume, Undo, [.. owners]);
            if (result.Payout == null) return result;
            payout = result.Payout;
        }
        finally { _dropGate.Release(); }

        await inventory.NotifyPlanar(payout, runs);
        if (personalCount > 0 && returning != null) await returning.NotifyDrops();
        if (versionCount > 0)
        {
            var update = new MultipleDropInfoScNotify();
            update.MOPAGKNEMOD.Add(GetMultipleDrops().Where(row => row.Id == PlanarEvent.Row));
            await Player.SendPacket(BasePacket.Create(CmdIds.MultipleDropInfoScNotify, update));
        }
        return (Retcode.RetSucc, payout);
    }
}
