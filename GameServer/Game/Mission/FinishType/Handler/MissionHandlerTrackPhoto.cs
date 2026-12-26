using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.TrackPhoto;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.TrackPhotoSettleStageCnt)]
public sealed class MissionHandlerTrackPhotoSettleStageCnt : MissionFinishTypeHandler
{
    // The story checks settlement alone. Tier quests 6029101..6029118 require one, two or three stars.
    private static bool Matches(TrackPhotoSettlement result, int stars, List<int>? stages) =>
        result.Stars >= stars && stages?.Contains((int)result.StageId) == true;

    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (arg is TrackPhotoSettlement result && Matches(result, info.ParamInt1, info.ParamIntList) &&
            player.MissionManager is { } missions)
            await missions.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (arg is TrackPhotoSettlement result && Matches(result, excel.ParamInt1, excel.ParamIntList) &&
            player.QuestManager is { } quests)
            await quests.AddQuestProgress(quest.QuestID, 1);
    }
}

[MissionFinishType(MissionFinishTypeEnum.TrackPhotoStageStarCnt)]
public sealed class MissionHandlerTrackPhotoStageStarCnt : MissionFinishTypeHandler
{
    public override ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg) =>
        ValueTask.CompletedTask;

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (arg is TrackPhotoSettlement result && player.QuestManager is { } quests)
            await quests.UpdateQuestProgress(quest.QuestID, result.TotalStars);
    }
}
