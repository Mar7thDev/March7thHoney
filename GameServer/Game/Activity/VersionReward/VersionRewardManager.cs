using System.Globalization;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.VersionReward;
using March7thHoney.GameServer.Game.DailyActive;
using March7thHoney.GameServer.Game.Mission;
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

    /// <summary>The running term; null tells the client that there is none.</summary>
    public static ActivityVersionRewardTerm? CurrentTerm =>
        Config.Terms.FirstOrDefault(x => MissionManager.IsActivityModuleScheduled(x.ModuleId));

    private void MarkDirty() => DatabaseHelper.MarkDirty(Player.Uid);

    /// <summary>Counts today for the running term and returns that term.</summary>
    public ActivityVersionRewardTerm? Refresh()
    {
        var term = CurrentTerm;
        if (term == null) return null;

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
        if (Data.LastActiveDay == today) return term;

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
        var term = Refresh();
        if (term == null) return (Retcode.RetFail, []);

        var first = repeat ? term.RewardIdList.Count + 1 : 1;
        var last = repeat ? Data.FinishedWeeks : Math.Min(Data.FinishedWeeks, term.RewardIdList.Count);
        var indexes = Enumerable.Range(first, Math.Max(last - first + 1, 0)).Except(Data.TakenIndexes).ToList();
        if (indexes.Count == 0) return (Retcode.RetFail, []);

        Data.TakenIndexes.AddRange(indexes);
        MarkDirty();

        var taken = new List<JFOAEPIMCCP>();
        foreach (var index in indexes)
        {
            var items = new ItemList();
            items.ItemList_.AddRange(
                (await Player.InventoryManager!.HandleReward(term.GetRewardId(index))).Select(x => x.ToProto()));
            taken.Add(new JFOAEPIMCCP { ANOBABPHLLN = (uint)index, ENGHMIAMPLG = items });
        }

        return (Retcode.RetSucc, taken);
    }
}
