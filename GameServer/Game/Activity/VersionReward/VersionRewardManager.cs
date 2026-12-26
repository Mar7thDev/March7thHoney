using System.Globalization;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.VersionReward;
using March7thHoney.GameServer.Game.DailyActive;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Item;
using March7thHoney.Kcp;
using March7thHoney.Util;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.VersionReward;

/// <summary>
///     Version reward (client namespace RPG.Client.ActivityVersionReward, commands 10985-11000). A week counts once the
///     player was active on WeekCondition of its days; week N of the term pays reward N, and the weeks after the list
///     pay the repeat reward.
///     <para>
///         What makes a day active is not in the client. A day the player is online is used here: the client asks for
///         the data at every login and at every daily refresh, which is exactly when that count moves.
///     </para>
/// </summary>
public class VersionRewardManager(PlayerInstance player) : BasePlayerComponent(player)
{
    public PlayerVersionRewardData Data { get; } =
        DatabaseHelper.Instance!.GetInstanceOrCreateNew<PlayerVersionRewardData>(player.Uid);

    private static ActivityVersionRewardConfig Config => GameData.ActivityVersionRewardConfig;

    private readonly Lock _gate = new();
    private bool _online;

    private ActivityVersionRewardTerm? CurrentTerm()
    {
        var now = ServerTimeProvider.GetServerUnixSec(Player.Data);
        return Config.Terms.FirstOrDefault(term => term.Id > 0 && GameData.ActivityConfig.ScheduleData.Any(row =>
            row.ActivityId == term.ModuleId && row.BeginTime <= now && now <= row.EndTime));
    }

    private void MarkDirty() => DatabaseHelper.MarkDirty(Player.Uid);

    public ActivityVersionRewardTerm? Refresh()
    {
        lock (_gate) return RefreshCore();
    }

    public void OnLogin()
    {
        lock (_gate)
        {
            _online = RefreshCore() != null;
        }
    }

    // A client that stays connected over reset must see its new active day without reopening the shop.
    public async ValueTask RefreshIfChanged()
    {
        DataScNotify notify;
        lock (_gate)
        {
            var last = (Data.TermId, Data.LastActiveDay);
            var term = RefreshCore();
            if (_online == (term != null) && last == (Data.TermId, Data.LastActiveDay)) return;
            _online = term != null;
            notify = new DataScNotify();
            if (term != null)
            {
                notify.MJBHFCPNLKP = (uint)term.Id;
                notify.KFLMINKOCEB = (uint)Data.WeekActiveDays;
                notify.CEEEPJHENGF = (uint)Data.FinishedWeeks;
                notify.MAJAALIIMFK.AddRange(Data.TakenIndexes.Select(i => (uint)i));
            }
        }
        await Player.SendPacket(BasePacket.Create(CmdIds.DataScNotify, notify));
    }

    private ActivityVersionRewardTerm? RefreshCore()
    {
        var term = CurrentTerm();
        if (term == null || Config.WeekCondition is < 1 or > 7) return null;

        if (Data.TermId != term.Id)
        {
            Data.TermId = term.Id;
            Data.LastActiveDay = 0;
            Data.WeekKey = 0;
            Data.WeekActiveDays = 0;
            Data.FinishedWeeks = 0;
            Data.TakenIndexes = [];
            MarkDirty();
        }

        var today = DailyResetClock.Today(Player.Data);
        if (Data.LastActiveDay >= today) return term;

        var week = GetWeekKey(today);
        if (Data.WeekKey != week)
        {
            Data.WeekKey = week;
            Data.WeekActiveDays = 0;
        }

        Data.LastActiveDay = today;
        Data.WeekActiveDays++;
        if (Data.WeekActiveDays == Config.WeekCondition) Data.FinishedWeeks++;
        MarkDirty();
        return term;
    }

    private static int GetWeekKey(int day)
    {
        var date = DateTime.ParseExact(day.ToString(CultureInfo.InvariantCulture), "yyyyMMdd",
            CultureInfo.InvariantCulture);
        var monday = date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
        return monday.Year * 10000 + monday.Month * 100 + monday.Day;
    }

    /// <summary>
    ///     Claims every reward that is due among the listed weeks (<paramref name="repeat" /> false) or the weeks after
    ///     them (true). Both requests are empty and the client sends them only when something is due.
    /// </summary>
    public async ValueTask<(Retcode, List<JFOAEPIMCCP>)> TakeRewards(bool repeat)
    {
        if (Player.InventoryManager is not { } inventory) return (Retcode.RetFail, []);
        List<ItemData> granted;
        var taken = new List<JFOAEPIMCCP>();
        lock (_gate)
        {
            var term = RefreshCore();
            if (term == null) return (Retcode.RetFail, []);
            var first = repeat ? term.RewardIdList.Count + 1 : 1;
            var last = repeat ? Data.FinishedWeeks : Math.Min(Data.FinishedWeeks, term.RewardIdList.Count);
            var indexes = Enumerable.Range(first, Math.Max(last - first + 1, 0)).Except(Data.TakenIndexes).ToList();
            if (indexes.Count == 0) return (Retcode.RetFail, []);

            // The packet lists weeks separately. The inventory transaction validates and credits their
            // combined stacks, even when two weeks happen to pay the same item.
            foreach (var index in indexes)
            {
                if (!GameData.RewardDataData.TryGetValue(term.GetRewardId(index), out var row))
                    return (Retcode.RetFail, []);
                var items = new ItemList();
                foreach (var (id, count) in row.GetItems())
                    items.ItemList_.Add(new Item { ItemId = (uint)id, Num = (uint)count });
                if (row.Hcoin > 0)
                    items.ItemList_.Add(new Item { ItemId = (uint)VirtualItemEnum.Hcoin, Num = (uint)row.Hcoin });
                taken.Add(new JFOAEPIMCCP { ANOBABPHLLN = (uint)index, ENGHMIAMPLG = items });
            }

            var old = Data.TakenIndexes;
            var rc = inventory.CommitFixedRewards(indexes.Select(term.GetRewardId).ToArray(), Data,
                () => Data.TakenIndexes = [.. old, .. indexes], () => Data.TakenIndexes = old, out granted,
                deferredGiftId: 300061);
            if (rc != Retcode.RetSucc) return (rc, []);
        }

        await inventory.NotifyFixedRewards(granted);
        return (Retcode.RetSucc, taken);
    }
}
