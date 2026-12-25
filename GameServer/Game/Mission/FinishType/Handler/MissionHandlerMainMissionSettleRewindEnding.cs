using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

/// <summary>ParamInt1 = main mission, ParamIntList = the ending subs that satisfy the step once settled.</summary>
[MissionFinishType(MissionFinishTypeEnum.MainMissionSettleRewindEnding)]
public class MissionHandlerMainMissionSettleRewindEnding : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        var settled = player.MissionManager!.GetSettledRewindEnding(info.ParamInt1);
        if (settled != 0 && info.ParamIntList?.Contains(settled) == true)
            await player.MissionManager.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        var settled = player.MissionManager!.GetSettledRewindEnding(excel.ParamInt1);
        if (settled != 0 && excel.ParamIntList.Contains(settled))
            await player.QuestManager!.UpdateQuestProgress(quest.QuestID, 1);
    }
}
