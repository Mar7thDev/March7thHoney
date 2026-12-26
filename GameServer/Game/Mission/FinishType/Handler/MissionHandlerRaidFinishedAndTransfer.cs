using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.RaidFinishedAndTransfer)]
public class MissionHandlerRaidFinishedAndTransfer : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        // A heartbeat can see the settled record before LeaveRaid has returned the team to the world.
        if (player.RaidManager is { Data.CurRaidId: 0 } raid && player.SceneInstance is { } scene &&
            scene.Excel.PlaneType != Enums.Scene.PlaneTypeEnum.Raid &&
            raid.GetRaidStatus(info.ParamInt1) == RaidStatus.Finish && player.MissionManager is { } missions)
            await missions.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        await ValueTask.CompletedTask;
    }
}
