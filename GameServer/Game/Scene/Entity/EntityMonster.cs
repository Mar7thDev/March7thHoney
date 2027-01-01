using March7thHoney.Data;
using March7thHoney.Data.Config.Scene;
using March7thHoney.Data.Excel;
using March7thHoney.Database.Inventory;
using March7thHoney.GameServer.Game.Battle;
using March7thHoney.GameServer.Game.Scene.Component;
using March7thHoney.GameServer.Server.Packet.Send.Scene;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Scene.Entity;

public class EntityMonster(
    SceneInstance scene,
    Position pos,
    Position rot,
    int groupId,
    int instId,
    NPCMonsterDataExcel excel,
    MonsterInfo info) : BaseGameEntity, IGameModifier
{
    public Position Position { get; set; } = pos;
    public Position Rotation { get; set; } = rot;
    public int InstId { get; set; } = instId;
    public SceneInstance Scene { get; set; } = scene;
    public NPCMonsterDataExcel MonsterData { get; set; } = excel;
    public MonsterInfo Info { get; set; } = info;
    public SceneBuff? TempBuff { get; set; }
    private readonly Lock _killLock = new();
    public bool IsAlive { get; private set; } = true;

    public int EventId { get; set; } = info.EventID;
    public int CustomStageId { get; set; } = 0;

    public int RogueMonsterId { get; set; } = 0;
    public int CustomLevel { get; set; } = 0;
    public int HardLevelGroup { get; set; } = 0;

    // rogue_game_info.DPCNDADDCAJ (JNBOIFCNBCH); Divergent Universe room mobs stamp 1.
    public int RogueMonsterKind { get; set; } = 0;

    /// <summary>
    ///     Created at runtime by the /spawn GM command. Such monsters live only in memory, never advance
    ///     KillMonster/StageWin missions, and <see cref="CustomLevel" /> is honoured as their battle level.
    /// </summary>
    public bool IsGmSpawned { get; set; }

    /// <summary>
    ///     /spawn custom battle: MonsterConfig IDs per wave. When set, these waves replace the stage's waves.
    /// </summary>
    public List<List<int>>? CustomBattleWaves { get; set; }

    /// <summary>/spawn HP override applied to every monster of the battle this monster starts (0 = unchanged).</summary>
    public uint CustomBattleHp { get; set; }

    public override int EntityId { get; set; } = 0;
    public override int GroupId { get; set; } = groupId;

    public List<string> Modifiers { get; set; } = [];

    public async ValueTask AddModifier(string modifierName)
    {
        if (Modifiers.Contains(modifierName)) return;

        GameData.AdventureModifierData.TryGetValue(modifierName, out var modifier);
        GameData.AdventureAbilityConfigListData.TryGetValue(MonsterData.ID, out var ability);
        if (modifier == null || ability == null) return;

        await Scene.Player.TaskManager!.AbilityLevelTask.TriggerTasks(ability, modifier.OnCreate, this, [],
            new SceneCastSkillCsReq());

        Modifiers.Add(modifierName);
    }

    public async ValueTask RemoveModifier(string modifierName)
    {
        if (!Modifiers.Contains(modifierName)) return;

        GameData.AdventureModifierData.TryGetValue(modifierName, out var modifier);
        GameData.AdventureAbilityConfigListData.TryGetValue(MonsterData.ID, out var ability);
        if (modifier == null || ability == null) return;

        await Scene.Player.TaskManager!.AbilityLevelTask.TriggerTasks(ability, modifier.OnDestroy, this, [],
            new SceneCastSkillCsReq());

        Modifiers.Remove(modifierName);
    }

    public override async ValueTask AddBuff(SceneBuff buff)
    {
        if (!GameData.MazeBuffData.TryGetValue(buff.BuffId * 10 + buff.BuffLevel, out var buffExcel)) return;

        await AddModifier(buffExcel.ModifierName);
        var oldBuff = BuffList.Find(x => x.BuffId == buff.BuffId);
        if (oldBuff != null) BuffList.Remove(oldBuff);
        BuffList.Add(buff);
        await Scene.Player.SendPacket(new PacketSyncEntityBuffChangeListScNotify(this, buff));
    }

    public override async ValueTask ApplyBuff(BattleInstance instance)
    {
        if (TempBuff != null)
        {
            instance.Buffs.Add(new MazeBuff(TempBuff));
            TempBuff = null;
        }

        if (BuffList.Count == 0) return;

        foreach (var buff in BuffList)
        {
            if (buff.IsExpired()) continue;
            instance.Buffs.Add(new MazeBuff(buff));
        }

        await Scene.Player.SendPacket(new PacketSyncEntityBuffChangeListScNotify(this, BuffList));

        BuffList.Clear();
    }

    public override SceneEntityInfo ToProto()
    {
        var proto = new SceneEntityInfo
        {
            EntityId = (uint)EntityId,
            GroupId = (uint)GroupId,
            InstId = (uint)InstId,
            Motion = new MotionInfo
            {
                Pos = Position.ToProto(),
                Rot = Rotation.ToProto()
            },
            NpcMonster = new SceneNpcMonsterInfo
            {
                EventId = (uint)EventId,
                MonsterId = (uint)MonsterData.ID,
                WorldLevel = (uint)Scene.Player.Data.WorldLevel
            }
        };

        if (RogueMonsterId > 0)
            proto.NpcMonster.ExtraInfo = new NpcMonsterExtraInfo
            {
                RogueGameInfo = new NpcMonsterRogueInfo
                {
                    RogueMonsterId = (uint)RogueMonsterId,
                    Level = (uint)CustomLevel,
                    HardLevelGroup = (uint)HardLevelGroup,
                    DPCNDADDCAJ = (JNBOIFCNBCH)RogueMonsterKind
                }
            };

        return proto;
    }

    public async ValueTask RemoveBuff(int buffId)
    {
        if (!GameData.MazeBuffData.TryGetValue(buffId * 10 + 1, out var buffExcel)) return;

        var buff = BuffList.Find(x => x.BuffId == buffId);
        if (buff == null) return;

        BuffList.Remove(buff);
        await Scene.Player.SendPacket(new PacketSyncEntityBuffChangeListScNotify(this, [buff]));

        await RemoveModifier(buffExcel.ModifierName);
    }

    public int GetStageId()
    {
        if (CustomStageId > 0) return CustomStageId;
        return Info.EventID;
    }

    /// <summary>Character EXP this kill pays the fighting lineup (MonsterDrop.AvatarExpReward); GM spawns pay none.</summary>
    public int GetAvatarExpReward()
    {
        if (IsGmSpawned) return 0;
        return GameData.MonsterDropData.GetValueOrDefault(MonsterData.ID * 10 + Scene.Player.Data.WorldLevel)
            ?.AvatarExpReward ?? 0;
    }

    public async ValueTask<List<ItemData>> Kill(bool sendPacket = true, bool removeFromScene = true,
        bool grantLoot = true)
    {
        // A joined battle and a direct kill can refer to the same entity. Claim its death before the first
        // asynchronous callback. An active farm source stays alive for the next paid battle.
        lock (_killLock)
        {
            if (!IsAlive) return [];
            if (removeFromScene) IsAlive = false;
        }

        // Some story NPCs have no MonsterDrop entry at any world level. Their defeat still drives the level.
        // The rocket board drops its own ammunition and cannot also farm ordinary battle loot.
        var dropItems = grantLoot
            ? GameData.MonsterDropData.GetValueOrDefault(MonsterData.ID * 10 + Scene.Player.Data.WorldLevel)
                ?.CalculateDrop() ?? []
            : [];
        if (dropItems.Count > 0) await Scene.Player.InventoryManager!.AddItems(dropItems, sendPacket);
        if (!removeFromScene) return dropItems;

        // A GM copy borrows a real monster's group and instance. Only the authored monster owns those effects.
        if (!IsGmSpawned)
        {
            if (Scene.FloorInfo?.Groups.TryGetValue(GroupId, out var group) == true)
            {
                // Completing a kill objective can reload the group immediately.
                Scene.NoteMonsterDefeated(group, InstId);
                await Scene.UnlockTreasureOnMonsterDie(group);
                if (Scene.FloorId == 44305001 && GroupId == 12)
                    await Scene.OnFilmingMonsterDefeated(this);
            }

            if (Scene.Player.MissionManager is { } missions)
                await missions.OnMonsterDefeated(this);
        }

        if (Scene.Entities.GetValueOrDefault(EntityId) == this)
            await Scene.RemoveEntity(this);
        return dropItems;
    }
}
