using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

/// <summary>
///     The Astral Express is parked at the star map destination ParamInt1 (a floor id). Compares the state instead of
///     the jump: the client offers no jump to the floor the Express is already at, so a sub accepted there would
///     otherwise never finish.
/// </summary>
[MissionFinishType(MissionFinishTypeEnum.StarRoadJump)]
public class MissionHandlerStarRoadJump : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        // The client's star map reads the destination from ParamInt1 and falls back to the first ParamIntList entry.
        var target = info.ParamInt1 != 0 ? info.ParamInt1 : info.ParamIntList?.FirstOrDefault() ?? 0;
        if (target != 0 && player.SceneData?.TrainWorldFloorId == target)
            await player.MissionManager!.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        // this type wont be used in quest
        await ValueTask.CompletedTask;
    }
}
