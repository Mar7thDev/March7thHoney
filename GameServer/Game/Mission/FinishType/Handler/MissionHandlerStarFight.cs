using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.StarFight;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.StarFightStageFinishWithWave)]
public sealed class MissionHandlerStarFightWave : MissionFinishTypeHandler
{
    private static bool Matches(object? arg, int eventId, int turns, int waves) =>
        arg is StarFightStageSettled result && result.EventId == eventId && turns > 0 && waves > 0 &&
        result.Turns <= turns && result.Waves >= waves;

    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.MissionManager is { } missions && Matches(arg, info.ParamInt1, info.ParamInt2, info.ParamInt3))
            await missions.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (player.QuestManager is { } quests && Matches(arg, excel.ParamInt1, excel.ParamInt2, excel.ParamInt3))
            await quests.UpdateQuestProgress(quest.QuestID, 1);
    }
}

[MissionFinishType(MissionFinishTypeEnum.StarFightStageFinish)]
public sealed class MissionHandlerStarFightStage : MissionFinishTypeHandler
{
    // The version task lists its own group IDs. Counting finished groups keeps the two seasons isolated
    // and makes repeated completions of the same level idempotent.
    private static int Completed(PlayerInstance player, int difficulty, IReadOnlyList<int>? groups, object? arg)
    {
        if (groups == null || arg is not StarFightStageSettled result || difficulty <= 0 || result.Difficulty < difficulty ||
            !groups.Contains(result.GroupId)) return 0;
        var records = player.GetComponent<StarFightManager>().Data.Groups;
        return groups.Distinct().Count(id => records.GetValueOrDefault(id)?.MaxPassDifficulty >= difficulty);
    }

    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.MissionManager is { } missions &&
            Completed(player, info.ParamInt1, info.ParamIntList, arg) >= Math.Max(1, info.Progress))
            await missions.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        var count = Completed(player, excel.ParamInt1, excel.ParamIntList, arg);
        if (count > 0 && player.QuestManager is { } quests) await quests.UpdateQuestProgress(quest.QuestID, count);
    }
}
