using March7thHoney.Data;
using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.RogueUnlockBuff)]
public class MissionHandlerRogueUnlockBuff : MissionFinishTypeHandler
{
    public override ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        return ValueTask.CompletedTask;
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (player.RogueManager == null) return;
        var targetType = excel.ParamInt1;
        var count = player.RogueManager.RogueData.HandbookBuffs
            .Distinct()
            .Count(buffId =>
                GameData.RogueBuffData.TryGetValue(buffId * 100 + 1, out var row) &&
                row is RogueBuffExcel &&
                (targetType == 0 || row.RogueBuffType == targetType));
        if (count > 0)
            await player.QuestManager!.UpdateQuestProgress(quest.QuestID, count);
    }
}
