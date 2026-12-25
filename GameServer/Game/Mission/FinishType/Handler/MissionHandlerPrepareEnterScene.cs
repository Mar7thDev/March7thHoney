using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

/// <summary>
///     The player is about to enter floor ParamInt1. Raised with the entrance before the scene is built, so the scene
///     snapshot already carries the next sub-mission; without an entrance the floor the player stands on counts, for
///     a sub accepted there. The client never evaluates this type: landing from the Express is a plain EnterSceneCsReq.
/// </summary>
[MissionFinishType(MissionFinishTypeEnum.PrepareEnterScene)]
public class MissionHandlerPrepareEnterScene : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        var floorId = arg is MapEntranceExcel entrance ? entrance.FloorID : player.Data.FloorId;
        if (floorId == info.ParamInt1) await player.MissionManager!.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        // this type wont be used in quest
        await ValueTask.CompletedTask;
    }
}
