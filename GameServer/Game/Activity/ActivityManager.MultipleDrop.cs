using March7thHoney.Data;
using March7thHoney.Data.Excel;
using March7thHoney.Database;
using March7thHoney.Database.Activity;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Item;
using March7thHoney.GameServer.Game.Activity.PlayerReturn;
using March7thHoney.Kcp;
using March7thHoney.Proto;
using March7thHoney.Util;
using Schedule = March7thHoney.Data.Custom.ActivityScheduleData;

namespace March7thHoney.GameServer.Game.Activity;

public partial class ActivityManager
{
    // 4.8.51 ActivityFarmMultipleDrop: version-limited rows, not the daily return-player pools.
    private sealed record Bonus(int Row, int Module, int Count, CocoonTypeEnum? Type);
    private static readonly Bonus[] Bonuses =
    [
        new(10001, 1010801, 84, CocoonTypeEnum.TYPE_NORMAL),
        new(30001, 1002101, 21, CocoonTypeEnum.TYPE_RELIC)
    ];

    private readonly SemaphoreSlim _dropGate = new(1, 1);
    private Schedule? Window(Bonus bonus)
    {
        var now = ServerTimeProvider.GetServerUnixSec(Player.Data);
        return GameData.ActivityConfig.ScheduleData.FirstOrDefault(s =>
            s.ActivityId == bonus.Module && s.BeginTime <= now && now <= s.EndTime);
    }

    private int Used(Bonus bonus, Schedule window) =>
        Data.MultipleDropCounts?.GetValueOrDefault(bonus.Row) is { } record && record.Start == window.BeginTime
            ? Math.Clamp(record.Used, 0, bonus.Count) : 0;

    public IEnumerable<NGLOBFBCGBB> GetMultipleDrops()
    {
        foreach (var bonus in Bonuses.Append(PlanarEvent))
            if (Window(bonus) is { } window)
                yield return new NGLOBFBCGBB
                {
                    Id = (uint)bonus.Row, CLLFACKFNBO = (uint)(bonus.Count - Used(bonus, window))
                };
    }

    // The client interprets CLLFACKFNBO as remaining attempts. It reads the multiplier from the
    // row itself. A normal reward and an independently rolled bonus appear in separate item lists.
    public async ValueTask<List<ItemData>> GrantCocoonBonus(CocoonConfigExcel config, int paidRuns)
    {
        List<ItemData> drops = [];
        var bonus = Bonuses.FirstOrDefault(b => b.Type == config.CocoonType);
        if (bonus == null || paidRuns <= 0 || config.StaminaCost <= 0 || Player.InventoryManager is not { } inventory ||
            !GameData.MappingInfoData.ContainsKey(config.MappingInfoID * 10 + config.WorldLevel)) return drops;

        await _dropGate.WaitAsync();
        try
        {
            var window = Window(bonus);
            var prior = window == null ? bonus.Count : Used(bonus, window);
            var used = prior;
            var returning = Player.GetComponentOrDefault<PlayerReturnManager>();
            var returnUsed = false;
            using var hold = DatabaseHelper.HoldFlush(Player.Uid);
            for (var i = 0; i < paidRuns; i++)
            {
                // The version event takes priority. A sweep can exhaust it part-way through.
                var ordinary = window != null && used < bonus.Count;
                var returnDrop = ordinary ? null : returning?.PrepareDrop(config.CocoonType);
                if (!ordinary && returnDrop == null) break;
                // A full relic inventory or a missing drop pool must not use up the bonus.
                if (config.CocoonType == CocoonTypeEnum.TYPE_RELIC &&
                    inventory.Data.RelicItems.Count >= GameConstants.INVENTORY_MAX_RELIC) break;
                var extra = await inventory.HandleMappingInfo(config.MappingInfoID, config.WorldLevel, true);
                if (extra.Count == 0) break;
                drops.AddRange(extra);
                if (returnDrop != null)
                {
                    returnDrop();
                    returnUsed = true;
                }
                else if (window != null)
                {
                    Data.MultipleDropCounts ??= new();
                    Data.MultipleDropCounts[bonus.Row] = new MultipleDropCount { Start = window.BeginTime, Used = ++used };
                }
                DatabaseHelper.MarkDirty(Player.Uid);
            }
            if (returnUsed && returning != null) await returning.NotifyDrops();
            if (used > prior)
            {
                var notify = new MultipleDropInfoScNotify();
                notify.MOPAGKNEMOD.Add(new NGLOBFBCGBB { Id = (uint)bonus.Row, CLLFACKFNBO = (uint)(bonus.Count - used) });
                await Player.SendPacket(BasePacket.Create(CmdIds.MultipleDropInfoScNotify, notify));
            }
            return drops;
        }
        finally
        {
            _dropGate.Release();
        }
    }
}
