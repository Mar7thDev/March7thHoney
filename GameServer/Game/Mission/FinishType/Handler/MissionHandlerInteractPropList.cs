using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Scene.Entity;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

/// <summary>
///     Counts interactions with the listed props of group ParamInt1 on the step's floor. The event carries the prop
///     whose state the interaction changed. Only steps that list props are handled; the form of the event
///     missions names no props and stays unimplemented.
/// </summary>
[MissionFinishType(MissionFinishTypeEnum.InteractPropList)]
public class MissionHandlerInteractPropList : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (info.ParamIntList is not { Count: > 0 }) return;
        if (arg is EntityProp prop && player.Data.FloorId == info.LevelFloorID && prop.GroupId == info.ParamInt1 &&
            info.ParamIntList.Contains(prop.PropInfo.ID))
            await player.MissionManager!.AddMissionProgress(info.ID, 1);

        if (player.MissionManager!.GetMissionProgress(info.ID) >= info.Progress)
            await player.MissionManager!.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        // No quest uses this type.
        await ValueTask.CompletedTask;
    }
}
