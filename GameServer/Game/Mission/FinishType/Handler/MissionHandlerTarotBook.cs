using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.TarotBook;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

// A book queried after reconnect can satisfy an already accepted objective without replaying a request.
public abstract class MissionHandlerTarotBook : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.GetComponentOrDefault<TarotBookManager>() is not { } manager ||
            player.MissionManager is not { } missions) return;

        var count = manager.Progress(info.FinishType, info.ParamInt1, info.ParamIntList);
        if (count >= Math.Max(info.Progress, 1)) await missions.FinishSubMission(info.ID);
        else if (count > missions.GetMissionProgress(info.ID)) await missions.SetMissionProgress(info.ID, count);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (player.GetComponentOrDefault<TarotBookManager>() is not { } manager ||
            player.QuestManager is not { } quests) return;

        var count = manager.Progress(excel.FinishType, excel.ParamInt1, excel.ParamIntList);
        if (count > 0) await quests.UpdateQuestProgress(quest.QuestID, count);
    }
}

[MissionFinishType(MissionFinishTypeEnum.TarotBookOpenPackCnt)]
public sealed class MissionHandlerTarotBookOpenPackCnt : MissionHandlerTarotBook { }

[MissionFinishType(MissionFinishTypeEnum.TarotBookUnlockGivenStoryCnt)]
public sealed class MissionHandlerTarotBookUnlockGivenStoryCnt : MissionHandlerTarotBook { }

[MissionFinishType(MissionFinishTypeEnum.TarotBookUnlockGivenCharacterStoryCnt)]
public sealed class MissionHandlerTarotBookUnlockGivenCharacterStoryCnt : MissionHandlerTarotBook { }

[MissionFinishType(MissionFinishTypeEnum.TarotBookFinishGivenStoryCnt)]
public sealed class MissionHandlerTarotBookFinishGivenStoryCnt : MissionHandlerTarotBook { }

[MissionFinishType(MissionFinishTypeEnum.TarotBookFinishStoryCnt)]
public sealed class MissionHandlerTarotBookFinishStoryCnt : MissionHandlerTarotBook { }

[MissionFinishType(MissionFinishTypeEnum.TarotBookFinishInteraction)]
public sealed class MissionHandlerTarotBookFinishInteraction : MissionHandlerTarotBook { }
