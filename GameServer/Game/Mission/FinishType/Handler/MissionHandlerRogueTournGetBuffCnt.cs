using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.RogueTournGetBuffCnt)]
public class MissionHandlerRogueTournGetBuffCnt : MissionFinishTypeHandler
{
    public override ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        return ValueTask.CompletedTask;
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        var count = player.RogueTournManager?.Handbook.Buffs.Count ?? 0;
        if (count > 0)
            await player.QuestManager!.UpdateQuestProgress(quest.QuestID, count);
    }
}
