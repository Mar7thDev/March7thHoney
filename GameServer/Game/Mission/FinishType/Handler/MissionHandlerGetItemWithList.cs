using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

/// <summary>
///     Finishes when the player obtains an item from <see cref="SubMissionInfo.ParamIntList" /> (ParamType: ListContain).
/// </summary>
[MissionFinishType(MissionFinishTypeEnum.GetItemWithList)]
public class MissionHandlerGetItemWithList : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (info.ParamIntList is not { Count: > 0 }) return;

        if (arg is Item item)
        {
            if (info.ParamIntList.Contains((int)item.ItemId))
                await player.MissionManager!.FinishSubMission(info.ID);
            return;
        }

        if (player.InventoryManager is { } inventory &&
            info.ParamIntList.Any(id => inventory.GetItem(id)?.Count > 0))
            await player.MissionManager!.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        // No 4.8 quest uses GetItemWithList.
        await ValueTask.CompletedTask;
    }
}
