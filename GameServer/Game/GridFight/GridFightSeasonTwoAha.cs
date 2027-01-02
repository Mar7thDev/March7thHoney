using March7thHoney.Data;
using March7thHoney.Enums.GridFight;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.GridFight;

/// <summary>
///     Aha trait (300602) shop influence, special goods, and 7-cost progress.
///     While Aha is fielded on the board, a shop roll may turn one slot into an Aha special good
///     (GridFightSpecialGoods group 2 for 4/5-cost Aha, upgraded group 3 for 7-cost Aha).
/// </summary>
public sealed partial class GridFightSession
{
    private const uint AhaGoodsBaseGroup = 2;
    private const uint AhaGoodsUpgradedGroup = 3;
    private const uint AhaGoodsFirstId = 300;
    private const uint AhaEquipmentCompletionGoodsId = 314;
    private const uint MoonGameEmblemId = 355100302;
    private const uint ElationEmblemId = 355200702;
    private const uint MoonGameRollCallSubTraitId = 1003023;
    private const uint AhaNextRefreshLeftKey = 305001u;
    private const uint AhaNextRefreshCountKey = 305002u;
    private const uint AhaRiskRewardDifficultyKey = 327001u;
    private const uint AhaRiskRewardBoxesKey = 327002u;
    private const uint AhaRiskRewardRefreshesKey = 327003u;
    public const uint AhaMatryoshkaColorfulOrbId = 123296u;
    public const uint AhaMatryoshkaGoldOrbId = 123297u;
    public const uint AhaMatryoshkaBlueOrbId = 123298u;
    public const uint AhaMatryoshkaWhiteOrbId = 123299u;

    // Special goods whose effects map cleanly onto server state.
    private static readonly HashSet<uint> ImplementedAhaGoods =
    [
        301, 302, 303, 304, 305, 306, 307, 308, 309, 310, 311, 312, AhaEquipmentCompletionGoodsId, 317, 318, 319,
        320, 321, 322, 323, 324, 325, 326, 327, 328, 329, 330, 331, 332, 333, 335, 336, 337, 338, 339, 340, 341, 342, 343, 344, 345, 346, 347, 348, 349,
        350, 351, 352, 353, 354, 355, 356, 357,
        450, 451, 452, 458, 459, 460, 461, 462, 463, 464, 465, 466,
    ];

    private uint _ahaModifierUniqueId;
    private bool _ahaUltraConfirmed;
    private bool _ahaUltraIssued;
    private readonly Dictionary<uint, uint> _ahaUltraItemIds = [];
    private readonly HashSet<uint> _ahaPurchasedTraitIds = [];

    public uint AhaModifierUniqueId => _ahaModifierUniqueId;

    /// <summary>True once the 3-star 7-cost Aha ultra confirmation has been accepted.</summary>
    public bool AhaUltraConfirmed => _ahaUltraConfirmed;

    public bool IsAhaMaxStarReached =>
        IsSeasonTwoRules && Roles.Any(role => role.RoleId == AhaSevenCostRoleId && role.Star >= 3);

    /// <summary>
    ///     Opens the 3-star 7-cost Aha pending block action (GridFightPendingAction oneof 1240, type 2).
    ///     Confirming grants every fielded role Moon Game and Elation membership plus celebration rewards.
    /// </summary>
    private bool TryStartAhaUltraPending(GridFightSeasonTwoChanges changes)
    {
        if (_ahaUltraIssued || !IsAhaMaxStarReached) return false;
        _ahaUltraIssued = true;
        StartSeasonTwoPending(GridFightSeasonTwoPendingKind.AhaUltra, AhaTraitId, 0, [], changes);
        return true;
    }

    /// <summary>HandlePendingAction 230 { type = 2 }.</summary>
    public uint ConfirmAhaUltra(uint queuePosition) => ConfirmAhaUltra(queuePosition, out _);

    public uint ConfirmAhaUltra(uint queuePosition, out GridFightRewardApplication rewards)
    {
        rewards = new GridFightRewardApplication();
        if (queuePosition == 0 || !MatchesSeasonTwoPending(GridFightSeasonTwoPendingKind.AhaUltra, queuePosition)) return 0;
        _ahaUltraConfirmed = true;

        var entries = new List<GridFightRewardEntry>
        {
            new(GridFightBonusTypeEnum.Gold, 0, 30),
            new(GridFightBonusTypeEnum.Item, 350106, 1),
            new(GridFightBonusTypeEnum.Item, SpotLightConsumableId, 1),
        };
        var radiantId = _catalog.RollEquipment(GridFightEquipCategoryEnum.Radiant, 0);
        if (radiantId != 0) entries.Add(new(GridFightBonusTypeEnum.Item, radiantId, 1));
        var applied = ApplySeasonTwoRewards(entries);
        rewards = applied.Success ? applied : new GridFightRewardApplication { Success = true };
        for (var i = 0; i < 2; i++)
            if (TryAddOrb(121009, out var orb))
                rewards.AddedOrbs.Add(orb);
        if (_moonGameSubTraitId == MoonGameWishSubTraitId && _moonGameWishPower < 900)
            _moonGameWishPower = 900;
        return FinishSeasonTwoPending(GridFightSeasonTwoPendingKind.AhaUltra);
    }

    /// <summary>Compatibility alias returning all active Aha trait-member grants.</summary>
    public IReadOnlyList<(uint ItemUniqueId, uint TraitId, IReadOnlyList<uint> RoleIds)> GetAhaUltraTraitGrants() =>
        GetAhaTraitGrants();

    /// <summary>Trait-member grants sent as GridFightUnlockTraitMember items: (item id, trait, role ids).</summary>
    public IReadOnlyList<(uint ItemUniqueId, uint TraitId, IReadOnlyList<uint> RoleIds)> GetAhaTraitGrants()
    {
        var memberships = new Dictionary<uint, HashSet<uint>>();
        var ahaRoleIds = Roles.Where(role => IsAhaRole(role.RoleId)).Select(role => role.RoleId).ToHashSet();
        if (ahaRoleIds.Count > 0)
            foreach (var traitId in _ahaPurchasedTraitIds)
                memberships[traitId] = new HashSet<uint>(ahaRoleIds);
        if (_ahaUltraConfirmed && IsAhaMaxStarReached)
        {
            var activeRoleIds = Roles.Where(role => IsActivePosition(role.Position)).Select(role => role.RoleId);
            foreach (var traitId in new[] { MoonGameTraitId, ElationTraitId })
            {
                if (!memberships.TryGetValue(traitId, out var roleIds)) memberships[traitId] = roleIds = [];
                roleIds.UnionWith(activeRoleIds);
            }
        }
        var result = new List<(uint, uint, IReadOnlyList<uint>)>();
        foreach (var (traitId, roleIds) in memberships)
        {
            if (!_ahaUltraItemIds.TryGetValue(traitId, out var itemId))
                _ahaUltraItemIds[traitId] = itemId = AllocateEntityUniqueId();
            result.Add((itemId, traitId, roleIds.Order().ToArray()));
        }
        return result;
    }

    public static bool IsAhaGoods(uint specialGoodsId) => specialGoodsId > AhaGoodsFirstId;

    private static uint AhaGoodsBaseId(GridFightAhaGoodsRow row) => row.LowerGoodId != 0 ? row.LowerGoodId : row.Id;

    /// <summary>7-cost leading-trait progress: (trait, target total stars, current total stars).</summary>
    public IReadOnlyList<(uint TraitId, uint Target, uint Progress)> GetAhaSevenCostProgress() =>
    [
        (ElationTraitId, 10, GetTraitTotalStars(ElationTraitId)),
        (MoonGameTraitId, 12, GetTraitTotalStars(MoonGameTraitId)),
    ];

    private void EnsureAhaModifier()
    {
        if (_ahaModifierUniqueId == 0 && IsSeasonTwoRules && Roles.Any(role => IsAhaRole(role.RoleId)))
            _ahaModifierUniqueId = AllocateEntityUniqueId();
    }

    /// <summary>
    ///     Chance that a shop roll offers an Aha special good (GridFightSpecialGoods group 2 / group 3),
    ///     gated by a fielded Aha role:
    ///     - No fielded Aha: 0% (Elation without Aha only offers GridFightElationGoods).
    ///     - 4-cost Aha: 30% (group 2).
    ///     - 5-cost Aha: 35% (group 2).
    ///     - 7-cost Aha: 45% (group 3, upgraded goods + 7-cost capstones).
    /// </summary>
    public double AhaShopGlanceChance
    {
        get
        {
            var ahaCosts = Roles.Where(role => IsAhaRole(role.RoleId) && IsActivePosition(role.Position))
                .Select(role => AhaCost(role.RoleId)).ToList();
            return ahaCosts.Count == 0 ? 0.0 : AhaGlanceChanceForCost(ahaCosts.Max());
        }
    }

    public static double AhaGlanceChanceForCost(uint cost) => cost switch
    {
        0 => 0.0,
        <= 3 => 0.20,
        4 => 0.30,
        5 => 0.35,
        _ => 0.45,
    };

    /// <summary>
    ///     Tiered weight for Aha special goods so common economy/utility goods appear reliably while high-impact rares
    ///     and 7-cost capstones (463..466) stay appropriately rare.
    /// </summary>
    public static int GetAhaSpecialGoodWeight(GridFightAhaGoodsRow row) => AhaGoodsBaseId(row) switch
    {
        466 => 4,
        464 or 465 => 8,
        463 => 10,
        335 or 336 or 337 or 338 or 345 or 346 or 347 or 349 or 353 or 354 or 356 or 357 => 25,
        303 or 308 or 309 or 310 or 311 or 315 or 316 or
            320 or 321 or 322 or 323 or 324 or 327 or 328 or 329 or
            330 or 331 or 333 or 339 or 341 or 342 or 343 or 344 or 348 or 352 or
            459 or 460 or 461 or 462 => 60,
        _ => 100,
    };

    private void ApplyAhaShopGlance()
    {
        if (!IsSeasonTwoRules || Shop.Count == 0) return;
        var maxFieldedAhaCost = Roles
            .Where(role => IsAhaRole(role.RoleId) && IsActivePosition(role.Position))
            .Select(role => AhaCost(role.RoleId))
            .DefaultIfEmpty(0u)
            .Max();
        if (maxFieldedAhaCost == 0) return;
        var chance = AhaGlanceChanceForCost(maxFieldedAhaCost);
        if (chance <= 0 || Random.Shared.NextDouble() >= chance) return;
        var group = maxFieldedAhaCost >= 7 ? AhaGoodsUpgradedGroup : AhaGoodsBaseGroup;
        var basicEquipmentCount = GetAhaEquipmentCompletionMaterials().Length;
        var pool = GridFightSeasonTwoTables.AhaGoods
            .Where(row => row.GroupId == group && ImplementedAhaGoods.Contains(AhaGoodsBaseId(row)))
            .Where(row => IsAhaGoodEligibleForOffer(row, basicEquipmentCount))
            .ToList();
        if (pool.Count == 0) return;
        var totalWeight = pool.Sum(GetAhaSpecialGoodWeight);
        var roll = Random.Shared.Next(totalWeight);
        var row = pool[0];
        foreach (var candidate in pool)
        {
            var weight = GetAhaSpecialGoodWeight(candidate);
            if (roll < weight)
            {
                row = candidate;
                break;
            }
            roll -= weight;
        }
        var index = Shop.FindLastIndex(slot => slot.SpecialGoodsId == 0 && slot.ElationItemId == 0);
        if (index < 0) return;
        Shop[index] = new GridFightShopSlot { Index = Shop[index].Index, SpecialGoodsId = row.Id, Price = row.Cost };
    }

    private bool IsAhaGoodEligibleForOffer(GridFightAhaGoodsRow row, int basicEquipmentCount)
    {
        var baseId = AhaGoodsBaseId(row);
        if (baseId == AhaEquipmentCompletionGoodsId)
            return row.Params.Length > 0 && row.Params[0] > 0 && row.Params[0] <= basicEquipmentCount;
        bool HasBenchOfRarity(uint rarity, uint targetRarity) => Roles.Any(r =>
            IsEligibleBenchTransformRole(r, excludeAha: false) &&
            GameData.GridFightRoleBasicInfoData.GetValueOrDefault(r.RoleId)?.Rarity == rarity &&
            GetSafeTransformRoleCandidates(targetRarity, r.Star).Count > 0);
        bool HasItem(uint id) =>
            GameData.GridFightEquipmentData.ContainsKey(id) ||
            GameData.GridFightConsumablesData.ContainsKey(id) ||
            GameData.GridFightForgeData.ContainsKey(id);
        return baseId switch
        {
            304 => GetAhaBenchUpgradeableShopCandidates().Count > 0,
            310 => TryFindAhaSameCostTransformTarget(row, out _, out _, out _),
            317 => GameData.GridFightForgeData.ContainsKey(SimpleArmamentBoxForgeId) &&
                   GameData.GridFightForgeData.ContainsKey(ElationSimpleArmamentBoxId) &&
                   CountFreeBenchPositions() >= 2,
            320 or 321 or 322 or 323 or 324 or 328 or 329 =>
                row.Params.Length > 0 && _investmentNodeCounters.GetValueOrDefault((uint)row.Params[0]) == 0,
            330 => HasBenchOfRarity(3, 4),
            331 => HasBenchOfRarity(4, 5),
            335 => !_ahaPurchasedTraitIds.Contains(MoonGameTraitId),
            336 => ResolveTraitLayer(MoonGameTraitId) > 0 && _moonGameSubTraitId != MoonGameRollCallSubTraitId,
            338 => _investmentNodeCounters.GetValueOrDefault(338000u) == 0,
            343 or 344 => Roles.Any(r => IsEligibleBenchTransformRole(r, excludeAha: false)),
            347 => !_ahaPurchasedTraitIds.Contains(TrailblazeTraitId),
            348 => HasItem(47030306),
            350 => HasItem(ElationEquipmentWrenchId) &&
                   (row.Id != 450 || HasItem(ElationEquipmentFurnaceId)),
            351 => HasItem(ElationEquipmentFurnaceId) &&
                   (row.Id != 451 || HasItem(350103)),
            352 => HasItem(ElationEquipmentPrivilegeCardId) &&
                   (row.Id != 452 || (GameData.GridFightForgeData.ContainsKey(ElationSimpleArmamentBoxId) &&
                                      CountFreeBenchPositions() >= 1)),
            353 => HasItem(MoonGameEmblemId),
            354 => HasItem(ElationEmblemId),
            355 => HasItem(352101),
            356 => HasItem(352201),
            357 => HasItem(47040306),
            463 => !IsAhaMaxStarReached && TryFindAha463Target(row, out _, out _),
            464 => !IsAhaMaxStarReached && TryFindAha464Ingredients(row, out _, out _, out _),
            465 => !IsAhaMaxStarReached && TryFindAha465Ingredients(row, out _, out _, out _),
            466 => !IsAhaMaxStarReached,
            _ => true,
        };
    }

    internal List<uint> GetSafeTransformRoleCandidates(
        uint targetRarity,
        uint requiredStar,
        uint excludeRoleId = 0,
        bool excludeActiveDeploymentDuplicatesForRole = false,
        GridFightRoleState? sourceRole = null)
    {
        var star = Math.Max(1u, requiredStar);
        HashSet<(uint Avatar, uint Role)>? occupied = null;
        if (excludeActiveDeploymentDuplicatesForRole && sourceRole != null && IsActivePosition(sourceRole.Position))
            occupied = Roles
                .Where(other => other != sourceRole && IsActivePosition(other.Position))
                .Select(other => DeploymentKey(other.RoleId))
                .ToHashSet();

        return GetDynamicRoleCandidatesByCost(targetRarity)
            .Where(role => role.ID != excludeRoleId)
            .Where(role => CanCreateRole(role.ID, star))
            .Where(role => !(star >= 2 && IsStarlessAhaRole(role.ID)))
            .Where(role => occupied == null || !occupied.Contains(DeploymentKey(role.ID)))
            .Select(role => role.ID)
            .Distinct()
            .ToList();
    }

    private int CountFreeBenchPositions()
    {
        var max = EffectiveBenchMaxPosition;
        var free = 0;
        for (var pos = 14u; pos <= max; pos++)
            if (Roles.All(role => role.Position != pos) && ForgeItems.All(item => item.Position != pos))
                free++;
        return free;
    }

    private bool TryFindAhaSameCostTransformTarget(
        GridFightAhaGoodsRow row,
        out GridFightRoleState target,
        out List<uint> pool,
        out uint count)
    {
        target = null!;
        pool = [];
        count = row.Params.Length > 0 && row.Params[0] > 0 ? (uint)row.Params[0] : 3u;
        var left = Roles
            .Where(r => IsEligibleBenchTransformRole(r, excludeAha: false))
            .OrderBy(r => r.Position)
            .FirstOrDefault();
        if (left == null || !GameData.GridFightRoleBasicInfoData.TryGetValue(left.RoleId, out var basic))
            return false;
        if (CountFreeBenchPositions() < (int)count - 1) return false;
        var candidates = GetSafeTransformRoleCandidates(basic.Rarity, left.Star);
        if (candidates.Count == 0) return false;
        target = left;
        pool = candidates;
        return true;
    }

    private bool TryFindAha463Target(
        GridFightAhaGoodsRow row,
        out GridFightRoleState target,
        out uint ahaRoleId)
    {
        target = null!;
        var targetCost = row.Params.Length > 0 && row.Params[0] > 0 ? (uint)row.Params[0] : 5u;
        var resolvedAhaRoleId = row.Params.Length > 1 && row.Params[1] > 0 ? (uint)row.Params[1] : AhaBaseRoleId;
        ahaRoleId = resolvedAhaRoleId;
        if (resolvedAhaRoleId == 0) return false;
        var left = Roles
            .Where(r => IsEligibleBenchTransformRole(r, excludeAha: true) &&
                        GameData.GridFightRoleBasicInfoData.GetValueOrDefault(r.RoleId)?.Rarity == targetCost &&
                        CanCreateRole(resolvedAhaRoleId, r.Star) &&
                        !(r.Star >= 2 && IsStarlessAhaRole(resolvedAhaRoleId)))
            .OrderBy(r => r.Position)
            .FirstOrDefault();
        if (left == null) return false;
        target = left;
        return true;
    }

    private bool TryFindAha464Ingredients(
        GridFightAhaGoodsRow row,
        out List<GridFightRoleState> ingredients,
        out uint targetRoleId,
        out uint targetStar)
    {
        ingredients = [];
        targetRoleId = row.Params.Length > 6 && row.Params[6] > 0 ? (uint)row.Params[6] : AhaSevenCostRoleId;
        targetStar = row.Params.Length > 7 && row.Params[7] > 0 ? (uint)row.Params[7] : 2u;
        if (targetRoleId == 0 || !CanCreateRole(targetRoleId, targetStar) ||
            (targetStar >= 2 && IsStarlessAhaRole(targetRoleId)))
            return false;

        var reqs = new (uint Cost, uint Star)[]
        {
            (row.Params.Length > 0 && row.Params[0] > 0 ? (uint)row.Params[0] : 3u,
             row.Params.Length > 1 && row.Params[1] > 0 ? (uint)row.Params[1] : 2u),
            (row.Params.Length > 2 && row.Params[2] > 0 ? (uint)row.Params[2] : 4u,
             row.Params.Length > 3 && row.Params[3] > 0 ? (uint)row.Params[3] : 1u),
            (row.Params.Length > 4 && row.Params[4] > 0 ? (uint)row.Params[4] : 5u,
             row.Params.Length > 5 && row.Params[5] > 0 ? (uint)row.Params[5] : 1u),
        };
        var bench = Roles
            .Where(r => IsEligibleBenchTransformRole(r, excludeAha: true))
            .OrderBy(r => r.Position)
            .ToList();
        var picked = new List<GridFightRoleState>(3);
        foreach (var (cost, star) in reqs)
        {
            var match = bench.FirstOrDefault(r =>
                !picked.Contains(r) &&
                r.Star == star &&
                GameData.GridFightRoleBasicInfoData.GetValueOrDefault(r.RoleId)?.Rarity == cost);
            if (match == null) return false;
            picked.Add(match);
        }
        if (!CanPlaceAhaSynthesisResult(picked, targetRoleId, targetStar)) return false;
        ingredients = picked;
        return true;
    }

    private bool CanPlaceAhaSynthesisResult(
        IReadOnlyCollection<GridFightRoleState> removedIngredients,
        uint targetRoleId,
        uint targetStar)
    {
        if (GetFreeBenchPosition() != 0 ||
            removedIngredients.Any(r => r.Position >= 14 && r.Position <= EffectiveBenchMaxPosition))
            return true;
        var mergeKey = ResolveMergeBaseRoleId(targetRoleId);
        return CanCreateRole(targetRoleId, targetStar + 1) &&
               Roles.Count(r => !removedIngredients.Contains(r) && !IsPopulationFreeRole(r) &&
                                ResolveMergeBaseRoleId(r.RoleId) == mergeKey && r.Star == targetStar) >= 2;
    }

    private bool TryFindAha465Ingredients(
        GridFightAhaGoodsRow row,
        out List<GridFightRoleState> ingredients,
        out uint targetRoleId,
        out uint targetStar)
    {
        ingredients = [];
        var cost = row.Params.Length > 0 && row.Params[0] > 0 ? (uint)row.Params[0] : 5u;
        var lowStar = row.Params.Length > 1 && row.Params[1] > 0 ? (uint)row.Params[1] : 1u;
        var highStar = row.Params.Length > 2 && row.Params[2] > 0 ? (uint)row.Params[2] : 2u;
        var resolvedTargetRoleId = row.Params.Length > 3 && row.Params[3] > 0 ? (uint)row.Params[3] : AhaSevenCostRoleId;
        var resolvedTargetStar = row.Params.Length > 4 && row.Params[4] > 0 ? (uint)row.Params[4] : 2u;
        targetRoleId = resolvedTargetRoleId;
        targetStar = resolvedTargetStar;
        if (resolvedTargetRoleId == 0 || !CanCreateRole(resolvedTargetRoleId, resolvedTargetStar) ||
            (resolvedTargetStar >= 2 && IsStarlessAhaRole(resolvedTargetRoleId)))
            return false;

        var bench = Roles
            .Where(r => IsEligibleBenchTransformRole(r, excludeAha: true) &&
                        GameData.GridFightRoleBasicInfoData.GetValueOrDefault(r.RoleId)?.Rarity == cost)
            .OrderBy(r => r.Position)
            .ToList();
        var highMatch = bench.FirstOrDefault(r =>
            r.Star == highStar && CanPlaceAhaSynthesisResult([r], resolvedTargetRoleId, resolvedTargetStar));
        if (highMatch != null)
        {
            ingredients = [highMatch];
            return true;
        }
        var lowMatches = bench.Where(r => r.Star == lowStar).Take(3).ToList();
        if (lowMatches.Count == 3 && CanPlaceAhaSynthesisResult(lowMatches, resolvedTargetRoleId, resolvedTargetStar))
        {
            ingredients = lowMatches;
            return true;
        }
        return false;
    }

    private bool TryResolveAhaMatryoshkaOrb(uint orbItemId, out IReadOnlyList<GridFightRewardEntry> rewards)
    {
        rewards = [];
        if (orbItemId is not (AhaMatryoshkaColorfulOrbId or AhaMatryoshkaGoldOrbId
            or AhaMatryoshkaBlueOrbId or AhaMatryoshkaWhiteOrbId))
            return false;
        if (!GameData.GridFightOrbData.ContainsKey(orbItemId)) return false;

        switch (orbItemId)
        {
            case AhaMatryoshkaColorfulOrbId:
                if (!GameData.GridFightEquipmentData.ContainsKey(WealthDiamondEquipmentId) ||
                    !GameData.GridFightOrbData.ContainsKey(AhaMatryoshkaGoldOrbId) ||
                    !GameData.GridFightOrbData.ContainsKey(AhaMatryoshkaBlueOrbId) ||
                    !GameData.GridFightOrbData.ContainsKey(AhaMatryoshkaWhiteOrbId))
                    return false;
                rewards =
                [
                    new GridFightRewardEntry(GridFightBonusTypeEnum.Item, WealthDiamondEquipmentId, 1),
                    new GridFightRewardEntry(GridFightBonusTypeEnum.Orb, AhaMatryoshkaGoldOrbId, 5),
                ];
                return true;
            case AhaMatryoshkaGoldOrbId:
            {
                if (!GameData.GridFightOrbData.ContainsKey(AhaMatryoshkaBlueOrbId)) return false;
                var list = new List<GridFightRewardEntry>
                {
                    new(GridFightBonusTypeEnum.Orb, AhaMatryoshkaBlueOrbId, 2),
                    new(GridFightBonusTypeEnum.Gold, 0, 15),
                };
                var craftable = _catalog.RollEquipment(GridFightEquipCategoryEnum.Craftable, 0);
                var fourCosts = GetDynamicRoleCandidatesByCost(4).Where(r => CanCreateRole(r.ID, 1)).ToList();
                if (Random.Shared.Next(0, 2) == 0 && craftable != 0)
                    list.Add(new(GridFightBonusTypeEnum.Item, craftable, 1));
                else if (fourCosts.Count > 0)
                    list.Add(new(GridFightBonusTypeEnum.SpecificAvatar, fourCosts[Random.Shared.Next(0, fourCosts.Count)].ID, 1, 1));
                else if (craftable != 0)
                    list.Add(new(GridFightBonusTypeEnum.Item, craftable, 1));
                else
                    list.Add(new(GridFightBonusTypeEnum.Gold, 0, 4));
                rewards = list;
                return true;
            }
            case AhaMatryoshkaBlueOrbId:
            {
                if (!GameData.GridFightOrbData.ContainsKey(AhaMatryoshkaWhiteOrbId)) return false;
                var list = new List<GridFightRewardEntry>
                {
                    new(GridFightBonusTypeEnum.Orb, AhaMatryoshkaWhiteOrbId, 2),
                    new(GridFightBonusTypeEnum.Gold, 0, 5),
                };
                var basicEquip = _catalog.RollEquipment(GridFightEquipCategoryEnum.Basic, 0);
                var threeCosts = GetDynamicRoleCandidatesByCost(3).Where(r => CanCreateRole(r.ID, 1)).ToList();
                if (Random.Shared.Next(0, 2) == 0 && basicEquip != 0)
                    list.Add(new(GridFightBonusTypeEnum.Item, basicEquip, 1));
                else if (threeCosts.Count > 0)
                    list.Add(new(GridFightBonusTypeEnum.SpecificAvatar, threeCosts[Random.Shared.Next(0, threeCosts.Count)].ID, 1, 1));
                else if (basicEquip != 0)
                    list.Add(new(GridFightBonusTypeEnum.Item, basicEquip, 1));
                else
                    list.Add(new(GridFightBonusTypeEnum.Gold, 0, 2));
                rewards = list;
                return true;
            }
            case AhaMatryoshkaWhiteOrbId:
                rewards = [new GridFightRewardEntry(GridFightBonusTypeEnum.Gold, 0, 2)];
                return true;
            default:
                return false;
        }
    }

    private void ApplyAhaNodeShopRarityUpgrade()
    {
        if (!IsSeasonTwoRules || Shop.Count == 0) return;
        var ahaCosts = Roles
            .Where(role => IsAhaRole(role.RoleId) && IsActivePosition(role.Position))
            .Select(role => AhaCost(role.RoleId))
            .ToList();
        if (ahaCosts.Count == 0) return;
        var ahaCost = ahaCosts.Max();
        if (ahaCost < 4) return;
        var upgradeCount = ahaCost >= 5 ? 2 : 1;
        var maxTargetRarity = Math.Min(5u, ahaCost);
        var excluded = GetMaxStarExcludedRoleIds();

        var eligibleIndices = new List<int>();
        for (var i = 0; i < Shop.Count; i++)
        {
            var slot = Shop[i];
            if (slot.SoldOut || slot.SpecialGoodsId != 0 || slot.ElationItemId != 0 || slot.RoleId == 0) continue;
            if (!GameData.GridFightRoleBasicInfoData.TryGetValue(slot.RoleId, out var basic)) continue;
            if (basic.Rarity == 0 || basic.Rarity >= maxTargetRarity) continue;
            eligibleIndices.Add(i);
        }
        if (eligibleIndices.Count == 0) return;

        var upgraded = 0;
        while (upgraded < upgradeCount && eligibleIndices.Count > 0)
        {
            var pickPos = Random.Shared.Next(0, eligibleIndices.Count);
            var shopIndex = eligibleIndices[pickPos];
            eligibleIndices.RemoveAt(pickPos);

            var slot = Shop[shopIndex];
            if (!GameData.GridFightRoleBasicInfoData.TryGetValue(slot.RoleId, out var slotBasic)) continue;
            var curRarity = slotBasic.Rarity;
            var targetRarity = Math.Min(maxTargetRarity, curRarity + 1u);
            var candidates = GetDynamicRoleCandidatesByCost(targetRarity, excluded);
            if (candidates.Count == 0) continue;
            var nextRole = candidates[Random.Shared.Next(0, candidates.Count)];
            Shop[shopIndex] = CreateRoleShopSlot(slot.Index, nextRole.ID);
            upgraded++;
        }
    }

    private List<uint> GetAhaBenchUpgradeableShopCandidates()
    {
        var excluded = GetMaxStarExcludedRoleIds();
        var silverWolf = _silverWolfCurrentRoleId == 0
            ? GridFightSpecialFeatures.SilverWolfThreeCostRoleId
            : _silverWolfCurrentRoleId;
        var currentAha = CurrentAhaShopRoleId;

        return Roles
            .Where(r =>
                IsBenchPosition(r.Position) &&
                r.Star < 3 &&
                !IsPopulationFreeRole(r) &&
                !IsStarlessAhaRole(r.RoleId))
            .Select(r => IsAhaRole(r.RoleId) && currentAha != 0 ? currentAha : r.RoleId)
            .Where(roleId =>
                !IsStarlessAhaRole(roleId) &&
                !excluded.Contains(roleId) &&
                IsRestrictedRoleUnlockedForRun(roleId) &&
                GameData.GridFightRoleBasicInfoData.TryGetValue(roleId, out var cfg) &&
                cfg.IsInPool &&
                !cfg.IsFakeAvatar &&
                cfg.SeasonID == Season &&
                (!GridFightSpecialFeatures.IsSilverWolfLv999Role(roleId) || roleId == silverWolf) &&
                (currentAha == 0 || !IsAhaRole(roleId) || roleId == currentAha))
            .Distinct()
            .ToList();
    }

    private void ApplyAhaNextRefreshShopGuarantee()
    {
        if (!IsSeasonTwoRules || Shop.Count == 0) return;
        if (!_investmentNodeCounters.TryGetValue(AhaNextRefreshLeftKey, out var left) || left == 0)
            return;
        var excluded = GetMaxStarExcludedRoleIds();
        var silverWolf = _silverWolfCurrentRoleId == 0
            ? GridFightSpecialFeatures.SilverWolfThreeCostRoleId
            : _silverWolfCurrentRoleId;
        var currentAha = CurrentAhaShopRoleId;

        var fieldedPool = Roles
            .Where(role => IsActivePosition(role.Position) && !IsPopulationFreeRole(role))
            .Select(role => IsAhaRole(role.RoleId) && currentAha != 0 ? currentAha : role.RoleId)
            .Where(roleId =>
                !excluded.Contains(roleId) &&
                IsRestrictedRoleUnlockedForRun(roleId) &&
                GameData.GridFightRoleBasicInfoData.TryGetValue(roleId, out var row) &&
                row.IsInPool && !row.IsFakeAvatar && row.SeasonID == Season &&
                (!GridFightSpecialFeatures.IsSilverWolfLv999Role(roleId) || roleId == silverWolf) &&
                (currentAha == 0 || !IsAhaRole(roleId) || roleId == currentAha))
            .Distinct()
            .ToList();
        if (fieldedPool.Count == 0) return;

        if (left <= 1) _investmentNodeCounters.Remove(AhaNextRefreshLeftKey);
        else _investmentNodeCounters[AhaNextRefreshLeftKey] = left - 1;

        var wantCount = (int)Math.Max(_investmentNodeCounters.GetValueOrDefault(AhaNextRefreshCountKey, 1u), 1u);
        var freeSlots = new List<int>();
        for (var i = 0; i < Shop.Count; i++)
            if (!Shop[i].SoldOut && Shop[i].SpecialGoodsId == 0 && Shop[i].ElationItemId == 0)
                freeSlots.Add(i);

        var picks = Math.Min(Math.Min(wantCount, fieldedPool.Count), freeSlots.Count);
        for (var i = 0; i < picks; i++)
        {
            var roleIdx = Random.Shared.Next(0, fieldedPool.Count);
            var roleId = fieldedPool[roleIdx];
            fieldedPool.RemoveAt(roleIdx);

            var slotIdx = freeSlots[i];
            Shop[slotIdx] = CreateRoleShopSlot(Shop[slotIdx].Index, roleId);
        }
    }

    private GridFightRewardApplication ApplyAhaSpecialGoods(uint goodsId)
    {
        var row = GridFightSeasonTwoTables.AhaGoods.FirstOrDefault(entry => entry.Id == goodsId);
        if (row == null) return new GridFightRewardApplication();
        var p = row.Params;
        uint Param(int index) => index < p.Length ? (uint)p[index] : 0;
        GridFightRewardApplication Give(params GridFightRewardEntry[] rewards) => ApplySeasonTwoRewards(rewards);
        GridFightRewardEntry Item(uint id) => new(GridFightBonusTypeEnum.Item, id, 1);
        GridFightRewardEntry Role(uint id, uint star = 1) => new(GridFightBonusTypeEnum.SpecificAvatar, id, 1, star);
        List<uint> RolesOfRarity(uint rarity) =>
            GetDynamicRoleCandidatesByCost(rarity).Select(role => role.ID).ToList();
        uint Pick(List<uint> ids) => ids.Count == 0 ? 0 : ids[Random.Shared.Next(ids.Count)];

        switch (AhaGoodsBaseId(row))
        {
            case 301:
            case 458:
                return Give(new GridFightRewardEntry(GridFightBonusTypeEnum.Gold, 0, Param(0)));
            case 302:
            case 340:
                return Give(new GridFightRewardEntry(GridFightBonusTypeEnum.Refresh, 0, Param(0)));
            case 303:
            case 341:
            case 342:
            {
                var rarity = AhaGoodsBaseId(row) switch { 303 => 3u, 341 => 5u, _ => 4u };
                RefillShopWithRarity(rarity);
                return row.Id == 403 && Param(0) > 0
                    ? Give(new GridFightRewardEntry(GridFightBonusTypeEnum.Gold, 0, Param(0)))
                    : new GridFightRewardApplication { Success = true };
            }
            case 307:
                return new GridFightRewardApplication { Success = RefreshShop(false, fixedStar: 2, ignoreLock: true) };
            case 306:
                return Give(Item(350105));
            case 339:
                return Give(Item(350106));
            case 312:
                return Give(Item(350103));
            case 308:
            case 309:
                return Pick(RolesOfRarity(Param(0))) is var role and > 0 ? Give(Role(role, Math.Max(Param(2), 1))) : new();
            case 311:
            {
                var owned = Roles.Select(entry => entry.RoleId).ToHashSet();
                var candidates = RolesOfRarity(Param(1)).Where(id => !owned.Contains(id)).ToList();
                var picks = new List<GridFightRewardEntry>();
                for (var i = 0; i < Param(0) && candidates.Count > 0; i++)
                {
                    var id = Pick(candidates);
                    candidates.Remove(id);
                    picks.Add(Role(id, Math.Max(Param(2), 1)));
                }
                return picks.Count == 0 ? new GridFightRewardApplication() : Give([.. picks]);
            }
            case AhaEquipmentCompletionGoodsId:
                return ConvertBasicEquipmentForAha(Param(0));
            case 325:
            {
                var prob = p.Length > 2 && p[2] > 0 && p[2] < 1 ? p[2] : 0.5;
                return Give(new GridFightRewardEntry(GridFightBonusTypeEnum.Gold, 0,
                    Random.Shared.NextDouble() < prob ? Math.Max(Param(0), 1) : Param(1)));
            }
            case 332:
                return Give(new GridFightRewardEntry(GridFightBonusTypeEnum.GlobalHp, 0, Param(0)));
            case 333:
            {
                MaxLineupHp = (uint)Math.Min(uint.MaxValue, (ulong)MaxLineupHp + Param(0));
                var heal = Give(new GridFightRewardEntry(GridFightBonusTypeEnum.GlobalHp, 0, Param(0)));
                heal.LineupHpChanged = true;
                return heal;
            }
            case 337:
                return ApplyRewards(
                    [.. RolesOfRarity(5).Where(id => !IsAhaRole(id)).Select(id => Role(id))],
                    allowUnplacedOverride: true);
            case 346:
                return AhaBaseRoleId != 0 ? Give(Role(AhaBaseRoleId)) : new GridFightRewardApplication();
            case 335:
                _ahaPurchasedTraitIds.Add(MoonGameTraitId);
                return new GridFightRewardApplication { Success = true };
            case 347:
                _ahaPurchasedTraitIds.Add(TrailblazeTraitId);
                return Give(new GridFightRewardEntry(GridFightBonusTypeEnum.TrailblazeShopCoin, 0, Param(0)));
            case 461:
            {
                var candidates = _catalog.RolePool.Where(role => role.Rarity >= Param(0) &&
                    IsRestrictedRoleUnlockedForRun(role.ID) && (role.TraitList.Contains(Param(1)) || role.TraitList.Contains(Param(2))))
                    .Select(role => role.ID).ToList();
                return Pick(candidates) is var chosenRole and > 0 ? Give(Role(chosenRole)) : new GridFightRewardApplication();
            }
            case 466:
                return Give(new GridFightRewardEntry(GridFightBonusTypeEnum.SpecificAvatar, Param(2), Param(0), Param(1)));
            case 350:
            case 351:
            case 352:
                return ApplyAhaEquipmentToolGoods(row.Id);
            case 353:
                return Give(Item(MoonGameEmblemId));
            case 354:
                return Give(Item(ElationEmblemId));
            case 304:
            {
                RefreshShop(false, ignoreLock: true);
                var benchUpgradeable = GetAhaBenchUpgradeableShopCandidates();
                if (benchUpgradeable.Count > 0 && Shop.Count > 0)
                {
                    var pickedRoleId = benchUpgradeable[Random.Shared.Next(benchUpgradeable.Count)];
                    var slots = (int)Math.Min(Math.Max(Param(0), 1u), (uint)Shop.Count);
                    for (var i = 0; i < slots; i++)
                        Shop[i] = CreateRoleShopSlot(Shop[i].Index, pickedRoleId, fixedStar: 1);
                }
                return new GridFightRewardApplication { Success = true };
            }
            case 317:
                return Give(Item(SimpleArmamentBoxForgeId), Item(ElationSimpleArmamentBoxId));
            case 318:
                return Give(Item(350103), Item(350101));
            case 319:
            {
                var amp = (uint)Math.Round((p.Length > 0 ? p[0] : 0.03) * 1000.0);
                var red = (uint)Math.Round((p.Length > 1 ? p[1] : 0.03) * 1000.0);
                _investmentNodeCounters[319001u] = _investmentNodeCounters.GetValueOrDefault(319001u) + amp;
                _investmentNodeCounters[319002u] = _investmentNodeCounters.GetValueOrDefault(319002u) + red;
                return new GridFightRewardApplication { Success = true, RolePropertiesChanged = true };
            }
            case 320:
            case 321:
            case 322:
            case 323:
            case 324:
            case 328:
            case 329:
            {
                var buffId = Param(0);
                if (buffId == 0) return new GridFightRewardApplication();
                _investmentNodeCounters[buffId] = _investmentNodeCounters.GetValueOrDefault(buffId) + 1;
                if (AhaGoodsBaseId(row) is 328 or 329 && Param(3) > 0)
                    _investmentNodeCounters[328000u] = _investmentNodeCounters.GetValueOrDefault(328000u) + Param(3);
                return new GridFightRewardApplication { Success = true };
            }
            case 326:
                _investmentNodeCounters[326000u] = _investmentNodeCounters.GetValueOrDefault(326000u) + Math.Max(Param(0), 1u);
                return new GridFightRewardApplication { Success = true };
            case 305:
                _investmentNodeCounters[AhaNextRefreshLeftKey] =
                    _investmentNodeCounters.GetValueOrDefault(AhaNextRefreshLeftKey) + Math.Max(Param(0), 1u);
                _investmentNodeCounters[AhaNextRefreshCountKey] = Math.Max(Param(1), 1u);
                return new GridFightRewardApplication { Success = true };
            case 310:
            {
                if (!TryFindAhaSameCostTransformTarget(row, out var left, out var pool, out var count))
                    return new GridFightRewardApplication();
                var snapshot = CaptureSeasonTwoRewardState();
                var star = left.Star;
                left.RoleId = Pick(pool);
                var transformApp = FinalizeAhaRoleTransforms([left]);
                if (count <= 1) return transformApp;
                var extraRoles = Enumerable.Range(0, (int)count - 1)
                    .Select(_ => Role(Pick(pool), star))
                    .ToArray();
                var extraApp = Give(extraRoles);
                if (!extraApp.Success)
                {
                    RestoreSeasonTwoRewardState(snapshot);
                    return new GridFightRewardApplication();
                }
                transformApp.RoleAcquisitions.AddRange(extraApp.RoleAcquisitions);
                transformApp.Drops.AddRange(extraApp.Drops);
                transformApp.RolePropertiesChanged = true;
                return transformApp;
            }
            case 327:
            {
                var diffAdd = Math.Max(Param(0), 1u);
                var boxes = Math.Max(Param(1), 1u);
                var refreshes = Math.Max(Param(2), 1u);
                _investmentNodeCounters[AhaRiskRewardDifficultyKey] =
                    _investmentNodeCounters.GetValueOrDefault(AhaRiskRewardDifficultyKey) + diffAdd;
                _investmentNodeCounters[AhaRiskRewardBoxesKey] =
                    _investmentNodeCounters.GetValueOrDefault(AhaRiskRewardBoxesKey) + boxes;
                _investmentNodeCounters[AhaRiskRewardRefreshesKey] =
                    _investmentNodeCounters.GetValueOrDefault(AhaRiskRewardRefreshesKey) + refreshes;
                if (CurrentNode.NodeType is GridFightNodeTypeEnum.CampMonster or
                    GridFightNodeTypeEnum.EliteBranch or GridFightNodeTypeEnum.Boss)
                {
                    var selectedEncounterIndex = -1;
                    if (BattlePlan != null)
                        for (var i = 0; i < EncounterOptions.Count; i++)
                            if (ReferenceEquals(EncounterOptions[i].BattlePlan, BattlePlan))
                            {
                                selectedEncounterIndex = i;
                                break;
                            }
                    if (EncounterOptions.Count > 0)
                        EncounterOptions = EncounterOptions.Select(option => option with
                        {
                            BattlePlan = option.BattlePlan with
                            {
                                DifficultyAdd = (uint)Math.Min(uint.MaxValue, (ulong)option.BattlePlan.DifficultyAdd + diffAdd),
                            },
                        }).ToList();
                    if (selectedEncounterIndex >= 0)
                        BattlePlan = EncounterOptions[selectedEncounterIndex].BattlePlan;
                    else if (BattlePlan != null)
                        BattlePlan = BattlePlan with
                        {
                            DifficultyAdd = (uint)Math.Min(uint.MaxValue, (ulong)BattlePlan.DifficultyAdd + diffAdd),
                        };
                }
                return new GridFightRewardApplication { Success = true };
            }
            case 349:
            {
                var count = Math.Max(Param(0), 1u);
                var orbId = GameData.GridFightOrbData.ContainsKey(AhaMatryoshkaColorfulOrbId)
                    ? AhaMatryoshkaColorfulOrbId
                    : row.Id == 449 ? 121010u : 121009u;
                return Give(new GridFightRewardEntry(GridFightBonusTypeEnum.Orb, orbId, count));
            }
            case 330:
            case 331:
            {
                var fromCost = AhaGoodsBaseId(row) == 330 ? 3u : 4u;
                var targets = Roles.Where(r => IsEligibleBenchTransformRole(r, excludeAha: false) &&
                    GameData.GridFightRoleBasicInfoData.GetValueOrDefault(r.RoleId)?.Rarity == fromCost &&
                    GetSafeTransformRoleCandidates(fromCost + 1, r.Star).Count > 0).ToList();
                if (targets.Count == 0) return new GridFightRewardApplication();
                var target = targets[Random.Shared.Next(targets.Count)];
                var pool = GetSafeTransformRoleCandidates(fromCost + 1, target.Star);
                if (pool.Count == 0) return new GridFightRewardApplication();
                target.RoleId = Pick(pool);
                return FinalizeAhaRoleTransforms([target]);
            }
            case 336:
                _moonGameSubTraitId = MoonGameRollCallSubTraitId;
                return new GridFightRewardApplication
                {
                    Success = true,
                    RolePropertiesChanged = true,
                };
            case 338:
            {
                var chosen = Pick(RolesOfRarity(Math.Max(Param(0), 5u)).Where(id => !IsAhaRole(id)).ToList());
                if (chosen == 0) return new GridFightRewardApplication();
                var app = Give(Role(chosen, Math.Max(Param(1), 1u)));
                if (app.Success) _investmentNodeCounters[338000u] = chosen;
                return app;
            }
            case 343:
            case 344:
            {
                var bench = Roles.Where(r => IsEligibleBenchTransformRole(r, excludeAha: false)).ToList();
                if (bench.Count == 0) return new GridFightRewardApplication();
                var isPlusOne = AhaGoodsBaseId(row) == 344;
                var transformed = new List<GridFightRoleState>();
                foreach (var member in bench)
                {
                    var curRarity = GameData.GridFightRoleBasicInfoData.GetValueOrDefault(member.RoleId)?.Rarity ?? 1u;
                    var nextRarity = isPlusOne ? Math.Min(5u, curRarity + 1u) : (uint)Random.Shared.Next(1, 6);
                    var pool = GetSafeTransformRoleCandidates(nextRarity, member.Star);
                    if (pool.Count > 0)
                    {
                        member.RoleId = Pick(pool);
                        transformed.Add(member);
                    }
                }
                return transformed.Count == 0 ? new GridFightRewardApplication() : FinalizeAhaRoleTransforms(transformed);
            }
            case 345:
            {
                var bench = Roles.Where(r => IsEligibleBenchTransformRole(r, excludeAha: false)).ToList();
                var entries = new List<GridFightRewardEntry>();
                var removedIds = new List<uint>();
                var unequipped = new List<GridFightEquipmentState>();
                foreach (var member in bench)
                {
                    var rarity = GameData.GridFightRoleBasicInfoData.GetValueOrDefault(member.RoleId)?.Rarity ?? 1u;
                    var projId = rarity <= 1 ? 350108u : rarity <= 3 ? 350105u : 350106u;
                    entries.Add(Item(projId));
                    DestroyDiceFilledOnRole(member);
                    foreach (var eqUid in member.EquippedEquipmentUniqueIds.ToList())
                    {
                        if (Equipments.FirstOrDefault(e => e.UniqueId == eqUid) is { } eq &&
                            unequipped.All(existing => existing.UniqueId != eq.UniqueId))
                            unequipped.Add(eq);
                    }
                    member.EquippedEquipmentUniqueIds.Clear();
                    Roles.Remove(member);
                    removedIds.Add(member.UniqueId);
                }
                RecalculateRoleSwitches();
                var promoted = PromoteOverflowItemsToBench();
                LineupHp = 1;
                var app = entries.Count > 0 ? Give([.. entries]) : new GridFightRewardApplication { Success = true };
                app.RemovedRoleUniqueIds.AddRange(removedIds);
                app.UpdatedEquipments.AddRange(unequipped);
                app.UpdatedForgeItems.AddRange(promoted.ForgeItems);
                app.LineupHpChanged = true;
                app.RolePropertiesChanged = bench.Count > 0 || promoted.Roles.Count > 0;
                return app;
            }
            case 348:
                return Give(Item(47030306));
            case 355:
                return Give(Item(352101));
            case 356:
                return Give(Item(352201));
            case 357:
                return Give(Item(47040306));
            case 459:
                _investmentNodeCounters[459001u] = _investmentNodeCounters.GetValueOrDefault(459001u) + Math.Max(Param(0), 1u);
                _investmentNodeCounters[459002u] = Math.Max(Param(1), 1u);
                return new GridFightRewardApplication { Success = true };
            case 460:
                return Give(new GridFightRewardEntry(GridFightBonusTypeEnum.Item, 99992, Math.Max(Param(0), 1u)));
            case 462:
                _investmentNodeCounters[462001u] = Math.Max(Param(0), 1u);
                _investmentNodeCounters[462002u] = _investmentNodeCounters.GetValueOrDefault(462002u) + Math.Max(Param(1), 1u);
                return new GridFightRewardApplication { Success = true };
            case 463:
            {
                if (!TryFindAha463Target(row, out var left, out var ahaRoleId))
                    return new GridFightRewardApplication();
                left.RoleId = ahaRoleId;
                return FinalizeAhaRoleTransforms([left]);
            }
            case 464:
            {
                if (!TryFindAha464Ingredients(row, out var ingredients, out var targetRoleId, out var targetStar))
                    return new GridFightRewardApplication();
                return SynthesizeAhaFromBenchIngredients(ingredients, targetRoleId, targetStar);
            }
            case 465:
            {
                if (!TryFindAha465Ingredients(row, out var ingredients, out var targetRoleId, out var targetStar))
                    return new GridFightRewardApplication();
                return SynthesizeAhaFromBenchIngredients(ingredients, targetRoleId, targetStar);
            }
            default:
                return new GridFightRewardApplication();
        }
    }

    private GridFightRewardApplication SynthesizeAhaFromBenchIngredients(
        IReadOnlyList<GridFightRoleState> ingredients,
        uint targetRoleId,
        uint targetStar)
    {
        var snapshot = CaptureSeasonTwoRewardState();
        var memberLinksBackup = _memberLinkUniqueIds.ToList();
        var removedIds = new List<uint>(ingredients.Count);
        var unequipped = new List<GridFightEquipmentState>();
        foreach (var member in ingredients)
        {
            DestroyDiceFilledOnRole(member);
            foreach (var eqUid in member.EquippedEquipmentUniqueIds.ToList())
            {
                if (Equipments.FirstOrDefault(e => e.UniqueId == eqUid) is { } eq &&
                    unequipped.All(existing => existing.UniqueId != eq.UniqueId))
                    unequipped.Add(eq);
            }
            member.EquippedEquipmentUniqueIds.Clear();
            Roles.Remove(member);
            _memberLinkUniqueIds.Remove(member.UniqueId);
            removedIds.Add(member.UniqueId);
        }
        RecalculateRoleSwitches();
        var app = ApplySeasonTwoRewards([new GridFightRewardEntry(GridFightBonusTypeEnum.SpecificAvatar, targetRoleId, 1, targetStar)]);
        if (!app.Success)
        {
            RestoreSeasonTwoRewardState(snapshot);
            _memberLinkUniqueIds.Clear();
            _memberLinkUniqueIds.AddRange(memberLinksBackup);
            return new GridFightRewardApplication();
        }
        app.RemovedRoleUniqueIds.AddRange(removedIds);
        app.UpdatedEquipments.AddRange(unequipped);
        app.RolePropertiesChanged = true;
        return app;
    }

    private GridFightRewardApplication FinalizeAhaRoleTransforms(IReadOnlyList<GridFightRoleState> transformed)
    {
        var app = new GridFightRewardApplication { Success = true, RolePropertiesChanged = transformed.Count > 0 };
        var transformedIds = new List<uint>();
        foreach (var role in transformed)
        {
            foreach (var entry in _spotLights.Where(entry => entry.RoleUniqueId == role.UniqueId))
                entry.RoleId = role.RoleId;
            UnequipInvalidEquipmentAfterRoleTransform(role);
            if (!transformedIds.Contains(role.RoleId)) transformedIds.Add(role.RoleId);
        }
        RecalculateRoleSwitches();
        foreach (var roleId in transformedIds)
        {
            var mergeSteps = MergeRoles(roleId);
            if (mergeSteps.Count == 0) continue;
            RecalculateRoleSwitches();
            app.RoleAcquisitions.Add(FinalizeRoleAcquisition(
                new GridFightRoleAcquisitionResult(true, [], mergeSteps, GetFinalMergedRoles(mergeSteps))));
        }
        return app;
    }

    private void OnAhaBattleSettledCore(bool isPerfectFinish, GridFightNodeTypeEnum foughtNodeType)
    {
        if (!IsSeasonTwoRules) return;
        foreach (var buffKey in _investmentNodeCounters.Keys.Where(key => key is >= 35800301u and <= 35800499u).ToList())
            _investmentNodeCounters.Remove(buffKey);
        if (_investmentNodeCounters.Remove(326000u, out var champagneGold) && isPerfectFinish && champagneGold > 0)
            AddGold(champagneGold);
        if (_investmentNodeCounters.Remove(328000u, out var challengeGold) && isPerfectFinish && challengeGold > 0)
            AddGold(challengeGold);
        if (foughtNodeType is GridFightNodeTypeEnum.CampMonster or GridFightNodeTypeEnum.EliteBranch or GridFightNodeTypeEnum.Boss)
        {
            var hadRisk = _investmentNodeCounters.Remove(AhaRiskRewardDifficultyKey);
            _investmentNodeCounters.Remove(AhaRiskRewardBoxesKey, out var riskBoxes);
            _investmentNodeCounters.Remove(AhaRiskRewardRefreshesKey, out var riskRefreshes);
            if (hadRisk && isPerfectFinish)
            {
                if (riskRefreshes > 0) AdjustFreeRefresh(checked((int)riskRefreshes));
                if (riskBoxes > 0)
                {
                    var boxApp = ApplyRewards(
                        [new GridFightRewardEntry(GridFightBonusTypeEnum.Item, SimpleArmamentBoxForgeId, riskBoxes)],
                        allowUnplacedOverride: true);
                    if (boxApp.Success)
                        _augmentNodeEffects.Add(new(327, boxApp, false, false));
                }
            }
        }
    }

    private void OnAhaNodeEntered()
    {
        if (!IsSeasonTwoRules) return;
        _investmentNodeCounters.Remove(459001u);
        _investmentNodeCounters.Remove(462002u);
        if (_investmentNodeCounters.TryGetValue(338000u, out var monopolyRoleId) && monopolyRoleId != 0)
        {
            var app = ApplyRewards([new GridFightRewardEntry(GridFightBonusTypeEnum.SpecificAvatar, monopolyRoleId, 1, 1)]);
            if (app.Success) _augmentNodeEffects.Add(new(338, app, false, false));
        }
    }

    private void OnAhaShopRolePurchased(
        GridFightShopSlot slot,
        List<GridFightRoleState> acquiredRoles,
        List<GridFightRoleMergeStep> mergeSteps)
    {
        if (!IsSeasonTwoRules) return;
        var rarity = GameData.GridFightRoleBasicInfoData.GetValueOrDefault(slot.RoleId)?.Rarity ?? 0;
        if (rarity == 5 && _investmentNodeCounters.TryGetValue(459001u, out var cashbackLeft) && cashbackLeft > 0)
        {
            _investmentNodeCounters[459001u] = cashbackLeft - 1;
            AddGold(_investmentNodeCounters.GetValueOrDefault(459002u, 2u));
        }
        if (_investmentNodeCounters.TryGetValue(462002u, out var dupLeft) && dupLeft > 0 &&
            rarity == _investmentNodeCounters.GetValueOrDefault(462001u, 5u))
        {
            var pos = GetFreeBenchPosition();
            var canMergeFullBench = pos == 0 && CanCopyRoleTriggerFullBenchMerge(slot.RoleId, 1);
            if (pos != 0 || canMergeFullBench)
            {
                _investmentNodeCounters[462002u] = dupLeft - 1;
                var copy = new GridFightRoleState { UniqueId = AllocateEntityUniqueId(), RoleId = slot.RoleId, Star = 1, Position = pos };
                Roles.Add(copy);
                acquiredRoles.Add(copy);
                mergeSteps.AddRange(MergeRoles(slot.RoleId));
            }
        }
    }

    /// <summary>
    ///     Goods 314 / 414: selects unequipped, non-temporary, non-Aha Basic equipment from the bag so
    ///     Aha's worn or Elation-slot equipment is never removed or left dangling.
    /// </summary>
    private GridFightEquipmentState[] GetAhaEquipmentCompletionMaterials()
    {
        var equippedIds = Roles.SelectMany(role => role.EquippedEquipmentUniqueIds).ToHashSet();
        return Equipments.Where(equipment => !equipment.IsRestricted &&
            !equippedIds.Contains(equipment.UniqueId) &&
            !IsEquipmentOnAha(equipment.UniqueId) &&
            !HasElationEquipmentIdentity(equipment) &&
            GameData.GridFightEquipmentData.GetValueOrDefault(equipment.EquipmentId)?.EquipCategory ==
            GridFightEquipCategoryEnum.Basic).ToArray();
    }

    private GridFightRewardApplication ConvertBasicEquipmentForAha(uint count)
    {
        var candidates = GetAhaEquipmentCompletionMaterials();
        if (count == 0 || count > candidates.Length) return new GridFightRewardApplication();

        Random.Shared.Shuffle(candidates);
        var chosenBasics = candidates.Take((int)count).ToList();
        var seasonCrafts = GridFightSeasonScope.Crafts(Season).ToList();
        var plannedCraftIds = new List<uint>(chosenBasics.Count);
        foreach (var material in chosenBasics)
        {
            var recipeMatches = seasonCrafts
                .Where(row => row.CostEquipList.Contains(material.EquipmentId) &&
                              GameData.GridFightEquipmentData.GetValueOrDefault(row.CraftEquipID)?.EquipCategory ==
                                  GridFightEquipCategoryEnum.Craftable)
                .Select(row => row.CraftEquipID)
                .Distinct()
                .ToList();
            var craftId = recipeMatches.Count > 0
                ? recipeMatches[Random.Shared.Next(recipeMatches.Count)]
                : _catalog.RollEquipment(GridFightEquipCategoryEnum.Craftable, 0);
            if (craftId == 0) return new GridFightRewardApplication();
            plannedCraftIds.Add(craftId);
        }

        var snapshot = CaptureSeasonTwoRewardState();
        var application = new GridFightRewardApplication { Success = true };
        for (var i = 0; i < chosenBasics.Count; i++)
        {
            var material = chosenBasics[i];
            if (!TryAddEquipment(plannedCraftIds[i], out var added))
            {
                RestoreSeasonTwoRewardState(snapshot);
                return new GridFightRewardApplication();
            }
            Equipments.Remove(material);
            application.RemovedEquipments.Add(material);
            application.AddedEquipments.Add(added);
        }
        return application;
    }

    private void RefillShopWithRarity(uint rarity)
    {
        var excluded = GetMaxStarExcludedRoleIds();
        var candidates = GetDynamicRoleCandidatesByCost(rarity, excluded)
            .Select(role => role.ID)
            .ToList();
        if (candidates.Count == 0) return;
        _shopLocked = false;
        for (var index = 0; index < Shop.Count; index++)
        {
            var roleId = candidates[Random.Shared.Next(0, candidates.Count)];
            Shop[index] = CreateRoleShopSlot(Shop[index].Index, roleId);
        }
    }
}

public sealed partial class GridFightManager
{
    private string _sentAhaProgress = "";

    /// <summary>
    ///     GridFightUpgradeAhaRarityModifier (GridFightGameItemInfo oneof 448): reports the leading trait's
    ///     total stars against the target as the second 7-cost unlock condition.
    /// </summary>
    private GridFightGameItemInfo? BuildAhaModifierItem(GridFightSession session)
    {
        if (session.AhaModifierUniqueId == 0) return null;
        var modifier = new IDEDIHLMEHL();
        modifier.GridFightTraitInfo.Add(session.GetAhaSevenCostProgress().Select(entry => new GHKEBIOFDHI
        {
            TraitId = entry.TraitId,
            Target = entry.Target,
            Progress = entry.Progress,
        }));
        return new GridFightGameItemInfo
        {
            UniqueId = session.AhaModifierUniqueId,
            Descriptor_ = BuildGameItemDescriptor(GridFightGameItemCategory.HackConsole, GridFightSession.AhaTraitId),
            GEKCCCPGBGJ = modifier,
        };
    }

    private void AppendAhaModifierDiff(GridFightSyncResultData result, GridFightSession session)
    {
        if (BuildAhaModifierItem(session) is not { } item) return;
        var key = string.Join(',', item.GEKCCCPGBGJ.GridFightTraitInfo.Select(entry => $"{entry.TraitId}:{entry.Progress}"));
        if (key == _sentAhaProgress) return;
        _sentAhaProgress = key;
        result.UpdateDynamicList.Add(new GridFightSyncData { GameDataItemInfo = item });
    }
}
