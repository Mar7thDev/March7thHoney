using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.LimaoNews;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.LimaoNewsFinishFirstEnterMainPage)]
public sealed class MissionHandlerLimaoNewsFirstEntry : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.GetComponentOrDefault<LimaoNewsManager>()?.Data.EnteredMainPage == true &&
            player.MissionManager is { } missions) await missions.FinishSubMission(info.ID);
    }

    public override ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg) => ValueTask.CompletedTask;
}

[MissionFinishType(MissionFinishTypeEnum.LimaoNewsFinishOfficeEvent)]
public class MissionHandlerLimaoNewsOfficeEvent : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.GetComponentOrDefault<LimaoNewsManager>()?.EventFinished(info.ParamInt1) == true &&
            player.MissionManager is { } missions) await missions.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (player.GetComponentOrDefault<LimaoNewsManager>()?.EventFinished(excel.ParamInt1) == true &&
            player.QuestManager is { } quests) await quests.UpdateQuestProgress(quest.QuestID, 1);
    }
}

// Resource.bin stores enum numbers. The earlier 370064 cache and the current 400004 export share the same rule.
[MissionFinishType(MissionFinishTypeEnum.LegacyLimaoNewsFinishOfficeEvent)]
public sealed class MissionHandlerLegacyLimaoNewsOfficeEvent : MissionHandlerLimaoNewsOfficeEvent;
