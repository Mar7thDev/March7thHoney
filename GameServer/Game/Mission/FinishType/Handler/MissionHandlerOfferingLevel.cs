using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.OfferingLevel)]
public class MissionHandlerOfferingLevel : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        var offering = player.OfferingManager?.GetOfferingData(info.ParamInt1);
        if (offering != null && offering.Level >= info.ParamInt2)
            await player.MissionManager!.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        var offering = player.OfferingManager?.GetOfferingData(excel.ParamInt1);
        if (offering != null && offering.Level >= excel.ParamInt2)
            await player.QuestManager!.UpdateQuestProgress(quest.QuestID, excel.Progress);
    }
}
