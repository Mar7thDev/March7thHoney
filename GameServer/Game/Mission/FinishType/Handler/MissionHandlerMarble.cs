using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.Marble;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

/// <summary>Both steps read the save, so a match won or a seal bought before the step was accepted still counts.</summary>
public abstract class MissionHandlerMarble : MissionFinishTypeHandler
{
    private static bool Reached(PlayerInstance player, MissionFinishTypeEnum type, int id)
    {
        if (player.GetComponentOrDefault<MarbleManager>() is not { } marble) return false;
        return type switch
        {
            MissionFinishTypeEnum.MarbleFinishMatch => marble.Data.FinishedMatches.Contains(id),
            MissionFinishTypeEnum.MarbleGetSeal => marble.OwnedSeals().Contains(id),
            _ => false
        };
    }

    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.MissionManager is { } missions && Reached(player, info.FinishType, info.ParamInt1))
            await missions.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (player.QuestManager is { } quests && Reached(player, excel.FinishType, excel.ParamInt1))
            await quests.UpdateQuestProgress(quest.QuestID, excel.Progress);
    }
}

[MissionFinishType(MissionFinishTypeEnum.MarbleFinishMatch)]
public sealed class MissionHandlerMarbleFinishMatch : MissionHandlerMarble;

[MissionFinishType(MissionFinishTypeEnum.MarbleGetSeal)]
public sealed class MissionHandlerMarbleGetSeal : MissionHandlerMarble;
