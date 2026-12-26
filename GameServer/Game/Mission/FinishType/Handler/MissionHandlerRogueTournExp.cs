using March7thHoney.Data;
using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.RogueTourn;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.RogueTournGetExpCnt)]
public class MissionHandlerRogueTournExp : MissionFinishTypeHandler
{
    public override ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg) =>
        ValueTask.CompletedTask;

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (player.RogueTournManager is not { } manager || player.QuestManager is not { } quests ||
            manager.Data.Exp <= 0 || excel.ParamInt1 != 0 && excel.ParamInt1 != RogueTournProtoBuilder.CurMainTournId) return;

        // Read the authoritative cumulative total. Reopening the ladder or retrying the settle
        // notification must not add the run's experience a second time.
        var progress = manager.Data.Exp;
        if (excel.FinishType == MissionFinishTypeEnum.RogueTournExpLevelReach)
            progress = GameData.RogueTournExpRewardData.Values
                .Where(row => row.MainTournID == RogueTournProtoBuilder.CurMainTournId && row.Exp <= manager.Data.Exp)
                .Select(row => row.Level).DefaultIfEmpty().Max();

        await quests.UpdateQuestProgress(quest.QuestID, progress);
    }
}

[MissionFinishType(MissionFinishTypeEnum.RogueTournExpLevelReach)]
public sealed class MissionHandlerRogueTournLevel : MissionHandlerRogueTournExp { }
