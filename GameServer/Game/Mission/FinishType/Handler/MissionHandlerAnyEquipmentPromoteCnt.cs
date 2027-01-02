using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.AnyEquipmentPromoteCnt)]
public class MissionHandlerAnyEquipmentPromoteCnt : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        // this type wont be used in mission
        await ValueTask.CompletedTask;
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        // Promotion is 0-based: the first ascension sets it to 1, matching AllAvatarPromoteCnt.
        var promoteCount = 0;
        foreach (var equipment in player.InventoryManager?.Data.EquipmentItems ?? [])
            promoteCount += equipment.Promotion;
        await player.QuestManager!.UpdateQuestProgress(quest.QuestID, promoteCount);
    }
}
