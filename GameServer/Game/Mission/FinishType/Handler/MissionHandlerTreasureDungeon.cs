using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.TreasureDungeon;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

public abstract class MissionHandlerTreasureDungeon : MissionFinishTypeHandler
{
    private static bool Reached(PlayerInstance player, MissionFinishTypeEnum type, int first, int second)
    {
        if (player.GetComponentOrDefault<TreasureDungeonManager>() is not { } dungeon || first <= 0) return false;
        return type switch
        {
            MissionFinishTypeEnum.TreasureDungeonAccomplish => dungeon.Passed((uint)first),
            MissionFinishTypeEnum.TreasureDungeonFinishFloor => second > 0 &&
                dungeon.Data.Progress.Floors.GetValueOrDefault((uint)second) >= first,
            _ => false
        };
    }

    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.MissionManager is { } missions && Reached(player, info.FinishType, info.ParamInt1, info.ParamInt2))
            await missions.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (player.QuestManager is { } quests && Reached(player, excel.FinishType, excel.ParamInt1, excel.ParamInt2))
            await quests.UpdateQuestProgress(quest.QuestID, excel.Progress);
    }
}

[MissionFinishType(MissionFinishTypeEnum.TreasureDungeonAccomplish)]
public sealed class MissionHandlerTreasureDungeonAccomplish : MissionHandlerTreasureDungeon;

[MissionFinishType(MissionFinishTypeEnum.TreasureDungeonFinishFloor)]
public sealed class MissionHandlerTreasureDungeonFloor : MissionHandlerTreasureDungeon;
