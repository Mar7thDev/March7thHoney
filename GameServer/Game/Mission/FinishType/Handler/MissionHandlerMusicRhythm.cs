using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.MusicRhythm;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.MusicRhythmFinishLevel)]
public sealed class MissionHandlerMusicRhythmFinishLevel : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (arg is RhythmResult result && result.LevelId == info.ParamInt1 && result.Stars >= info.ParamInt2 &&
            player.MissionManager is { } missions)
            await missions.FinishSubMission(info.ID);
    }

    public override ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg) => ValueTask.CompletedTask;
}

[MissionFinishType(MissionFinishTypeEnum.MusicRhythmSaveSongConfig)]
public sealed class MissionHandlerMusicRhythmSaveSongConfig : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (arg is RhythmSettingsSaved saved && saved.SongId == info.ParamInt1 && player.MissionManager is { } missions)
            await missions.FinishSubMission(info.ID);
    }

    public override ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg) => ValueTask.CompletedTask;
}

[MissionFinishType(MissionFinishTypeEnum.MusicRhythmFinishAllLevel)]
public sealed class MissionHandlerMusicRhythmFinishAllLevel : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        // 802612001/802612101 can be accepted after the last qualifying play.
        if (arg is not RhythmResult && !(info.IsBackTrack && arg == null)) return;
        if (player.GetComponentOrDefault<MusicRhythmManager>()?.AllLevelsAtLeast(info.ParamInt1, info.ParamInt2) == true &&
            player.MissionManager is { } missions)
            await missions.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (arg is RhythmResult && player.QuestManager is { } quests &&
            player.GetComponentOrDefault<MusicRhythmManager>()?.AllLevelsAtLeast(excel.ParamInt1, excel.ParamInt2) == true)
            await quests.FinishQuest(quest.QuestID, false);
    }
}

[MissionFinishType(MissionFinishTypeEnum.MusicRhythmFinishAnyLevel)]
public sealed class MissionHandlerMusicRhythmFinishAnyLevel : MissionFinishTypeHandler
{
    public override ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg) =>
        ValueTask.CompletedTask;

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        // 4053623 requires the hard difficulty (range 2..2) and three stars.
        if (arg is RhythmResult result && result.Difficulty >= excel.ParamInt1 &&
            result.Difficulty <= excel.ParamInt2 && result.Stars >= excel.ParamInt3 &&
            player.QuestManager is { } quests)
            await quests.AddQuestProgress(quest.QuestID, 1);
    }
}

[MissionFinishType(MissionFinishTypeEnum.MusicRhythmLevelStarCnt)]
public sealed class MissionHandlerMusicRhythmLevelStarCnt : MissionFinishTypeHandler
{
    public override ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg) =>
        ValueTask.CompletedTask;

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (arg is RhythmResult result && player.QuestManager is { } quests)
            await quests.UpdateQuestProgress(quest.QuestID, result.NormalStars);
    }
}

[MissionFinishType(MissionFinishTypeEnum.MusicRhythmUnlockTrackCnt)]
public sealed class MissionHandlerMusicRhythmUnlockTrackCnt : MissionFinishTypeHandler
{
    public override ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg) =>
        ValueTask.CompletedTask;

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (arg is RhythmTracksUnlocked tracks && player.QuestManager is { } quests)
            await quests.UpdateQuestProgress(quest.QuestID, tracks.Count);
    }
}
