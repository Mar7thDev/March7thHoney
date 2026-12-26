using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.SwordTraining;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

/// <summary>Unique collection objectives can be recovered from a save. Per-action counters require a real action.</summary>
public abstract class MissionHandlerSwordTraining : MissionFinishTypeHandler
{
    public override ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg) =>
        ValueTask.CompletedTask;

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest, FinishWayExcel way,
        object? arg)
    {
        if (player.GetComponentOrDefault<SwordTrainingManager>() is not { } manager ||
            player.QuestManager is not { } quests) return;
        var data = manager.Data;
        bool Matches(int id) => way.ParamIntList.Count == 0 || way.ParamIntList.Contains(id);
        var collection = way.FinishType switch
        {
            MissionFinishTypeEnum.SwordTrainingFinishNewEnding => data.Endings,
            MissionFinishTypeEnum.SwordTrainingFinishNewStoryLine => data.FinishedLines,
            MissionFinishTypeEnum.SwordTrainingLearnDifferentSkill => data.Learned,
            _ => null
        };
        if (collection != null)
        {
            if (collection.Count > 0) await quests.UpdateQuestProgress(quest.QuestID, collection.Count(Matches));
            return;
        }

        if (arg is not MissionCountEvent e || e.FinishType != way.FinishType || data.Run is not { } run) return;
        var met = e.FinishType switch
        {
            MissionFinishTypeEnum.SwordTrainingDoAction or MissionFinishTypeEnum.SwordTrainingLearnSkill => Matches(e.Param),
            MissionFinishTypeEnum.SwordTrainingCombatPower => SwordTrainingRules.Power(run) >= way.ParamInt1,
            MissionFinishTypeEnum.SwordTrainingMoodValue => run.Mood <= way.ParamInt1,
            MissionFinishTypeEnum.SwordTrainingStatusValue => run.Status.Where((_, i) => Matches(i + 1))
                .Any(value => value >= way.ParamInt1),
            MissionFinishTypeEnum.SwordTrainingTurnActionsIn => run.Plan.Length == 4 && run.Plan.All(Matches),
            MissionFinishTypeEnum.SwordTrainingActionTurnStatusChange =>
                run.Status.Sum() - run.DayStart.Sum() >= way.ParamInt1,
            _ => false
        };
        if (met) await quests.AddQuestProgress(quest.QuestID, 1);
    }
}

[MissionFinishType(MissionFinishTypeEnum.SwordTrainingFinishNewEnding)]
public sealed class MissionHandlerSwordTrainingFinishNewEnding : MissionHandlerSwordTraining { }

[MissionFinishType(MissionFinishTypeEnum.SwordTrainingFinishNewStoryLine)]
public sealed class MissionHandlerSwordTrainingFinishNewStoryLine : MissionHandlerSwordTraining { }

[MissionFinishType(MissionFinishTypeEnum.SwordTrainingLearnDifferentSkill)]
public sealed class MissionHandlerSwordTrainingLearnDifferentSkill : MissionHandlerSwordTraining { }

[MissionFinishType(MissionFinishTypeEnum.SwordTrainingDoAction)]
public sealed class MissionHandlerSwordTrainingDoAction : MissionHandlerSwordTraining { }

[MissionFinishType(MissionFinishTypeEnum.SwordTrainingLearnSkill)]
public sealed class MissionHandlerSwordTrainingLearnSkill : MissionHandlerSwordTraining { }

[MissionFinishType(MissionFinishTypeEnum.SwordTrainingActionTurnStatusChange)]
public sealed class MissionHandlerSwordTrainingActionTurnStatusChange : MissionHandlerSwordTraining { }

[MissionFinishType(MissionFinishTypeEnum.SwordTrainingTurnActionsIn)]
public sealed class MissionHandlerSwordTrainingTurnActionsIn : MissionHandlerSwordTraining { }

[MissionFinishType(MissionFinishTypeEnum.SwordTrainingStatusValue)]
public sealed class MissionHandlerSwordTrainingStatusValue : MissionHandlerSwordTraining { }

[MissionFinishType(MissionFinishTypeEnum.SwordTrainingCombatPower)]
public sealed class MissionHandlerSwordTrainingCombatPower : MissionHandlerSwordTraining { }

[MissionFinishType(MissionFinishTypeEnum.SwordTrainingMoodValue)]
public sealed class MissionHandlerSwordTrainingMoodValue : MissionHandlerSwordTraining { }
