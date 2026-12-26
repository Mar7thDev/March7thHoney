using March7thHoney.Enums.Mission;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.GridFightBuyExp)]
public sealed class MissionHandlerGridFightBuyExp : MissionCountEventHandler
{
    protected override MissionFinishTypeEnum FinishType => MissionFinishTypeEnum.GridFightBuyExp;
}

[MissionFinishType(MissionFinishTypeEnum.GridFightGetInterest)]
public sealed class MissionHandlerGridFightGetInterest : MissionCountEventHandler
{
    protected override MissionFinishTypeEnum FinishType => MissionFinishTypeEnum.GridFightGetInterest;
}

[MissionFinishType(MissionFinishTypeEnum.GridFightUseConsumable)]
public sealed class MissionHandlerGridFightUseConsumable : MissionCountEventHandler
{
    protected override MissionFinishTypeEnum FinishType => MissionFinishTypeEnum.GridFightUseConsumable;
    protected override bool MatchParamList => true;
}
