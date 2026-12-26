using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.WaitDays)]
public sealed class MissionHandlerWaitDays : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.MissionManager is not { } missions || info.ParamInt1 <= 0 ||
            missions.GetSubMissionStatus(info.ID) != MissionPhaseEnum.Accept) return;
        if (ServerTimeProvider.GetResetDay(player.Data) - missions.StartWait(info.ID) >= info.ParamInt1)
            await missions.FinishSubMission(info.ID);
    }

    public override ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest, FinishWayExcel excel,
        object? arg) => ValueTask.CompletedTask;
}
