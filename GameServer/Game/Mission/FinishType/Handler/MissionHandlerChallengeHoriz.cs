using March7thHoney.Data;
using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.ChallengeHoriz;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

internal static class ChallengeHorizProgress
{
    public static int Stars(PlayerInstance player, object? arg, bool backtrack) =>
        arg is ChallengeHorizStarsSettled result
            ? result.RegularStars
            : backtrack ? player.GetComponentOrDefault<ChallengeHorizManager>()?.BestRegularStars ?? 0 : 0;

    public static bool HasPureFictionClear(PlayerInstance player, int floor) =>
        floor > 0 && player.ChallengeManager?.ChallengeData.History.Keys.Any(id =>
            GameData.ChallengeConfigData.TryGetValue(id, out var challenge) &&
            challenge.IsStory() && challenge.Floor == floor) == true;
}

/// <summary>Regular stars in the current season. The pass and Arbitration rows both allow backtracking.</summary>
[MissionFinishType(MissionFinishTypeEnum.HorizCurrentGroupStarCnt)]
public sealed class MissionHandlerHorizCurrentGroupStarCnt : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (info.ParamInt2 > 0 && ChallengeHorizProgress.Stars(player, arg, false) >= info.ParamInt2 &&
            player.MissionManager is { } missions)
            await missions.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (excel.ParamInt2 > 0 && ChallengeHorizProgress.Stars(player, arg, excel.IsBackTrack) >= excel.ParamInt2 &&
            player.QuestManager is { } quests)
            await quests.UpdateQuestProgress(quest.QuestID, 1);
    }
}

/// <summary>Quest 3000142 accepts either the configured Pure Fiction floor or the Journey star threshold.</summary>
[MissionFinishType(MissionFinishTypeEnum.StorySuccCntOrHorizGoldStarCnt)]
public sealed class MissionHandlerStorySuccCntOrHorizGoldStarCnt : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.MissionManager is { } missions &&
            (info.ParamInt2 > 0 && ChallengeHorizProgress.Stars(player, arg, false) >= info.ParamInt2 ||
             ChallengeHorizProgress.HasPureFictionClear(player, info.ParamInt1)))
            await missions.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (player.QuestManager is { } quests &&
            (excel.ParamInt2 > 0 && ChallengeHorizProgress.Stars(player, arg, excel.IsBackTrack) >= excel.ParamInt2 ||
             excel.IsBackTrack && ChallengeHorizProgress.HasPureFictionClear(player, excel.ParamInt1)))
            await quests.UpdateQuestProgress(quest.QuestID, 1);
    }
}
