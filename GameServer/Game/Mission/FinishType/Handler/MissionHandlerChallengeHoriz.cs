using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.ChallengeHoriz;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

// Our Wondrous Journey (我见奇旅) quests, raised by ChallengeHorizManager when a run is settled. ParamInt2 is the number of
// regular stars in the season: quest 2000501 reads "#2 stars in Our Wondrous Journey" and quest 2200510 "9 stars".

/// <summary>ParamInt2 or more regular stars in the running season. ParamInt1 is 1 in every row.</summary>
[MissionFinishType(MissionFinishTypeEnum.HorizCurrentGroupStarCnt)]
public class MissionHandlerHorizCurrentGroupStarCnt : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (arg is ChallengeHorizStarsSettled e && e.RegularStars >= info.ParamInt2)
            await player.MissionManager!.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (arg is ChallengeHorizStarsSettled e && e.RegularStars >= excel.ParamInt2)
            await player.QuestManager!.AddQuestProgress(quest.QuestID, 1);
    }
}

/// <summary>
///     Quest 3000142: clear Pure Fiction stage 2 or earn 2 stars here. Only the second half is raised; Pure Fiction does
///     not report to this type.
/// </summary>
[MissionFinishType(MissionFinishTypeEnum.StorySuccCntOrHorizGoldStarCnt)]
public class MissionHandlerStorySuccCntOrHorizGoldStarCnt : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (arg is ChallengeHorizStarsSettled e && e.RegularStars >= info.ParamInt2)
            await player.MissionManager!.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (arg is ChallengeHorizStarsSettled e && e.RegularStars >= excel.ParamInt2)
            await player.QuestManager!.AddQuestProgress(quest.QuestID, 1);
    }
}
