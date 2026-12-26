using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Database;
using March7thHoney.Enums.Mission;
using March7thHoney.Enums.Quest;
using March7thHoney.GameServer.Game.Battle;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Scene.Entity;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.KillMonster)]
public class MissionHandlerKillMonster : MissionFinishTypeHandler
{
    protected virtual bool Matches(SubMissionInfo info, EntityMonster monster) =>
        monster.InstId == info.ParamInt2 && (info.ParamInt1 == 0 || monster.GroupId == info.ParamInt1);

    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        // Instance IDs are local to a group, and groups are local to a floor.
        if (arg is not EntityMonster { IsAlive: false, IsGmSpawned: false } monster ||
            monster.Scene.Player != player || info.LevelFloorID != 0 && monster.Scene.FloorId != info.LevelFloorID ||
            info.LevelPlaneID != 0 && monster.Scene.PlaneId != info.LevelPlaneID || !Matches(info, monster) ||
            player.MissionManager is not { } missions ||
            missions.GetSubMissionStatus(info.ID) != MissionPhaseEnum.Accept) return;

        if (missions.GetMissionProgress(info.ID) + 1 < info.Progress)
        {
            await missions.AddMissionProgress(info.ID, 1);
            // A raid has no overworld defeat ledger to mark this player's save dirty.
            DatabaseHelper.MarkDirty(player.Uid);
            return;
        }

        await missions.FinishSubMission(info.ID);
    }

    public override ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg) => ValueTask.CompletedTask;
}

// 201070506 names instances 200001/200002 of group 17. The threshold can be smaller than the list.
[MissionFinishType(MissionFinishTypeEnum.KillMonsterList)]
public sealed class MissionHandlerKillMonsterList : MissionHandlerKillMonster
{
    protected override bool Matches(SubMissionInfo info, EntityMonster monster) =>
        info.ParamInt1 == monster.GroupId && info.ParamIntList?.Contains(monster.InstId) == true;
}

// 407201302, 407201309 and 407201311 count the same group's monsters towards different targets.
[MissionFinishType(MissionFinishTypeEnum.KillMonsterGroupList)]
public sealed class MissionHandlerKillMonsterGroupList : MissionHandlerKillMonster
{
    protected override bool Matches(SubMissionInfo info, EntityMonster monster) =>
        info.ParamIntList?.Contains(monster.GroupId) == true;
}

[MissionFinishType(MissionFinishTypeEnum.KillMonsterWithGameMode)]
public class MissionHandlerKillMonsterWithGameMode : MissionFinishTypeHandler
{
    protected virtual bool Matches(FinishWayExcel way, int mode, int npcId) =>
        way.ParamType == QuestParaTypeEnum.Equal && way.ParamInt1 == mode && way.ParamInt2 == npcId;

    public override ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg) =>
        ValueTask.CompletedTask;

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (arg is not EntityMonster { IsAlive: false, IsGmSpawned: false } monster ||
            monster.Scene.Player != player || player.QuestManager is not { } quests ||
            !Matches(excel, (int)monster.Scene.GameModeType, monster.MonsterData.ID)) return;
        await quests.AddQuestProgress(quest.QuestID, 1);
    }
}

[MissionFinishType(MissionFinishTypeEnum.KillMonsterInGameModeList)]
public sealed class MissionHandlerKillMonsterInGameModeList : MissionHandlerKillMonsterWithGameMode
{
    protected override bool Matches(FinishWayExcel way, int mode, int npcId) =>
        way.ParamType == QuestParaTypeEnum.ListContain && way.ParamInt1 == npcId && way.ParamIntList.Contains(mode);
}

[MissionFinishType(MissionFinishTypeEnum.KillMonsterInBattle)]
public sealed class MissionHandlerKillMonsterInBattle : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        // The 8000181..8000187 encounters name plane events 305001..305007 and battle monster 800204001.
        // Resolve the server's current stage, never a client-supplied stage prefix or an overworld NPC id.
        if (arg is not BattleInstance { BattleEndStatus: BattleEndStatus.BattleEndWin } battle ||
            battle.Player != player || !MissionManager.IsStoryStage(battle, info, info.ParamInt1) ||
            info.ParamIntList is not { Count: > 0 } targets || player.MissionManager is not { } missions) return;

        var stage = battle.Stages.Find(stage => stage.StageID == battle.StageId);
        if (stage == null) return;
        foreach (var wave in stage.MonsterList)
        foreach (var id in new[] { wave.Monster0, wave.Monster1, wave.Monster2, wave.Monster3, wave.Monster4 })
        {
            if (id == 0 || !targets.Contains(id)) continue;
            await missions.FinishSubMission(info.ID);
            return;
        }
    }

    public override ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg) => ValueTask.CompletedTask;
}
