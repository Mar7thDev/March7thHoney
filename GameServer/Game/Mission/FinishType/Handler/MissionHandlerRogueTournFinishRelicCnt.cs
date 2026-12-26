using March7thHoney.Enums.Mission;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.RogueTournFinishRelicCnt)]
public sealed class MissionHandlerRogueTournFinishRelicCnt : MissionCountEventHandler
{
    protected override MissionFinishTypeEnum FinishType => MissionFinishTypeEnum.RogueTournFinishRelicCnt;
}
