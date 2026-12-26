using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.Enums.Quest;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.MainMissionHasCustomValue)]
public sealed class MissionHandlerMainMissionHasCustomValue : MissionFinishTypeHandler
{
    public override ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg) =>
        ValueTask.CompletedTask;

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (excel.ParamType != QuestParaTypeEnum.Equal || excel.ParamInt2 <= 0 || string.IsNullOrEmpty(excel.ParamStr1) ||
            player.MissionManager is not { } missions || player.QuestManager is not { } quests) return;
        var values = missions.GetMainMissionCustomValues(excel.ParamInt2);
        if (values.Any(value => value.Key == excel.ParamStr1 && value.CustomValue == excel.ParamInt1))
            await quests.UpdateQuestProgress(quest.QuestID, 1);
    }
}
