using March7thHoney.Data;
using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.EnterRaidScene)]
public class MissionHandlerEnterRaidScene : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.RaidManager is not { } raid || player.MissionManager is not { } missions ||
            info.ParamInt1 <= 0 || !GameData.MapEntranceData.TryGetValue(info.ParamInt2, out var entrance) ||
            GameData.GetFloorInfo(entrance.FloorID) == null) return;

        // A story can lead from one raid straight into the next.
        if (raid.Data.CurRaidId != info.ParamInt1 && await raid.EnterRaid(info.ParamInt1, 0) == null) return;
        if (raid.Data.CurRaidId != info.ParamInt1) return;

        // EnterScene's bool only indicates a map transition. A failed lookup must keep the objective
        // pending, and a player already on the destination floor need not reload the scene.
        if (player.SceneInstance?.EntryId != info.ParamInt2 &&
            !(await player.TryEnterScene(info.ParamInt2, 0, true)).Success) return;
        if (player.SceneInstance?.FloorId == entrance.FloorID && raid.Data.CurRaidId == info.ParamInt1)
            await missions.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        // this type wont be used in quest
        await ValueTask.CompletedTask;
    }
}
