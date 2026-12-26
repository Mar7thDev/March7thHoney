using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.AetherDivide;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

public abstract class MissionHandlerAetherDivide : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.GetComponentOrDefault<AetherDivideManager>() is not { } manager ||
            player.MissionManager is not { } missions || missions.GetSubMissionStatus(info.ID) != MissionPhaseEnum.Accept) return;
        var value = manager.Progress(info.FinishType, info.ParamInt1, info.ParamIntList);
        if (value >= Math.Max(1, info.Progress)) await missions.FinishSubMission(info.ID);
        else if (value > missions.GetMissionProgress(info.ID)) await missions.SetMissionProgress(info.ID, value);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest, FinishWayExcel excel,
        object? arg)
    {
        if (player.GetComponentOrDefault<AetherDivideManager>() is not { } manager ||
            player.QuestManager is not { } quests) return;
        var value = manager.Progress(excel.FinishType, excel.ParamInt1, excel.ParamIntList);
        if (value > quests.GetQuestProgress(quest.QuestID))
            await quests.UpdateQuestProgress(quest.QuestID, Math.Min(value, excel.Progress));
    }
}

[MissionFinishType(MissionFinishTypeEnum.AetherDivideCollectSpiritType)]
public sealed class MissionHandlerAetherDivideCollectSpiritType : MissionHandlerAetherDivide { }

[MissionFinishType(MissionFinishTypeEnum.AetherDivideCollectSpiritId)]
public sealed class MissionHandlerAetherDivideCollectSpiritId : MissionHandlerAetherDivide { }

[MissionFinishType(MissionFinishTypeEnum.AetherDivideCollectPassiveSkillType)]
public sealed class MissionHandlerAetherDivideCollectPassiveSkillType : MissionHandlerAetherDivide { }

[MissionFinishType(MissionFinishTypeEnum.AetherDivideTrainerLevel)]
public sealed class MissionHandlerAetherDivideTrainerLevel : MissionHandlerAetherDivide { }

[MissionFinishType(MissionFinishTypeEnum.AetherDivideSpiritLevel)]
public sealed class MissionHandlerAetherDivideSpiritLevel : MissionHandlerAetherDivide { }

[MissionFinishType(MissionFinishTypeEnum.AetherDivideFinishHyperlinkDuel)]
public sealed class MissionHandlerAetherDivideFinishHyperlinkDuel : MissionHandlerAetherDivide { }

[MissionFinishType(MissionFinishTypeEnum.AetherDivideCertainFinishHyperlinkDuel)]
public sealed class MissionHandlerAetherDivideCertainFinishHyperlinkDuel : MissionHandlerAetherDivide { }

[MissionFinishType(MissionFinishTypeEnum.StageWinList)]
public sealed class MissionHandlerStageWinList : MissionHandlerAetherDivide { }
