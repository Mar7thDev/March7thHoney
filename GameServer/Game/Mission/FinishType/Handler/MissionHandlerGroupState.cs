using March7thHoney.Data;
using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.GroupState)]
public sealed class MissionHandlerGroupState : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.SceneInstance is not { } scene || player.MissionManager is not { } missions ||
            scene.FloorId != info.LevelFloorID || info.ParamInt1 <= 0 || info.ParamInt2 < 0 ||
            GameData.SceneGroupStates.Find(scene.FloorId, info.ParamInt1) == null) return;
        if (arg is GroupStateInfo change && (change.EntryId != scene.EntryId || change.GroupId != info.ParamInt1))
            return;
        if (scene.GetGroupState(info.ParamInt1) == info.ParamInt2) await missions.FinishSubMission(info.ID);
    }

    // The supplied FinishWay table contains no quest using this condition.
    public override ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest, FinishWayExcel excel,
        object? arg) => ValueTask.CompletedTask;
}
