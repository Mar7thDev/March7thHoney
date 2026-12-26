using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.StarRoads;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

/// <summary>
///     The panel uses normal player quests. Recompute their absolute totals when a new quest is accepted
///     or the player logs in, so a refresh cannot award a second occurrence of an old action.
/// </summary>
public abstract class MissionHandlerStarRoadsProgress : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.GetComponentOrDefault<StarRoadsManager>() is not { } roads ||
            player.MissionManager is not { } missions || info.Progress <= 0) return;
        var current = roads.ObjectiveProgress(info.FinishType, info.ParamInt1, info.ParamIntList, info.Progress);
        if (current >= info.Progress) await missions.FinishSubMission(info.ID);
        else if (current > missions.GetMissionProgress(info.ID)) await missions.SetMissionProgress(info.ID, current);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (player.GetComponentOrDefault<StarRoadsManager>() is not { } roads ||
            player.QuestManager is not { } quests || excel.Progress <= 0) return;
        var current = roads.ObjectiveProgress(excel.FinishType, excel.ParamInt1, excel.ParamIntList, excel.Progress);
        if (current > 0) await quests.UpdateQuestProgress(quest.QuestID, current);
    }
}

[MissionFinishType(MissionFinishTypeEnum.StarRoadFinishGalaxyNumsInList)]
public sealed class MissionHandlerStarRoadFinishGalaxyNumsInList : MissionHandlerStarRoadsProgress;

[MissionFinishType(MissionFinishTypeEnum.StarRoadOuterBuildSatelliteTypeNumsInList)]
public sealed class MissionHandlerStarRoadOuterBuildSatelliteTypeNumsInList : MissionHandlerStarRoadsProgress;

[MissionFinishType(MissionFinishTypeEnum.StarRoadOuterBuildFacilityTypeNumsInList)]
public sealed class MissionHandlerStarRoadOuterBuildFacilityTypeNumsInList : MissionHandlerStarRoadsProgress;

[MissionFinishType(MissionFinishTypeEnum.StarRoadOuterResearchSkillNumsInGalaxyList)]
public sealed class MissionHandlerStarRoadOuterResearchSkillNumsInGalaxyList : MissionHandlerStarRoadsProgress;

[MissionFinishType(MissionFinishTypeEnum.StarRoadOuterFinishFictionStoryNums)]
public sealed class MissionHandlerStarRoadOuterFinishFictionStoryNums : MissionHandlerStarRoadsProgress;

[MissionFinishType(MissionFinishTypeEnum.StarRoadOuterAcquireMoneyInGalaxyList)]
public sealed class MissionHandlerStarRoadOuterAcquireMoneyInGalaxyList : MissionHandlerStarRoadsProgress;

[MissionFinishType(MissionFinishTypeEnum.StarRoadOuterMaxRoundIncomeInGalaxyList)]
public sealed class MissionHandlerStarRoadOuterMaxRoundIncomeInGalaxyList : MissionHandlerStarRoadsProgress;

[MissionFinishType(MissionFinishTypeEnum.StarRoadOuterStarReachBaseLevelNumsInGalaxyList)]
public sealed class MissionHandlerStarRoadOuterStarReachBaseLevelNumsInGalaxyList : MissionHandlerStarRoadsProgress;
