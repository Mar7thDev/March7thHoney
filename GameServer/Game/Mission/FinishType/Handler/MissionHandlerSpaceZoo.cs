using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.SpaceZoo;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

public abstract class MissionHandlerSpaceZoo : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.GetComponentOrDefault<SpaceZooManager>() is not { } manager ||
            player.MissionManager is not { } missions || missions.GetSubMissionStatus(info.ID) != MissionPhaseEnum.Accept) return;

        var count = manager.Progress(info.FinishType, info.ParamInt1);
        if (count >= Math.Max(info.Progress, 1)) await missions.FinishSubMission(info.ID);
        else if (count > missions.GetMissionProgress(info.ID)) await missions.SetMissionProgress(info.ID, count);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest, FinishWayExcel excel,
        object? arg)
    {
        if (player.GetComponentOrDefault<SpaceZooManager>() is not { } manager ||
            player.QuestManager is not { } quests) return;
        var count = manager.Progress(excel.FinishType, excel.ParamInt1);
        if (count > quests.GetQuestProgress(quest.QuestID))
            await quests.UpdateQuestProgress(quest.QuestID, Math.Min(count, excel.Progress));
    }
}

[MissionFinishType(MissionFinishTypeEnum.SpaceZooHybridCount)]
public sealed class MissionHandlerSpaceZooHybridCount : MissionHandlerSpaceZoo { }

[MissionFinishType(MissionFinishTypeEnum.SpaceZooUnlockSpecialCount)]
public sealed class MissionHandlerSpaceZooUnlockSpecialCount : MissionHandlerSpaceZoo { }

[MissionFinishType(MissionFinishTypeEnum.SpaceZooUnlockSpecialID)]
public sealed class MissionHandlerSpaceZooUnlockSpecialID : MissionHandlerSpaceZoo { }

[MissionFinishType(MissionFinishTypeEnum.SpaceZooOpCatteryCount)]
public sealed class MissionHandlerSpaceZooOpCatteryCount : MissionHandlerSpaceZoo { }

[MissionFinishType(MissionFinishTypeEnum.SpaceZooExpPoint)]
public sealed class MissionHandlerSpaceZooExpPoint : MissionHandlerSpaceZoo { }

[MissionFinishType(MissionFinishTypeEnum.SpaceZooExpLevel)]
public sealed class MissionHandlerSpaceZooExpLevel : MissionHandlerSpaceZoo { }

[MissionFinishType(MissionFinishTypeEnum.SpaceZooUnlockFeatureCount)]
public sealed class MissionHandlerSpaceZooUnlockFeatureCount : MissionHandlerSpaceZoo { }
