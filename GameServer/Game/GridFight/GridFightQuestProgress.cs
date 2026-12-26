using March7thHoney.Data;
using March7thHoney.Data.Excel;
using March7thHoney.Database;
using March7thHoney.Database.GridFight;
using March7thHoney.Enums.GridFight;
using March7thHoney.Enums.Mission;
using March7thHoney.Enums.Quest;
using March7thHoney.Proto;
using March7thHoney.Util;
using Finish = March7thHoney.Enums.Mission.MissionFinishTypeEnum;

namespace March7thHoney.GameServer.Game.GridFight;

public sealed partial class GridFightManager
{
    // CycleQuest modules 7100101 and 7110001 own the seasonal rows. The shared guide in 7100001
    // stays available in either season. The cache stores the quests but not the CycleQuest table.
    private static bool InQuestSeason(int questId, uint season) => questId switch
    {
        >= 7300101 and <= 7300267 or >= 7301301 and <= 7301306 or >= 7301401 and <= 7301406
            or >= 7303001 and <= 7303009 or 7303209 => season == 1,
        >= 7300041 and <= 7300049 or >= 7300301 and <= 7300369 or >= 7301307 and <= 7301312
            or >= 7301407 and <= 7301412 or >= 7301601 and <= 7301706 or >= 7303010 and <= 7303018
            or 7303218 or >= 7310101 and <= 7310160 => season == 2,
        _ => true
    };

    // The first 4.8.51 caches stored Unknown for these FinishWay rows. Resolve only the authored IDs,
    // without replacing an explicit type or modifying the shared resource tables.
    private static Finish FinishOf(FinishWayExcel row) => row.FinishType != Finish.Unknown
        ? row.FinishType
        : row.ID switch
        {
            7310146 => Finish.GridFightSettleActiveTraitOrSubTraitList,
            7310153 => Finish.GridFightCraftHunterEquipCnt,
            7310156 => Finish.GridFightSettleAllSpotLightRolesWithRarity,
            7310157 => Finish.GridFightSettleSelectSpotLightCnt,
            7310158 => Finish.GridFightSettleRoleCntWithSameEquip,
            7300150 or 7300151 => Finish.GridFightSettleAllRoleRarity,
            7300152 => Finish.GridFightSettleAugmentCnt,
            7300144 or 7300145 or 7300161 or 7300162 or 7300177 or 7300178 or 7300179
                or 7310147 or 7310148 or 7310149 => Finish.GridFightSettleTraitList,
            7300365 or 7300366 or 7300367 or 7310128 => Finish.GridFightSettleRoleCntWithTraitAndStar,
            _ => Finish.Unknown
        };

    // Snapshot objectives use their absolute value. The quest manager preserves higher progress,
    // finishes accepted quests, unlocks their successors and owns the actual reward claims.
    private async ValueTask ApplyGoals(Func<Finish, FinishWayExcel, int> value)
    {
        if (!ConfigManager.Config.ServerOption.EnableQuest || Player.QuestManager is not { } quests) return;
        var season = Catalog.CurrentSeason;
        var changed = false;
        foreach (var quest in GameData.QuestDataData.Values)
        {
            var id = quest.QuestID;
            if (id is not (>= 7300001 and <= 7310160 or >= 6071313 and <= 6071317) ||
                !InQuestSeason(id, season) || !GameData.FinishWayData.TryGetValue(quest.FinishWayID, out var row) ||
                row.Progress < 1) continue;
            var progress = value(FinishOf(row), row);
            if (progress <= 0 || quests.GetQuestStatus(id) != QuestStatus.QuestDoing ||
                quests.GetQuestProgress(id) >= progress) continue;
            await quests.UpdateQuestProgress(id, Math.Min(row.Progress, progress));
            changed = true;
        }
        if (changed) await quests.SyncQuest();
    }

    private uint LastTutorialStage(uint season) => season is 1 or 2
        ? Catalog.CompletedTutorialStages.Max(stage => stage.DivisionId) : 0;

    /// <summary>
    ///     Reconciles the guide's backtrackable checkpoint with the completed stages already published by
    ///     this server. Request field 15 has no confirmed meaning and cannot select a mission or a reward.
    /// </summary>
    internal async ValueTask SyncTutorialMission()
    {
        if (Player.MissionManager is not { Enabled: true } missions || Player.SceneInstance?.FloorId != 20322001)
            return;
        foreach (var step in missions.GetRunningSubMissionList())
        {
            // These are the exact Season/Stage pairs in MissionInfo_8037100 and MissionInfo_8047206.
            // Older snapshots stored Unknown for 470017. Never reinterpret an unrelated unknown condition.
            if (step.FinishType is not (Finish.GridFightFinishSeasonTutorial or Finish.Unknown) ||
                step.LevelFloorID != 20322001 || (step.ID, step.ParamInt1, step.ParamInt2) is not
                    ((803710003, 1, 1) or (803710005, 1, 2) or (804720602, 2, 1)) ||
                missions.GetMainMissionStatus(step.ID / 100) != MissionPhaseEnum.Accept) continue;
            var season = (uint)step.ParamInt1;
            var completed = LastTutorialStage(season);
            if (season > Catalog.CurrentSeason || completed < step.ParamInt2) continue;
            await missions.FinishSubMission(step.ID);
            if (missions.GetSubMissionStatus(step.ID) == MissionPhaseEnum.Finish)
                await Player.SendPacket(March7thHoney.Kcp.BasePacket.Create(
                    March7thHoney.Kcp.CmdIds.GridFightSyncTutorialProgressIdScNotify,
                    new GridFightSyncTutorialProgressIdScNotify { LJNGPCKPJLF = season, MPJPLKKJNGE = completed }));
            break;
        }
    }

    /// <summary>Reconcile exactly the tutorial milestones advertised by the permanent-info response.</summary>
    public async ValueTask SyncEntryQuests()
    {
        await SyncTutorialMission();
        if (Player.QuestManager == null || !ConfigManager.Config.ServerOption.EnableQuest) return;
        var stages = Catalog.CompletedTutorialStages.Select(stage => (int)stage.DivisionId).ToHashSet();
        // The chapter 2 opening in the advanced tutorial unlocks the guide, including the stage-finish
        // objective. Run the node pass first so that objective is already accepted in the stage pass.
        await ApplyGoals((type, row) => type == Finish.GridFightNodeRoundBegin &&
            stages.Contains(row.ParamInt1) && GameData.GridFightTutorialStageNodeData.Any(node =>
                node.DivisionID == row.ParamInt1 && node.ChapterID == row.ParamInt2 &&
                node.SectionID == row.ParamInt3) ? 1 : 0);
        await ApplyGoals((type, row) => type == Finish.GridFightDivisionStageFinish &&
            stages.Contains(row.ParamInt1) ? 1 : 0);
        if (SeasonProgress is { } progress) await SyncCollectionGoals(progress);
    }

    private GridFightSeasonProgress? SeasonProgress => _data?.ProgressBySeason?.GetValueOrDefault(Catalog.CurrentSeason);

    private static bool Reached(uint played, int required)
    {
        if (required == 0) return true;
        if (required < 0 || !GameData.GridFightDivisionInfoData.TryGetValue(played, out var actual) ||
            !GameData.GridFightDivisionInfoData.TryGetValue((uint)required, out var goal) ||
            actual.SeasonID != goal.SeasonID || goal.DivisionLevel == 0) return false;
        return actual.DivisionLevel > goal.DivisionLevel ||
               actual.DivisionLevel == goal.DivisionLevel && actual.Progress >= goal.Progress;
    }

    private ValueTask SyncCollectionGoals(GridFightSeasonProgress progress) =>
        ApplyGoals((type, row) => type switch
        {
            Finish.GridFightReachDivision when row.ParamInt1 > 0 && Reached(progress.ClearedDivisionId, row.ParamInt1) => 1,
            // GridFightHandBookType in the client. The lobby preview exposes the entire catalogue.
            Finish.GridFightHandBookCollect => row.ParamInt1 switch
            {
                3 => progress.Investments.Count,
                4 => progress.Portals.Count,
                7 => progress.SpotLights.Count,
                9 => progress.PetPalGroups.Count,
                _ => 0
            },
            Finish.GridFightEquipTrack when row.ParamInt1 == 0 => progress.TrackedRoles.Count,
            Finish.GridFightMergeDifferentRole when row.ParamInt1 == 2 => progress.MergedRoles.Count,
            Finish.GridFightDressDifferentEquip when row.ParamInt2 == (int)GridFightEquipCategoryEnum.Emblem =>
                progress.DressedEmblems.Count,
            Finish.GridFightDressRecommendEquip => progress.FullyEquippedRoles.Count,
            _ => 0
        });

    // Account-owned IDs live outside the run snapshot. Publish new lists rather than mutating a collection
    // while an asynchronous database save may be serializing the previous version.
    private static List<uint> Include(List<uint> existing, IEnumerable<uint> discovered)
    {
        List<uint>? updated = null;
        foreach (var id in discovered)
            if (id > 0 && !(updated ?? existing).Contains(id)) (updated ??= [.. existing]).Add(id);
        return updated ?? existing;
    }

    internal async ValueTask ObserveRun(GridFightSession session, bool victory = false,
        IReadOnlyList<GridFightRoleMergeStep>? merges = null)
    {
        if (_data == null || session.Season != Catalog.CurrentSeason) return;
        var old = SeasonProgress ?? new GridFightSeasonProgress();
        var investments = Include(old.Investments, session.ActiveInvestmentIds.Where(id => Catalog.AugmentPool.Contains(id)));
        var portals = Include(old.Portals, session.ActivePortalIds.Where(id =>
            GameData.GridFightPortalBuffData.GetValueOrDefault(id)?.IfInBook == true &&
            GridFightSeasonScope.IsPortalInSeason(id, session.Season)));
        var spots = Include(old.SpotLights, session.SpotLights.Where(spot => !spot.IsLoss &&
            GridFightSeasonTwoTables.SpotLights.Any(row => row.Id == spot.SpotLightId)).Select(spot => spot.SpotLightId));
        var groups = old.PetPalGroups;
        if (session.IsSeasonTwoRules && session.SelectedPortalId != 0 &&
            GameData.GridFightPetPalData.GetValueOrDefault(session.PetPalId)?.EffIDList.Contains(session.PetPalEffectId) == true)
            groups = Include(groups, [GridFightQuestTables.PetPalGroup(session.PetPalEffectId)]);
        var division = victory && Reached(session.DivisionId, (int)old.ClearedDivisionId)
            ? session.DivisionId : old.ClearedDivisionId;
        var tracked = Include(old.TrackedRoles, session.EquipmentTracks.Where(track =>
                track.TargetEquipmentIds.Count > 0 && GridFightSeasonScope.IsRoleInSeason(track.RoleId, session.Season))
            .Select(track => track.RoleId));
        var merged = merges == null ? old.MergedRoles : Include(old.MergedRoles,
            merges.Where(step => step.AddedRole.Star == 2).Select(step => step.AddedRole.RoleId));
        var emblems = old.DressedEmblems;
        var recommended = old.FullyEquippedRoles;
        foreach (var role in session.Roles)
        {
            if (role.EquippedEquipmentUniqueIds.Count == 0) continue;
            var items = session.GetEquippedEquipment(role).Select(item => item.EquipmentId).ToList();
            emblems = Include(emblems, items.Where(id => Category(id) == GridFightEquipCategoryEnum.Emblem));
            if (GameData.GridFightRoleRecommendEquipData.TryGetValue(role.RoleId, out var recommendations) &&
                recommendations.Any(row => MatchesSet(items, row.FirstRecommendEquipList) ||
                                           MatchesSet(items, row.SecondRecommendEquipList)))
                recommended = Include(recommended, [role.RoleId]);
        }
        if (old.Portals == portals && old.Investments == investments && old.SpotLights == spots &&
            old.PetPalGroups == groups && old.ClearedDivisionId == division && old.TrackedRoles == tracked &&
            old.DressedEmblems == emblems && old.FullyEquippedRoles == recommended && old.MergedRoles == merged) return;
        var current = new GridFightSeasonProgress
        {
            Portals = portals, Investments = investments, SpotLights = spots, PetPalGroups = groups,
            ClearedDivisionId = division, TrackedRoles = tracked, MergedRoles = merged,
            DressedEmblems = emblems, FullyEquippedRoles = recommended
        };
        _data.ProgressBySeason = new Dictionary<uint, GridFightSeasonProgress>(_data.ProgressBySeason ?? [])
        {
            [session.Season] = current
        };
        DatabaseHelper.MarkDirty(Player.Uid);
        await SyncCollectionGoals(current);
    }

    private static GridFightEquipCategoryEnum Category(uint id) =>
        GameData.GridFightEquipmentData.GetValueOrDefault(id)?.EquipCategory ?? GridFightEquipCategoryEnum.None;

    private static bool MatchesSet(List<uint> worn, List<uint> targets)
    {
        if (targets.Count == 0 || worn.Count < targets.Count) return false;
        var remaining = new List<uint>(worn);
        return targets.All(remaining.Remove);
    }

    internal ValueTask RecordCraft(GridFightEquipmentState? item)
    {
        if (item == null || Player.QuestManager is not { } quests) return ValueTask.CompletedTask;
        var category = (int)Category(item.EquipmentId);
        return ApplyGoals((type, row) => type == Finish.GridFightCraftEquip && category != 0 &&
            row.ParamInt1 == 0 && row.ParamInt2 == 0 &&
            (row.ParamInt3 == category || row.ParamIntList.Contains(category))
                ? quests.GetQuestProgress(row.ID) + 1 : 0);
    }

    internal ValueTask RecordGuideEvent(Finish type, int count = 1, int param = 0)
    {
        if (Player.MissionManager == null || Player.QuestManager == null || count <= 0)
            return ValueTask.CompletedTask;
        return Player.MissionManager.TriggerCountEvent(type, count, param);
    }

    internal ValueTask RecordPreparation(GridFightSession session)
    {
        if (session.Phase != GridFightSessionPhase.Preparing) return ValueTask.CompletedTask;
        var active = Fielded(session);
        var gold = session.ResolveTraitLayers().Values.Any(GridFightQuestTables.IsGoldOrHigher);
        var tracked = session.TrackedTraitIds.Count(id => GameData.GridFightTraitBasicInfoData.ContainsKey(id) &&
            GridFightSeasonScope.IsTraitInSeason(id, session.Season));
        return ApplyGoals((type, row) => type switch
        {
            Finish.GridFightGameplayLevel when row.ParamInt1 > 0 && session.PlayerLevel >= row.ParamInt1 => 1,
            Finish.GridFightPutRoleToBattlePos when row.ParamInt1 == 0 && row.ParamInt2 == 0 &&
                row.ParamInt3 > 0 && active.Any(role => role.Star >= row.ParamInt3) => 1,
            Finish.GridFightTraitTrackTotalCnt when row.ParamInt1 > 0 && tracked >= row.ParamInt1 => 1,
            Finish.GridFightTraitInPreBattle when row.ParamInt1 == 2 && row.ParamInt2 == 2 && gold => 1,
            Finish.GridFightDressEquip when row.ParamInt1 == 0 && row.ParamInt2 > 0 && row.ParamInt3 > 0 &&
                session.Roles.Any(role => session.GetEquippedEquipment(role)
                    .Count(item => (int)Category(item.EquipmentId) == row.ParamInt2) >= row.ParamInt3) => 1,
            _ => 0
        });
    }

    private async ValueTask RecordBattleGoals(GridFightSession session, GridFightBattleSettlementResult result,
        uint difficulty, bool won)
    {
        if (Player.QuestManager == null) return;
        if (result.InterestGold > 0)
            await RecordGuideEvent(Finish.GridFightGetInterest, checked((int)result.InterestGold));
        await ApplyGoals((type, row) => type switch
        {
            Finish.GridFightBattleWinWithEnemyDifficulty when won && Reached(session.DivisionId, row.ParamInt1) &&
                row.ParamInt2 > 0 && difficulty >= row.ParamInt2 => 1,
            Finish.GridFightKeepWin when won && Reached(session.DivisionId, row.ParamInt1) &&
                row.ParamInt2 > 0 && result.KeepWinCount >= row.ParamInt2 => 1,
            Finish.GridFightGameplayLevel when row.ParamInt1 > 0 && session.PlayerLevel >= row.ParamInt1 => 1,
            _ => 0
        });
    }

    private static List<GridFightRoleState> Fielded(GridFightSession session) => session.Roles.Where(role =>
        role.Position is >= 1 and <= 13 && !session.IsPopulationFreeRole(role) &&
        GridFightSeasonScope.IsRoleInSeason(role.RoleId, session.Season) &&
        GameData.GridFightRoleBasicInfoData.GetValueOrDefault(role.RoleId)?.IsFakeAvatar == false).ToList();

    private static bool Compare(uint value, int threshold, QuestParaTypeEnum comparison) =>
        threshold > 0 && comparison switch
        {
            QuestParaTypeEnum.Equal => value == threshold,
            QuestParaTypeEnum.Less => value < threshold,
            QuestParaTypeEnum.LessEqual => value <= threshold,
            QuestParaTypeEnum.Greater => value > threshold,
            QuestParaTypeEnum.GreaterEqual or QuestParaTypeEnum.NoPara => value >= threshold,
            _ => false
        };

    private async ValueTask RecordVictory(GridFightSession session)
    {
        var active = Fielded(session);
        if (active.Count == 0 || Player.QuestManager is not { } quests) return;
        var traits = session.ResolveTraitLayers();
        var mode = session.IsOverlock ? 2 : 1;
        var worn = active.SelectMany(session.GetEquippedEquipment).DistinctBy(item => item.UniqueId).ToList();
        var gold = traits.Values.Any(GridFightQuestTables.IsGoldOrHigher);
        bool HasTrait(int id) => id > 0 && traits.TryGetValue((uint)id, out var state) &&
            (state.SubTraitId != 0 ? state.SubTraitLayer : state.Layer) > 0;
        bool HasTraitOrChild(int id) => HasTrait(id) ||
            id > 0 && traits.Values.Any(state => state.SubTraitId == id && state.SubTraitLayer > 0);
        bool OfRank(int id) => Reached(session.DivisionId, id);
        int Rarity(GridFightRoleState role) => (int)GameData.GridFightRoleBasicInfoData[role.RoleId].Rarity;

        await ObserveRun(session, victory: true);
        await ApplyGoals((type, row) =>
        {
            var a = row.ParamInt1;
            var b = row.ParamInt2;
            var c = row.ParamInt3;
            var list = row.ParamIntList;
            switch (type)
            {
                case Finish.GridFightTraitAfterGameplaySettle:
                    if (!list.Contains(mode) || !OfRank(c) || b <= 0 || !HasTrait(a)) return 0;
                    // A threshold can lie between authored layers. Include the extra members from items
                    // and Pepe using the same board count from which the battle resolves each layer.
                    var trait = traits[(uint)a];
                    return trait.MemberCount >= b ? 1 : 0;
                case Finish.GridFightSettleRoleCntWithTraitAndStar:
                    if (!list.Contains(mode) || !OfRank(c) || b <= 0 || !HasTrait(a)) return 0;
                    return traits[(uint)a].Members.Count(role => role.Star >= b && !session.IsPopulationFreeRole(role));
                case Finish.GridFightSettleAllSpotLightRolesWithRarity:
                    if (!OfRank(a) || b <= 0) return 0;
                    var leads = session.SpotLights.Where(s => !s.IsLoss).ToList();
                    return leads.Count > 0 && leads.All(spot => active.Any(role => role.UniqueId == spot.RoleUniqueId &&
                        Rarity(role) >= b)) ? 1 : 0;
                case Finish.GridFightSettleSelectSpotLightCnt:
                    return OfRank(a) && b > 0 && session.SpotLightSelectionCount >= b ? 1 : 0;
                case Finish.GridFightSettleRoleCntWithSameEquip:
                    if (!OfRank(a) || b <= 0 || list.Count == 0) return 0;
                    // Count distinct wearers, not stacked copies or items sitting in storage.
                    return active.SelectMany(role => session.GetEquippedEquipment(role)
                            .Where(item => list.Contains((int)Category(item.EquipmentId)))
                            .Select(item => item.EquipmentId).Distinct())
                        .GroupBy(id => id).Any(group => group.Count() >= b) ? 1 : 0;
                case Finish.GridFightSettleActiveTraitOrSubTraitList:
                    return list.Count > 0 && list.All(HasTraitOrChild) ? 1 : 0;
                case Finish.GridFightSettleTraitList:
                    return list.Count > 0 && list.All(HasTrait) ? 1 : 0;
                case Finish.GridFightQualityTraitAfterGameplaySettle:
                    return a == 2 && gold ? quests.GetQuestProgress(row.ID) + 1 : 0;
                case Finish.GridFightSettlePlayerLevel:
                    return OfRank(b) && Compare(session.PlayerLevel, a, row.ParamType) ? 1 : 0;
                case Finish.GridFightSettleBattleObjCnt:
                    return OfRank(b) && Compare((uint)active.Count, a, row.ParamType) ? 1 : 0;
                case Finish.GridFightSettleRoleWithStarAndRarity:
                    return OfRank(a) && list is [> 0, >= 0, > 0] && active.Count(role =>
                        role.Star == list[0] && (list[1] == 0 || Rarity(role) == list[1])) >= list[2] ? 1 : 0;
                case Finish.GridFightSettleWinWithRoleId:
                    return a > 0 && active.Any(role => role.RoleId == a) ? 1 : 0;
                case Finish.GridFightSettleAllRoleRarity:
                    return list.Contains(mode) && OfRank(b) &&
                           active.All(role => Compare((uint)Rarity(role), a, row.ParamType)) ? 1 : 0;
                case Finish.GridFightSettleDressedEquipCnt:
                    return OfRank(b) && a > 0 && worn.Count(item => list.Contains((int)Category(item.EquipmentId))) >= a
                        ? 1 : 0;
                case Finish.GridFightSettleRoleWithFullEquips:
                    return OfRank(a) && b > 0 && c > 0 && active.Count >= b &&
                           active.All(role => session.GetEquippedEquipment(role).Count >= c) ? 1 : 0;
                case Finish.GridFightSettleWithEquipCnt:
                    return list.Contains(mode) && OfRank(a) && b > 0 && c > 0 &&
                           session.Equipments.Count(item => item.EquipmentId == b) >= c ? 1 : 0;
                case Finish.GridFightSettleAugmentCnt:
                    return list.Contains(mode) && OfRank(a) && b > 0 &&
                           session.ActiveInvestmentIds.Distinct().Count() >= b ? 1 : 0;
                case Finish.GridFightSettleWinWithTraitLayerAndRoleRarityNum:
                    return OfRank(a) && c > 0 && HasTrait(b) && traits[(uint)b].Layer >= c &&
                           list is [> 0, > 0] && active.Count(role => Rarity(role) == list[0]) >= list[1] ? 1 : 0;
                default:
                    return 0;
            }
        });
    }
}
