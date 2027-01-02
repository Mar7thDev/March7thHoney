using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.Alley;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

/// <summary>
///     Special and raid orders read the save. Linking a shop only counts on a submission: the step is what opens the
///     logistics page, so there is always a new one.
/// </summary>
public abstract class MissionHandlerAlley : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.GetComponentOrDefault<AlleyManager>() is not { } alley ||
            player.MissionManager is not { } missions) return;
        var done = info.FinishType switch
        {
            MissionFinishTypeEnum.AlleySpecialOrderFinishById =>
                alley.Data.DoneSpecialOrders.Contains(info.ParamInt1),
            MissionFinishTypeEnum.ActivityRaidAlleyOrderFinishById => alley.Data.DoneRaidOrders.Contains(info.ParamInt1),
            MissionFinishTypeEnum.AlleyLogisticsShopLink => arg is AlleyShopsLinked linked &&
                info.ParamIntList is { Count: > 0 } wanted && wanted.All(linked.Shops.Contains),
            _ => false
        };
        if (done) await missions.FinishSubMission(info.ID);
    }

    public override ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg) => ValueTask.CompletedTask;
}

[MissionFinishType(MissionFinishTypeEnum.AlleySpecialOrderFinishById)]
public sealed class MissionHandlerAlleySpecialOrder : MissionHandlerAlley;

[MissionFinishType(MissionFinishTypeEnum.ActivityRaidAlleyOrderFinishById)]
public sealed class MissionHandlerAlleyRaidOrder : MissionHandlerAlley;

[MissionFinishType(MissionFinishTypeEnum.AlleyLogisticsShopLink)]
public sealed class MissionHandlerAlleyShopLink : MissionHandlerAlley;

[MissionFinishType(MissionFinishTypeEnum.AlleyNormalOrderFinish)]
public sealed class MissionHandlerAlleyNormalOrder : MissionCountEventHandler
{
    protected override MissionFinishTypeEnum FinishType => MissionFinishTypeEnum.AlleyNormalOrderFinish;
}
