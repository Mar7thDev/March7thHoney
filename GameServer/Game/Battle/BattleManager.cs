using March7thHoney.GameServer.Game.Activity.AetherDivide;
using March7thHoney.Data;
using March7thHoney.Data.Excel;
using March7thHoney.Database;
using March7thHoney.Database.Avatar;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Item;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Friend;
using March7thHoney.GameServer.Game.GridFight;
using March7thHoney.GameServer.Game.LuaMod;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Scene;
using March7thHoney.GameServer.Game.Scene.Entity;
using March7thHoney.GameServer.Server.Packet.Send.Battle;
using March7thHoney.GameServer.Server.Packet.Send.Lineup;
using March7thHoney.GameServer.Server.Packet.Send.Scene;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Battle;

public class BattleManager(PlayerInstance player) : BasePlayerManager(player)
{
    /// <summary>Lets every game mode that can own a battle adjust it before it is sent to the client.</summary>
    private void NotifyBattleStart(BattleInstance battleInstance)
    {
        Player.ChallengeManager!.ChallengeInstance?.OnBattleStart(battleInstance);
        Player.RogueManager?.OnBattleStart(battleInstance);
        Player.RogueTournManager?.OnBattleStart(battleInstance);
        Player.RogueMagicManager?.OnBattleStart(battleInstance);
        Player.ChessRogueManager?.OnBattleStart(battleInstance);
        Player.QuestManager!.OnBattleStart(battleInstance);
    }

    /// <summary>A fight a Lua mod asked for; the stage request for its event consumes it.</summary>
    public LuaFight? PendingLuaFight { get; set; }

    public StageConfigExcel? NextBattleStageConfig { get; set; }
    public List<int> NextBattleMonsterIds { get; set; } = [];

    public async ValueTask<BattleInstance?> StartBattle(BaseGameEntity attackEntity,
        List<BaseGameEntity> targetEntityList,
        bool isSkill)
    {
        if (Player.BattleInstance != null) return Player.BattleInstance;
        var targetList = new List<EntityMonster>();
        var avatarList = new List<AvatarSceneInfo>();
        var propList = new List<EntityProp>();
        Player.SceneInstance!.AvatarInfo.TryGetValue(attackEntity.EntityId, out var castAvatar);

        if (castAvatar != null)
        {
            foreach (var entity in targetEntityList)
                switch (entity)
                {
                    case EntityMonster monster:
                        targetList.Add(monster);
                        break;
                    case EntityProp prop:
                        propList.Add(prop);
                        break;
                }
        }
        else
        {
            var isAmbushed =
                targetEntityList.Any(entity => Player.SceneInstance!.AvatarInfo.ContainsKey(entity.EntityId));

            if (!isAmbushed) return null;

            var monsterEntity = Player.SceneInstance!.Entities[attackEntity.EntityId];
            if (monsterEntity is EntityMonster monster) targetList.Add(monster);
        }

        if (targetList.Count == 0 && propList.Count == 0) return null;

        foreach (var prop in propList)
        {
            await Player.SceneInstance!.RemoveEntity(prop);
            if (prop.Excel.IsMpRecover)
            {
                await Player.LineupManager!.GainMp(2, true, SyncLineupReason.SyncReasonMpAddPropHit);
            }
            else if (prop.Excel.IsHpRecover)
            {
                Player.LineupManager!.GetCurLineup()!.Heal(GameConstants.PROP_HP_RECOVER, false);
                await Player.SendPacket(new PacketSyncLineupNotify(Player.LineupManager!.GetCurLineup()!));
            }
            else if (prop.PropInfo.Name == "SpeedDestruct")
            {
                var avatar = Player.SceneInstance!.AvatarInfo.Values.ToList().RandomElement();
                await avatar.AddBuff(new SceneBuff(SceneCompatRules.SpeedDestructBuffId, 1, -1,
                    SceneCompatRules.SpeedDestructBuffDurationSec));
            }
            else
            {
                await Player.InventoryManager!.HandlePlaneEvent(prop.PropInfo.EventID);
            }

        }

        if (targetList.Count > 0)
        {
            // Aether Spirits have their own team and result protocol. An ordinary attack must
            // never consume one of the limited capture targets as an overworld kill.
            if (Player.SceneInstance.Excel.PlaneType == March7thHoney.Enums.Scene.PlaneTypeEnum.AetherDivide) return null;
            var triggerBattle = targetList.Any(target => target.IsAlive);

            if (!triggerBattle) return null;

            BattleInstance battleInstance =
                new(Player, Player.LineupManager!.GetCurLineup()!, targetList.Where(x => x.IsAlive).ToList())
                {
                    WorldLevel = Player.Data.WorldLevel
                };

            if (NextBattleStageConfig != null)
            {
                battleInstance =
                    new BattleInstance(Player, Player.LineupManager!.GetCurLineup()!, [NextBattleStageConfig])
                    {
                        WorldLevel = Player.Data.WorldLevel
                    };
                NextBattleStageConfig = null;
            }

            avatarList.AddRange(Player.LineupManager!.GetCurLineup()!.BaseAvatars!
                .Select(item =>
                    Player.SceneInstance!.AvatarInfo.Values.FirstOrDefault(x =>
                        x.AvatarInfo.BaseAvatarId == item.BaseAvatarId))
                .OfType<AvatarSceneInfo>());

            MazeBuff? mazeBuff = null;
            if (castAvatar != null)
            {
                var index = battleInstance.Lineup.BaseAvatars!.FindIndex(x =>
                    x.BaseAvatarId == castAvatar.AvatarInfo.BaseAvatarId);
                GameData.AvatarConfigData.TryGetValue(castAvatar.AvatarInfo.AvatarId, out var avatarExcel);
                if (avatarExcel != null)
                {
                    mazeBuff = new MazeBuff((int)avatarExcel.DamageType, 1, index);
                    mazeBuff.DynamicValues.Add("SkillIndex", isSkill ? 2 : 1);
                    battleInstance.OpenedOnWeakness =
                        HitsWeakness(avatarExcel.DamageType.ToString(), battleInstance.Stages);
                }
            }
            else
            {
                mazeBuff = new MazeBuff(GameConstants.AMBUSH_BUFF_ID, 1, -1)
                {
                    WaveFlag = 1
                };
            }

            if (mazeBuff != null && mazeBuff.BuffID != 0) // avoid adding a buff with ID 0
                battleInstance.Buffs.Add(mazeBuff);

            battleInstance.AvatarInfo = avatarList;

            var gmSpawnLevel = ApplyGmSpawnLoadout(battleInstance, targetList.Where(x => x.IsAlive));

            if (Player.SceneInstance.GameModeType == March7thHoney.Enums.Scene.GameModeTypeEnum.RelicRogue &&
                Player.RogueTournManager?.BindPlanarBattle(battleInstance) != true) return null;
            // call battle start
            NotifyBattleStart(battleInstance);

            // A mode's own level override (challenge/rogue) always wins over the /spawn lvN request.
            if (gmSpawnLevel > 0 && battleInstance.CustomLevel == 0) battleInstance.CustomLevel = gmSpawnLevel;
            await LuaModEngine.OnBattleStartAsync(Player, battleInstance);

            Player.BattleInstance = battleInstance;


            return battleInstance;
        }

        return null;
    }

    /// <summary>
    ///     Copies the /spawn custom battle carried by GM-spawned monsters onto the battle. A battle is one
    ///     encounter, so the first monster that sets a field supplies it for the whole fight.
    /// </summary>
    /// <returns>The requested battle level, applied by the caller only when no mode set its own.</returns>
    private static int ApplyGmSpawnLoadout(BattleInstance battle, IEnumerable<EntityMonster> monsters)
    {
        var level = 0;
        foreach (var monster in monsters)
        {
            if (!monster.IsGmSpawned) continue;

            if (battle.CustomWaves is not { Count: > 0 } && monster.CustomBattleWaves is { Count: > 0 } waves)
                battle.CustomWaves = waves.Select(wave => wave.ToList()).ToList();
            if (battle.CustomHp == 0 && monster.CustomBattleHp > 0) battle.CustomHp = monster.CustomBattleHp;
            if (level == 0 && monster.CustomLevel > 0) level = monster.CustomLevel;
        }

        return level;
    }

    public async ValueTask StartStage(int eventId)
    {
        if (Player.BattleInstance != null)
        {
            await Player.SendPacket(new PacketSceneEnterStageScRsp(Player.BattleInstance));
            return;
        }

        // Taken before anything can refuse the stage: a request left behind would turn a later battle of the same
        // event into the mod's fight.
        var luaFight = PendingLuaFight is { IsExpired: false } pending && pending.EventId == eventId ? pending : null;
        PendingLuaFight = null;
        if (luaFight != null && !LuaModEngine.CanFightHere(Player))
        {
            await Player.SendPacket(new PacketSceneEnterStageScRsp());
            return;
        }

        if (Player.SceneInstance?.Excel.PlaneType == March7thHoney.Enums.Scene.PlaneTypeEnum.AetherDivide &&
            eventId is >= 43103000 and <= 43103999)
        {
            await Player.SendPacket(new PacketSceneEnterStageScRsp());
            return;
        }
        if (Player.RogueTournManager is { CurrentPlanar: not null } ornaments)
        {
            var (rc, fight) = await ornaments.StartPlanarCombat(eventId, false);
            await Player.SendPacket(rc == Retcode.RetSucc && fight != null
                ? new PacketSceneEnterStageScRsp(fight) : new PacketSceneEnterStageScRsp());
            return;
        }

        // Fixed-level trials resolve the stage at world level 0. World-level-scaled story
        // trials (IsUseWorldLevel) keep the player's own world level.
        var resolveLevel = Player.LineupManager!.StageResolveWorldLevel();
        var stageConfig = ResolveStageForEvent(eventId, resolveLevel);
        if (stageConfig == null)
        {
            await Player.SendPacket(new PacketSceneEnterStageScRsp());
            return;
        }

        if (NextBattleStageConfig != null)
        {
            stageConfig = NextBattleStageConfig;
            NextBattleStageConfig = null;
        }

        BattleInstance battleInstance = new(Player, Player.LineupManager!.GetCurLineup()!, [stageConfig])
        {
            WorldLevel = Player.Data.WorldLevel,
            EventId = eventId
        };

        var avatarList = Player.LineupManager!.GetCurLineup()!.BaseAvatars!.Select(item =>
                Player.SceneInstance!.AvatarInfo.Values.FirstOrDefault(x => x.AvatarInfo.BaseAvatarId == item.BaseAvatarId))
            .OfType<AvatarSceneInfo>().ToList();

        battleInstance.AvatarInfo = avatarList;

        // call battle start
        NotifyBattleStart(battleInstance);
        if (luaFight != null) LuaModEngine.ApplyFight(Player, battleInstance, luaFight);
        await LuaModEngine.OnBattleStartAsync(Player, battleInstance);

        Player.BattleInstance = battleInstance;


        await Player.SendPacket(new PacketSceneEnterStageScRsp(battleInstance));
        Player.SceneInstance?.OnEnterStage();
    }

    /// <summary>
    ///     Stage for an event id passed to StartStage. The two direct StageConfig keys keep their priority:
    ///     PlaneEvent rows are keyed by EventID * 10 + WorldLevel, so an event id can equal the key of an
    ///     unrelated plane event, and looking that table up first would start the other event's stage.
    /// </summary>
    public static bool TryResolveStartStage(int eventId, int resolveLevel, out StageConfigExcel? stage)
    {
        if (GameData.StageConfigData.TryGetValue(eventId, out stage)) return true;
        if (GameData.StageConfigData.TryGetValue(eventId * 10 + resolveLevel, out stage)) return true;
        return TryResolveStageFromEvent(eventId, resolveLevel, out stage);
    }

    private StageConfigExcel? ResolveStageForEvent(int eventId, int resolveLevel)
    {
        if (TryResolveStartStage(eventId, resolveLevel, out var stageConfig) && stageConfig != null)
            return stageConfig;

        var floorInfo = Player.SceneInstance?.FloorInfo;
        var floorId = Player.SceneInstance?.FloorId ?? 0;
        if (floorInfo == null || Player.MissionManager == null) return null;

        foreach (var sub in Player.MissionManager.GetRunningSubMissionList())
        {
            if (sub.FinishType != MissionFinishTypeEnum.StageWin || sub.ParamInt1 <= 0) continue;
            if (sub.LevelFloorID != 0 && sub.LevelFloorID != floorId) continue;
            if (sub.GroupIDList == null || !sub.GroupIDList.Any(gid =>
                    floorInfo.Groups.TryGetValue(gid, out var g) && g.RelatedBattleId.Contains(eventId)))
                continue;

            if (TryResolveStartStage(sub.ParamInt1, resolveLevel, out stageConfig) && stageConfig != null)
                return stageConfig;
        }

        return null;
    }

    /// <summary>
    ///     Number of attempts a cocoon or Stagnant Shadow request asks for. The 4.8+ client sends it in HECCOBFBJFI and
    ///     leaves wave at 0; older ones send it as wave.
    /// </summary>
    public static int RequestedRuns(uint wave, uint challengeCount) =>
        (int)Math.Clamp(wave > 0 ? wave : challengeCount, 1, int.MaxValue);

    public async ValueTask<BattleInstance?> StartCocoonStage(int cocoonId, int wave, int worldLevel)
    {
        if (Player.BattleInstance != null) return null;

        if (Player.CalyxOverrideManager?.IsActive == true)
            return await Player.CalyxOverrideManager.BuildOverrideBattle(cocoonId, wave, worldLevel);

        GameData.CocoonConfigData.TryGetValue(cocoonId * 100 + worldLevel, out var config);
        if (config == null) return null;

        wave = Math.Max(wave, 1);

        var maxWave = config.MaxChallengeCnt > 0 ? config.MaxChallengeCnt : config.MaxWave;
        if (config.StaminaCost <= 0 || wave > Player.Data.Stamina / config.StaminaCost ||
            config.StageIDList.Count == 0 || (maxWave > 0 && wave > maxWave)) return null;
        var cost = config.StaminaCost * wave;

        List<StageConfigExcel> stageConfigExcels = [];
        for (var i = 0; i < wave; i++)
        {
            var stageId = config.StageIDList.RandomElement();
            GameData.StageConfigData.TryGetValue(stageId, out var stageConfig);
            if (stageConfig == null) continue;

            stageConfigExcels.Add(stageConfig);
        }

        if (stageConfigExcels.Count != wave) return null;

        BattleInstance battleInstance = new(Player, Player.LineupManager!.GetCurLineup()!, stageConfigExcels)
        {
            StaminaCost = cost,
            WorldLevel = config.WorldLevel,
            CocoonWave = wave,
            CocoonId = cocoonId,
            MappingInfoId = config.MappingInfoID
        };

        if (NextBattleStageConfig != null)
        {
            battleInstance = new BattleInstance(Player, Player.LineupManager!.GetCurLineup()!, [NextBattleStageConfig])
            {
                WorldLevel = Player.Data.WorldLevel
            };
            NextBattleStageConfig = null;
        }

        var avatarList = Player.LineupManager!.GetCurLineup()!.BaseAvatars!.Select(item =>
                Player.SceneInstance!.AvatarInfo.Values.FirstOrDefault(x => x.AvatarInfo.BaseAvatarId == item.BaseAvatarId))
            .OfType<AvatarSceneInfo>().ToList();

        battleInstance.AvatarInfo = avatarList;

        Player.BattleInstance = battleInstance;
        Player.QuestManager!.OnBattleStart(battleInstance);
        await LuaModEngine.OnBattleStartAsync(Player, battleInstance);
        return battleInstance;
    }

    /// <param name="sourceEntityId">The shadow activated on the map, or 0 for a fight started from the guide.</param>
    public async ValueTask<BattleInstance?> StartFarmElementStage(FarmElementConfigExcel config, int challengeCount = 1,
        int sourceEntityId = 0)
    {
        if (Player.BattleInstance != null) return null;

        var runs = Math.Max(challengeCount, 1);
        if (config.StaminaCost <= 0 || runs > Player.Data.Stamina / config.StaminaCost ||
            config.MaxChallengeCnt > 0 && runs > config.MaxChallengeCnt) return null;

        GameData.StageConfigData.TryGetValue(config.StageID, out var stageConfig);
        if (stageConfig == null) return null;

        BattleInstance battleInstance = new(Player, Player.LineupManager!.GetCurLineup()!, [stageConfig])
        {
            StaminaCost = config.StaminaCost * runs,
            WorldLevel = config.WorldLevel,
            CocoonWave = runs,
            FarmSourceEntityId = sourceEntityId,
            MappingInfoId = config.MappingInfoID
        };

        var avatarList = Player.LineupManager!.GetCurLineup()!.BaseAvatars!.Select(item =>
                Player.SceneInstance!.AvatarInfo.Values.FirstOrDefault(x => x.AvatarInfo.BaseAvatarId == item.BaseAvatarId))
            .OfType<AvatarSceneInfo>().ToList();

        battleInstance.AvatarInfo = avatarList;

        Player.BattleInstance = battleInstance;
        Player.QuestManager!.OnBattleStart(battleInstance);
        await LuaModEngine.OnBattleStartAsync(Player, battleInstance);
        return battleInstance;
    }

    public (Retcode, BattleInstance?) StartBattleCollege(int collegeId)
    {
        if (Player.BattleInstance != null) return (Retcode.RetInBattleNow, null);

        GameData.BattleCollegeConfigData.TryGetValue(collegeId, out var config);
        if (config == null) return (Retcode.RetFail, null);

        var stageId = config.StageID;

        GameData.StageConfigData.TryGetValue(stageId, out var stageConfig);
        if (stageConfig == null) return (Retcode.RetStageConfigNotExist, null);

        BattleInstance battleInstance = new(Player, Player.LineupManager!.GetCurLineup()!, [stageConfig])
        {
            WorldLevel = Player.Data.WorldLevel,
            CollegeConfigExcel = config,
            AvatarInfo = []
        };

        // call battle start
        Player.ChallengeManager!.ChallengeInstance?.OnBattleStart(battleInstance);
        Player.RogueTournManager?.OnBattleStart(battleInstance);
        Player.QuestManager!.OnBattleStart(battleInstance);

        Player.BattleInstance = battleInstance;

        return (Retcode.RetSucc, battleInstance);
    }

    /// <summary>Whether any enemy of the battle's opening waves is weak to the element.</summary>
    public static bool HitsWeakness(string element, IEnumerable<StageConfigExcel> stages) =>
        stages.Where(stage => stage.MonsterList.Count > 0)
            .Select(stage => stage.MonsterList[0])
            .SelectMany(wave => new[] { wave.Monster0, wave.Monster1, wave.Monster2, wave.Monster3, wave.Monster4 })
            .Any(id => GameData.MonsterConfigData.TryGetValue(id, out var monster) &&
                       monster.StanceWeakList?.Contains(element) == true);

    public async ValueTask EndBattle(PVEBattleResultCsReq req)
    {

        if (Player.GetComponentOrDefault<AetherDivideManager>() is { Encounter: not null } aether)
        {
            await aether.Settle(req);
            return;
        }
        var battle = Player.BattleInstance;
        // Some clients omit one or both IDs. A supplied id must match the active activity or story
        // battle before any drop, roster change or mission completion can occur.
        var checkIdentity = battle != null && (battle.ActivityLineupOverride != null ||
            battle.ActivityResultValidator != null || Player.MissionManager?.HasPendingStoryBattle(battle) == true);
        if (battle == null || checkIdentity &&
            (req.BattleId != 0 && req.BattleId != battle.BattleId ||
             req.StageId != 0 && req.StageId != battle.StageId ||
             battle.ActivityResultValidator?.Invoke(req) == false))
        {
            await Player.SendPacket(new PacketPVEBattleResultScRsp());
            return;
        }

        if (checkIdentity)
        {
            if (req.BattleId == 0) req.BattleId = (uint)battle.BattleId;
            if (req.StageId == 0) req.StageId = (uint)battle.StageId;
            req.Stt ??= new BattleStatistics();
        }
        if (battle.Planar != null)
        {
            var result = Player.RogueTournManager is { } manager
                ? await manager.FinishPlanar(battle, req) : Retcode.RetRogueStatusNotMatch;
            if (result != Retcode.RetSucc)
            {
                await Player.SendPacket(new PacketPVEBattleResultScRsp(result));
                return;
            }
        }
        battle.BattleEndStatus = req.EndStatus;
        await LuaModEngine.OnBattleEndAsync(Player, battle, req);
        var updateStatus = true;
        var teleportToAnchor = false;
        var isActiveFarmBattle = false;
        var minimumHp = 0;
        var dropItems = new List<ItemData>();
        // An extraction keeps its boss for retries and already committed its transaction above.
        if (battle.GridFightContext != null || battle.HasActivityLineup || battle.Planar != null)
            updateStatus = false;
        else switch (req.EndStatus)
        {
            case BattleEndStatus.BattleEndWin:
                RecordArchiveMonsters(battle);
                // A shadow fought from the guide is not the one standing on the map: that one must neither disappear
                // nor pay its own drop. Fighting on from the map only concerns the shadow the player activated.
                if (battle.EntityMonsters.Count == 0 && battle.FarmSourceEntityId != 0)
                    battle.EntityMonsters = ResolveSceneMonstersByStageId(battle.StageId)
                        .Where(monster => battle.FarmSourceEntityId is not { } source || monster.EntityId == source)
                        .ToList();

                // Drops
                var farmEntityId = (int)Player.ActiveFarmElementEntityId;
                isActiveFarmBattle = farmEntityId != 0 &&
                                     battle.EntityMonsters.Any(monster => monster.EntityId == farmEntityId);
                var avatarExpReward = 0;
                foreach (var monster in battle.EntityMonsters)
                {
                    // A Divergent Universe room pays the run currency, never the open-world drop table.
                    if (battle.IsTournRogue)
                    {
                        await Player.SceneInstance!.RemoveEntity(monster);
                        continue;
                    }

                    avatarExpReward += monster.GetAvatarExpReward();
                    var keepInScene = farmEntityId != 0 && monster.EntityId == farmEntityId;
                    dropItems.AddRange(await monster.Kill(false, removeFromScene: !keepInScene));
                }
                // Open-world kills pay character EXP (MonsterDrop.AvatarExpReward) to every fighting avatar.
                if (avatarExpReward > 0 && battle.Lineup.BaseAvatars is { Count: > 0 } lineupAvatars)
                    await Player.AvatarManager!.AddAvatarExp(avatarExpReward,
                        lineupAvatars.Select(avatar => avatar.BaseAvatarId));
                // Spend stamina
                if (battle.StaminaCost > 0) await Player.SpendStamina(battle.StaminaCost);
                break;
            case BattleEndStatus.BattleEndLose:
                // Set avatar hp to 20% if the player's party is downed
                minimumHp = GameConstants.REVIVE_HP;
                teleportToAnchor = true;
                break;
            default:
                teleportToAnchor = true;
                if (battle.CocoonWave > 0) teleportToAnchor = false;
                updateStatus = false;
                break;
        }

        if (battle.CalyxOverride?.HasLineupOverride == true || battle.HasActivityLineup)
            updateStatus = false;

        if (updateStatus)
        {
            var lineup = Player.LineupManager!.GetCurLineup()!;
            // Update battle status
            foreach (var avatar in req.Stt.BattleAvatarList)
            {
                BaseAvatarInfo? avatarInstance = Player.AvatarManager!.GetFormalAvatar((int)avatar.Id);
                var prop = avatar.AvatarStatus;
                var curHp = (int)Math.Max(Math.Round(prop.LeftHp / prop.MaxHp * GameConstants.FULL_HP), minimumHp);
                // The client reports energy units (e.g. 45 of 120); stored SP is a 0..10000 ratio.
                avatarInstance ??= Player.AvatarManager.GetTrialAvatar((int)avatar.Id);
                if (avatarInstance == null) continue;
                var curSp = GameData.AvatarEnergy.FromBattleResult(avatarInstance.AvatarId, prop.LeftSp, prop.MaxSp);
                avatarInstance.SetCurHp(curHp, lineup.LineupType != 0);
                avatarInstance.SetCurSp(curSp, lineup.LineupType != 0);
            }

            if (!lineup.IsExtraLineup()) await RepointDeadLeader(lineup);
            await Player.SendPacket(new PacketSyncLineupNotify(lineup));
        }

        if (teleportToAnchor)
        {
            var anchorProp = Player.SceneInstance?.GetNearestSpring(long.MaxValue);
            if (anchorProp != null)
            {
                var anchor = Player.SceneInstance?.FloorInfo?.GetAnchorInfo(
                    anchorProp.PropInfo.AnchorGroupID,
                    anchorProp.PropInfo.AnchorID
                );
                if (anchor != null && Player.SceneInstance is { FloorInfo: { } floor } scene)
                    await Player.MoveTo(SceneInstance.PlaceAnchor(Player, scene.PlaneId, floor, anchor).Position);
            }
        }
        else if (isActiveFarmBattle && Player.FarmElementReturnPos != null)
        {
            await Player.MoveTo(Player.FarmElementReturnPos, Player.FarmElementReturnRot ?? Player.Data.Rot!);
        }

        // call battle end
        if (battle.Planar == null) battle.MonsterDropItems = dropItems;
        battle.BattleResult = req;

        Player.BattleInstance = null;

        if (battle.GridFightContext != null && Player.GridFightManager != null)
        {
            await Player.GridFightManager.EndBattle(battle, req);
            Player.GridFightManager.Persist();
        }

        // A fight made only of /spawn monsters reuses real group/instance/stage IDs; it must not finish missions.
        if (!battle.IsGmSpawnedEncounter)
            battle.OnBattleEnd += Player.MissionManager!.OnBattleFinish;
        // Support reward: a won Calyx, Stagnant Shadow or raid stage credits the support's owner.
        if (!battle.IsGmSpawnedEncounter && req.EndStatus == BattleEndStatus.BattleEndWin &&
            battle.GridFightContext == null &&
            (battle.CocoonId != 0 || battle.MappingInfoId > 0 || battle.Planar != null || Player.RaidManager?.Data.CurRaidId > 0))
            await AssistRewardService.CreditBattle(Player, req,
                battle.Lineup.BaseAvatars?.Where(slot => slot.AssistUid != 0).Select(slot => slot.AssistUid) ?? []);
        if (!battle.IsGmSpawnedEncounter && req.EndStatus == BattleEndStatus.BattleEndWin &&
            req.Stt.BattleAvatarList.Any(avatar =>
                avatar.AvatarType is AvatarType.AvatarAssistType or AvatarType.AvatarReturnAssistType))
            await Player.MissionManager!.TriggerCountEvent(MissionFinishTypeEnum.WinBattleWithAssistAvatarCnt);
        if (!battle.IsGmSpawnedEncounter && battle.OpenedOnWeakness &&
            req.EndStatus == BattleEndStatus.BattleEndWin)
            await Player.MissionManager!.TriggerCountEvent(MissionFinishTypeEnum.ExcellentEnterBattleAndWin);
        await battle.TriggerOnBattleEnd();

        // Only a won trial battle clears the trial. The clear notifies and the return scene go out before the
        // battle result, matching the official order.
        var trialActivity = Player.ActivityManager!.TrialActivityInstance;
        if (req.EndStatus == BattleEndStatus.BattleEndWin && battle.IsTrialActivityBattle &&
            trialActivity is { Data.CurTrialStageId: not 0 })
            await trialActivity.FinishActivity();

        var dropItemList = await battle.GetDropItemListAsync();
        await Player.SendPacket(new PacketPVEBattleResultScRsp(req, Player, battle, dropItemList));
    }

    private List<EntityMonster> ResolveSceneMonstersByStageId(int stageId)
    {
        if (stageId == 0 || Player.SceneInstance == null) return [];

        var monsters = new List<EntityMonster>();
        foreach (var monster in Player.SceneInstance.Entities.Values.OfType<EntityMonster>())
        {
            if (!monster.IsAlive) continue;
            if (!TryResolveStageFromEvent(monster.GetStageId(), Player.Data.WorldLevel, out var stage) || stage == null)
                continue;
            if (stage.StageID == stageId) monsters.Add(monster);
        }

        if (monsters.Count > 0) return monsters;

        foreach (var monster in Player.SceneInstance.Entities.Values.OfType<EntityMonster>())
        {
            if (!monster.IsAlive) continue;
            if (!TryResolveStageFromEvent(monster.Info.EventID, Player.Data.WorldLevel, out var stage) || stage == null)
                continue;
            if (stage.StageID == stageId) monsters.Add(monster);
        }

        return monsters;
    }

    private static bool TryResolveStageFromEvent(int eventId, int worldLevel, out StageConfigExcel? stage)
    {
        stage = null;
        if (eventId <= 0) return false;

        if (GameData.PlaneEventData.TryGetValue(eventId * 10 + worldLevel, out var exactPlaneEvent) &&
            GameData.StageConfigData.TryGetValue(exactPlaneEvent.StageID, out stage))
            return true;

        if (GameData.PlaneEventData.TryGetValue(eventId, out var directPlaneEvent) &&
            GameData.StageConfigData.TryGetValue(directPlaneEvent.StageID, out stage))
            return true;

        if (GameData.StageConfigData.TryGetValue(eventId * 10 + worldLevel, out stage))
            return true;

        if (GameData.StageConfigData.TryGetValue(eventId, out stage))
            return true;

        stage = null;
        return false;
    }
    /// <summary>
    ///     A leader who fell in the fight hands the lead to the first living member, as the official server
    ///     does before the lineup sync. Otherwise the overworld keeps a downed leader.
    /// </summary>
    private async ValueTask RepointDeadLeader(Database.Lineup.LineupInfo lineup)
    {
        var avatars = lineup.BaseAvatars ?? [];
        bool Alive(int baseAvatarId) =>
            (Player.AvatarManager!.GetFormalAvatar(baseAvatarId) as BaseAvatarInfo ??
             Player.AvatarManager.GetTrialAvatar(baseAvatarId))?.GetCurHp(false) > 0;

        if (avatars.Count == 0 || Alive(lineup.LeaderAvatarId)) return;
        var next = avatars.FirstOrDefault(slot => Alive(slot.BaseAvatarId));
        if (next == null || next.BaseAvatarId == lineup.LeaderAvatarId) return;

        lineup.LeaderAvatarId = next.BaseAvatarId;
        if (Player.SceneInstance != null)
        {
            await Player.SceneInstance.SyncLineup(true);
            await Player.SceneInstance.OnChangeLeader(next.BaseAvatarId);
        }

        await Player.MissionManager!.HandleFinishType(MissionFinishTypeEnum.TeamLeaderChange);
    }

    /// <summary>Adds the monsters of a won battle's stage waves to the account's Data Bank.</summary>
    private void RecordArchiveMonsters(BattleInstance battle)
    {
        var known = Player.PlayerUnlockData?.ArchiveMonsters;
        if (known == null) return;
        var added = false;
        foreach (var wave in battle.Stages.SelectMany(stage => stage.MonsterList))
        foreach (var monsterId in new[] { wave.Monster0, wave.Monster1, wave.Monster2, wave.Monster3, wave.Monster4 })
            if (monsterId != 0 && !known.Contains(monsterId))
            {
                known.Add(monsterId);
                added = true;
            }

        if (added) DatabaseHelper.MarkDirty(Player.Uid);
    }
}
