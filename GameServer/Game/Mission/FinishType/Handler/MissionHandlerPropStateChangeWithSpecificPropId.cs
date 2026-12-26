using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.Enums.Quest;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Scene.Entity;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.PropStateChangeWithSpecificPropId)]
public sealed class MissionHandlerPropStateChangeWithSpecificPropId : MissionFinishTypeHandler
{
    public override ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg) =>
        ValueTask.CompletedTask;

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        // 2200010 counts EventOpen (19) on MazeProp 103025 in one area. 2200016 uses several ids across
        // all areas. State zero is a real Closed transition, as used by 4044213.
        if (arg is not EntityProp { IsGmSpawned: false } prop || prop.Scene != player.SceneInstance ||
            player.QuestManager is not { } quests || excel.ParamType != QuestParaTypeEnum.ListContain ||
            excel.ParamInt1 != (int)prop.State || !excel.ParamIntList.Contains(prop.Excel.ID) ||
            excel.MazePlaneID != 0 && excel.MazePlaneID != prop.Scene.PlaneId ||
            excel.MazeFloorID != 0 && excel.MazeFloorID != prop.Scene.FloorId ||
            excel.MazeDimensionID != 0 && excel.MazeDimensionID != prop.Scene.ResolveDimensionId()) return;
        await quests.AddQuestProgress(quest.QuestID, 1);
    }
}
