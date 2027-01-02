using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.CakeCatchOpenBox)]
public class MissionHandlerCakeCatchOpenBox : MissionCountEventHandler
{
    protected override MissionFinishTypeEnum FinishType => MissionFinishTypeEnum.CakeCatchOpenBox;
}

[MissionFinishType(MissionFinishTypeEnum.CakeCatchSearchCake)]
public class MissionHandlerCakeCatchSearchCake : MissionCountEventHandler
{
    protected override MissionFinishTypeEnum FinishType => MissionFinishTypeEnum.CakeCatchSearchCake;

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        // FinishWay 4055218 names a specific creation in ParamInt3, not a generic search.
        if (excel.ParamInt3 == 0) await base.HandleQuestFinishType(player, quest, excel, arg);
    }
}
