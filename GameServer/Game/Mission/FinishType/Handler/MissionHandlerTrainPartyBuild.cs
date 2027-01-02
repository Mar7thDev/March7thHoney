using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

// A step can only be built once, an area can only reach 100% once, and a placed prop stays visible until
// moved, so these handlers check current build state instead of the triggering event's payload.

/// <summary>ParamInt1 is the build step.</summary>
[MissionFinishType(MissionFinishTypeEnum.TrainPartyBuildStepFinish)]
public class MissionHandlerTrainPartyBuildStepFinish : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.TrainPartyManager?.IsStepFinished(info.ParamInt1) == true)
            await player.MissionManager!.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        // No 4.8 quest uses TrainParty finish types.
        await ValueTask.CompletedTask;
    }
}

/// <summary>ParamInt1 is the area whose steps must all be built.</summary>
[MissionFinishType(MissionFinishTypeEnum.TrainPartyBuildAreaFinish)]
public class MissionHandlerTrainPartyBuildAreaFinish : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.TrainPartyManager?.IsAreaFinished(info.ParamInt1) == true)
            await player.MissionManager!.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        // No 4.8 quest uses TrainParty finish types.
        await ValueTask.CompletedTask;
    }
}

/// <summary>ParamInt1 is the furniture that must stand in one of the areas' slots.</summary>
[MissionFinishType(MissionFinishTypeEnum.TrainPartyPlaceDynamicProp)]
public class MissionHandlerTrainPartyPlaceDynamicProp : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.TrainPartyManager?.IsPropPlaced(info.ParamInt1) == true)
            await player.MissionManager!.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        // No 4.8 quest uses TrainParty finish types.
        await ValueTask.CompletedTask;
    }
}
