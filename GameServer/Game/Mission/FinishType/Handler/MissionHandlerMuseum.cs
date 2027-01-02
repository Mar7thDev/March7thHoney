using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.Museum;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.MuseumWorkDayCnt)]
public class MissionHandlerMuseumWorkDayCnt : MissionCountEventHandler
{
    protected override MissionFinishTypeEnum FinishType => MissionFinishTypeEnum.MuseumWorkDayCnt;
}

[MissionFinishType(MissionFinishTypeEnum.MuseumPhaseFinish)]
public class MissionHandlerMuseumPhaseFinish : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.GetComponentOrDefault<MuseumManager>()?.IsPhaseFinished(info.ParamInt1) == true)
            await player.MissionManager!.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (player.GetComponentOrDefault<MuseumManager>()?.IsPhaseFinished(excel.ParamInt1) == true)
            await player.QuestManager!.UpdateQuestProgress(quest.QuestID, 1);
    }
}
