using March7thHoney.Data;
using March7thHoney.Data.Config;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Battle;
using March7thHoney.GameServer.Game.Scene.Entity;

namespace March7thHoney.GameServer.Game.Mission;

public partial class MissionManager
{
    /// <summary>
    ///     A story event can name a stage directly or its world-level-independent event. Match the stage
    ///     the server actually started, including the fixed level of a story trial. An activity that uses
    ///     the same stage with its own team has separate objectives.
    /// </summary>
    internal static bool IsStoryStage(BattleInstance battle, SubMissionInfo objective, int target)
    {
        if (target <= 0 || battle.HasActivityLineup || battle.ActivityResultValidator != null ||
            battle.GridFightContext != null || battle.IsTrialActivityBattle || battle.IsGmSpawnedEncounter ||
            battle.CustomWaves is { Count: > 0 } || battle.CocoonId != 0 || battle.MappingInfoId != 0 ||
            battle.CalyxOverride != null || battle.CollegeConfigExcel != null ||
            objective.LevelFloorID != 0 && objective.LevelFloorID != battle.OriginFloorId ||
            objective.LevelPlaneID != 0 && objective.LevelPlaneID != battle.OriginPlaneId) return false;

        var stage = battle.StageId;
        if (stage <= 0 || !battle.Stages.Any(row => row.StageID == stage)) return false;
        if (stage == target) return true;
        // StageConfig uses event * 10 + worldLevel, not a free-form decimal prefix.
        if (stage / 10 == target) return true;
        return GameData.PlaneEventData.TryGetValue(target * 10 + battle.WorldLevel, out var evt) &&
               evt.EventID == target && evt.StageID == stage;
    }

    internal bool HasPendingStoryBattle(BattleInstance battle) =>
        GetRunningSubMissionList().Any(step => step.FinishType switch
        {
            MissionFinishTypeEnum.StageWin or MissionFinishTypeEnum.KillMonsterInBattle =>
                IsStoryStage(battle, step, step.ParamInt1),
            MissionFinishTypeEnum.BattleWinWithCustomValue => IsStoryStage(battle, step, step.ParamInt2),
            _ => false
        });

    /// <summary>
    ///     Take one snapshot of each set of objectives. A kill can finish a step that accepts another kill
    ///     type in the same group. The new step must wait for a different target.
    /// </summary>
    public async ValueTask OnMonsterDefeated(EntityMonster monster)
    {
        if (monster.IsAlive || monster.IsGmSpawned || monster.Scene.Player != Player) return;

        var quests = Player.QuestManager;
        var questIds = quests?.GetRunningQuestIds() ?? [];
        foreach (var info in GetRunningSubMissionList())
        {
            if (info.FinishType is not (MissionFinishTypeEnum.KillMonster or MissionFinishTypeEnum.KillMonsterList
                or MissionFinishTypeEnum.KillMonsterGroupList)) continue;
            if (FinishTypeHandlers.TryGetValue(info.FinishType, out var handler))
                await handler.HandleMissionFinishType(Player, info, monster);
        }

        if (quests == null) return;
        foreach (var questId in questIds)
        {
            if (!GameData.QuestDataData.TryGetValue(questId, out var quest) ||
                !GameData.FinishWayData.TryGetValue(quest.FinishWayID, out var way) ||
                way.FinishType is not (MissionFinishTypeEnum.KillMonsterWithGameMode or
                    MissionFinishTypeEnum.KillMonsterInGameModeList)) continue;
            if (FinishTypeHandlers.TryGetValue(way.FinishType, out var handler))
                await handler.HandleQuestFinishType(Player, quest, way, monster);
        }

        await quests.SyncQuest();
    }
}
