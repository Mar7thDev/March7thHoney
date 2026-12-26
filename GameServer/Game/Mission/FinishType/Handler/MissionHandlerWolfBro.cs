using March7thHoney.Data;
using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

public abstract class MissionHandlerWolfBro : MissionFinishTypeHandler
{
    // The current mission table only uses these events for achievements.
    public override ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg) =>
        ValueTask.CompletedTask;

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (player.QuestManager is not { } quests || excel.Progress <= 0) return;
        var earned = excel.FinishType switch
        {
            MissionFinishTypeEnum.WolfBroKillMonster => arg is int kills && kills >= excel.ParamInt1 && kills > 0,
            MissionFinishTypeEnum.WolfBroBulletCntReachMax => arg is uint ammo && ammo > 0 &&
                ammo == GameData.SceneGroupStates.AmmoLimit,
            _ => false
        };
        if (earned) await quests.UpdateQuestProgress(quest.QuestID, excel.Progress);
    }
}

[MissionFinishType(MissionFinishTypeEnum.WolfBroKillMonster)]
public sealed class MissionHandlerWolfBroKill : MissionHandlerWolfBro;

[MissionFinishType(MissionFinishTypeEnum.WolfBroBulletCntReachMax)]
public sealed class MissionHandlerWolfBroAmmo : MissionHandlerWolfBro;
