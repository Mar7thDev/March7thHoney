using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.FinishQuest)]
public class MissionHandlerFinishQuest : MissionFinishTypeHandler
{
    public override ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg) =>
        ValueTask.CompletedTask;

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (player.QuestManager is not { } quests) return;
        var requireClaim = excel.FinishType == MissionFinishTypeEnum.FinishQuestListAndTakeReward;
        var progress = 0;
        foreach (var id in excel.ParamIntList.Distinct())
        {
            var status = quests.GetQuestStatus(id);
            if (status == QuestStatus.QuestClose || (!requireClaim && status == QuestStatus.QuestFinish)) progress++;
        }
        await quests.UpdateQuestProgress(quest.QuestID, progress);
    }
}

[MissionFinishType(MissionFinishTypeEnum.FinishQuestListAndTakeReward)]
public sealed class MissionHandlerFinishQuestListAndTakeReward : MissionHandlerFinishQuest { }
