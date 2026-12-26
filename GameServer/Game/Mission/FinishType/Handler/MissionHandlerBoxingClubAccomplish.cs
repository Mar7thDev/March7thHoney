using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.BoxingClub;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.BoxingClubAccomplish)]
public sealed class MissionHandlerBoxingClubAccomplish : MissionFinishTypeHandler
{
    private static bool Meets(PlayerInstance player, int limit, int challenge, object? arg)
    {
        if (challenge <= 0 || limit < 0) return false;
        var rounds = arg is BoxingClubClear clear
            ? clear.Challenge == challenge ? clear.Rounds : 0
            : player.GetComponentOrDefault<BoxingClubManager>()?.BestRounds(challenge) ?? 0;
        return rounds > 0 && (limit == 0 || rounds <= limit);
    }

    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.MissionManager is { } missions && Meets(player, info.ParamInt1, info.ParamInt2, arg))
            await missions.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        // Several permanent and time-limited quests share the same FinishWay. Only the actual
        // permanent quest IDs feed the resident finish-list milestones.
        if (player.QuestManager is { } quests && BoxingClubRules.QuestEnabled(player, quest.QuestID) &&
            Meets(player, excel.ParamInt1, excel.ParamInt2, arg))
            await quests.UpdateQuestProgress(quest.QuestID, 1);
    }
}
