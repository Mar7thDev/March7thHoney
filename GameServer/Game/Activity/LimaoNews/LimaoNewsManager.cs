using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.LimaoNews;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.LimaoNews;

/// <summary>
///     The office, survey board and newspaper publish against the same set of completed conditions.
///     The client computes the display state from those ids, including the conditions that end a reply.
/// </summary>
public sealed partial class LimaoNewsManager(PlayerInstance player) : BasePlayerComponent(player)
{
    private const int FirstEntrySub = 105400017;
    private const int FirstEntryMain = 1054000;
    private const int OfferingId = 13;
    private const int OfferingItem = 267001;

    private static LimaoNewsConfig Config => GameData.LimaoNewsConfig;
    public PlayerLimaoNewsData Data { get; } =
        DatabaseHelper.Instance!.GetInstanceOrCreateNew<PlayerLimaoNewsData>(player.Uid);

    private void MarkDirty() => DatabaseHelper.MarkDirty(Player.Uid);

    private bool CanEnter => Player.MissionManager is { } missions &&
        (missions.GetSubMissionStatus(FirstEntrySub) is MissionPhaseEnum.Accept or MissionPhaseEnum.Finish ||
         missions.GetMainMissionStatus(FirstEntryMain) == MissionPhaseEnum.Finish);

    public bool EventFinished(int id) => id > 0 && Data.CompletedEvents.ContainsKey((uint)id);

    private bool ConditionMet(LimaoNewsCondition rule)
    {
        var missions = Player.MissionManager;
        if (missions == null || rule.Progress <= 0) return false;

        bool MainDone(int id) => missions.GetMainMissionStatus(id) == MissionPhaseEnum.Finish;
        bool SubDone(int id) => missions.GetSubMissionStatus(id) == MissionPhaseEnum.Finish;
        bool HasValue() => missions.GetMainMissionCustomValues(rule.Value)
            .Any(row => row.Key == rule.Key && row.CustomValue == rule.Param);
        bool Interacted(int id) => Config.EntityMissions.TryGetValue(id, out var subs) && subs.Any(SubDone);

        // The RealFinish gates check the save even on a server that reports missions as finished by default.
        return rule.Type switch
        {
            "FinishMission" => rule.Targets.Count(MainDone) >= rule.Progress,
            "SubMissionFinishCnt" => rule.Targets.Count(SubDone) >= rule.Progress,
            "RealFinishMainMission" => missions.Data.GetMainMissionStatus(rule.Param) == MissionPhaseEnum.Finish,
            "RealFinishSubMission" => missions.Data.GetSubMissionStatus(rule.Param) == MissionPhaseEnum.Finish,
            "MainMissionHasCustomValue" => HasValue(),
            "MainMissionHasCustomValueOnFinish" => MainDone(rule.Value) && HasValue(),
            "OfferingLevel" => Player.OfferingManager?.Data.Offerings.GetValueOrDefault(rule.Param)?.Level >= rule.Value,
            "LimaoNewsFinishInteractEntity" => rule.Targets.Count(Interacted) >= rule.Progress,
            "LimaoNewsFinishOfficeEvent" => EventFinished(rule.Param),
            "LimaoNewsSubmitIssue" => Data.PublishedIssues.Contains((uint)rule.Param),
            "LimaoNewsFinishClientReply" => Data.RepliedPosts.Contains((uint)rule.Param),
            "LimaoNewsFinishClientMessage" => Data.FinishedMessages.ContainsKey((uint)rule.Param),
            _ => false
        };
    }

    private HashSet<uint> Conditions() => CanEnter
        ? Config.Conditions.Where(pair => ConditionMet(pair.Value)).Select(pair => pair.Key).ToHashSet()
        : [];

    private static HashSet<uint> AvailableStaff(HashSet<uint> conditions) =>
        Config.Staff.Where(pair => pair.Value.Count == 0 || pair.Value.Any(conditions.Contains))
            .Select(pair => pair.Key).ToHashSet();

    private HashSet<int> RunningOfficeEvents() => Player.MissionManager?.GetRunningSubMissionList()
        .Where(sub => sub.FinishType is MissionFinishTypeEnum.LimaoNewsFinishOfficeEvent or
            MissionFinishTypeEnum.LegacyLimaoNewsFinishOfficeEvent)
        .Select(sub => sub.ParamInt1).ToHashSet() ?? [];

    private bool EventAvailable(uint id, LimaoNewsEvent row, HashSet<uint> conditions, HashSet<int> targets)
    {
        if (!CanEnter || !Data.EnteredMainPage) return false;
        if (id == 10100 || targets.Contains((int)id)) return true;

        // 2400004 is the 1054007 chapter gate that starts both office-event missions.
        if (!conditions.Contains(2400004)) return false;
        if (id == 10101) return true;
        if (!Data.CompletedEvents.ContainsKey(10101)) return false;
        if (row.Level > 0 &&
            (Player.OfferingManager?.Data.Offerings.GetValueOrDefault(OfferingId)?.Level ?? 0) < row.Level)
            return false;
        return Config.Staff.TryGetValue(row.Staff, out var staffGates) &&
               (staffGates.Count == 0 || staffGates.Any(conditions.Contains));
    }

    private static LimaoNewsOfficeSurveyState SurveyState(LimaoNewsSurvey row, HashSet<uint> conditions)
    {
        if (!conditions.Contains(row.Show)) return LimaoNewsOfficeSurveyState.Unvisible;
        if (conditions.Contains(row.Finish)) return LimaoNewsOfficeSurveyState.Finished;
        return conditions.Contains(row.Start) ? LimaoNewsOfficeSurveyState.Started : LimaoNewsOfficeSurveyState.Pending;
    }

    private void PublishAutomaticPosts(HashSet<uint> conditions)
    {
        var published = Data.PublishedPosts.ToHashSet();
        var pending = Config.Posts.Where(pair => pair.Value.Automatic && conditions.Contains(pair.Value.Submit) &&
                !published.Contains(pair.Key)).Select(pair => pair.Key).Order().ToList();
        if (pending.Count == 0) return;
        Data.PublishedPosts = [.. Data.PublishedPosts, .. pending];
        MarkDirty();
    }

    // Mission completion can be nested inside an office event. The outer action emits its resulting
    // changes after applying all effects, without trying to enter the same semaphore from a mission hook.
    private readonly SemaphoreSlim _actions = new(1, 1);
    private int _pendingRefresh;

    private async ValueTask<T> Serialized<T>(Func<ValueTask<T>> action)
    {
        await _actions.WaitAsync();
        try
        {
            return await action();
        }
        finally
        {
            _actions.Release();
            await FlushMissionChanges();
        }
    }

    public ValueTask RefreshAfterMission()
    {
        if (_lastView == null) return ValueTask.CompletedTask;
        Interlocked.Exchange(ref _pendingRefresh, 1);
        return FlushMissionChanges();
    }

    // The flag is tested again after releasing the gate. A mission that arrived during an awaited
    // send will either take the gate itself or leave its update for the current owner to publish.
    private async ValueTask FlushMissionChanges()
    {
        while (Volatile.Read(ref _pendingRefresh) != 0 && await _actions.WaitAsync(0))
        {
            try
            {
                if (Interlocked.Exchange(ref _pendingRefresh, 0) != 0) await PublishChanges();
            }
            finally
            {
                _actions.Release();
            }
        }
    }
}
