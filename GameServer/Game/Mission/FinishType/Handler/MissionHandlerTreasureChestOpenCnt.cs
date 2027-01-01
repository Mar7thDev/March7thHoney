using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.Enums.Scene;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

/// <summary>
///     Counts the chests of the listed MazeChest types opened while the step or quest is running. The event
///     carries the opened chest's MazeChest row; chests opened before the step was accepted do not count, since
///     the Hexanexus chain asks for 15 and then 14 more out of the 30 chests of that type.
/// </summary>
[MissionFinishType(MissionFinishTypeEnum.TreasureChestOpenCnt)]
public class MissionHandlerTreasureChestOpenCnt : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (arg is MazeChestExcel chest && Matches(chest, info.ParamIntList))
            await player.MissionManager!.AddMissionProgress(info.ID, 1);

        if (player.MissionManager!.GetMissionProgress(info.ID) >= info.Progress)
            await player.MissionManager!.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (arg is MazeChestExcel chest && Matches(chest, excel.ParamIntList))
            await player.QuestManager!.AddQuestProgress(quest.QuestID, 1);
    }

    private static bool Matches(MazeChestExcel chest, List<int>? types) =>
        types?.Any(type => chest.ChestType.Contains((ChestTypeEnum)type)) == true;
}
