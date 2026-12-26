using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.LeaveFloor)]
public class MissionHandlerLeaveFloor : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        // A login or a condition sweep can observe a different destination without ever leaving
        // the requested map. A nested teleport can also replace the destination during the callbacks.
        if (arg is not SceneDeparture change || !change.Objectives.Contains(info.ID) ||
            player.Data.PlaneId != change.DestinationPlane || player.Data.FloorId != change.DestinationFloor ||
            player.MissionManager is not { } missions) return;
        await missions.FinishSubMission(info.ID);
    }

    public override ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg) => ValueTask.CompletedTask;
}

[MissionFinishType(MissionFinishTypeEnum.LeavePlane)]
public sealed class MissionHandlerLeavePlane : MissionHandlerLeaveFloor;
