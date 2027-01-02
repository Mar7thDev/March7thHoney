using March7thHoney.Data;
using March7thHoney.Enums.GridFight;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.GridFight;

public sealed class GridFightElationSlotState
{
    public uint PresetEquipmentId { get; set; }
    public uint EquipmentUniqueId { get; set; }
    public bool PresetGranted { get; set; }
}

/// <summary>
///     Season-2 Clara (3005021), Aha (300602), and Elation (2007021) trait mechanics.
///     Upgrade cadence, option pools, and Aha growth thresholds follow the client trait descriptions.
/// </summary>
public sealed partial class GridFightSession
{
    public const uint ClaraTraitId = 300502;
    public const uint ClaraEffectId = 3005021;
    public const uint ClaraRoleId = 110702;
    private const uint ClaraDefaultEnhanceId = 4001;
    private const uint ClaraUltraEnhanceId = 5001;
    private const uint ClaraUltraUpgrades = 5;
    private const int ClaraEarlyUpgrades = 3;
    private const int ClaraOptionCount = 3;
    private static readonly uint[] ClaraModuleEntries = [1001, 2001, 3001];
    private static readonly uint[] ClaraSummonChain = [3001, 3002, 3003, 3004];
    private static readonly uint[] ClaraSummonChainTriggers = [3005, 3006, 3007];

    public const uint AhaTraitId = 300602;
    public const string AhaGrowthSavedValueKey = "GP_Avatar_S2_Aha_00";
    // Role IDs come from GridFightResourceCatalog.AhaGrowthRoleIds / AhaSevenCostRoleId.
    // The 4.7.51+ layout has two star-less tiers (4/5 cost) reaching 5-cost and 7-cost at growth 5.
    // The legacy 3-tier layout (3/4/5 cost) asks growth 9 for the 7-cost tier.
    private static readonly uint[] AhaLegacyTierGrowth = [0, 3, 6];
    private const uint AhaLegacySevenCostGrowth = 9;
    private static readonly uint[] AhaTierGrowth = [0, 5];
    private const uint AhaSevenCostGrowth = 5;
    private const uint AhaMaxGrowth = 5;
    private const int AhaLegacyTierCount = 3;

    public const uint ElationTraitId = 200702;
    public const uint ElationEffectId = 2007021;
    public const uint ElationEquipmentSource = 11;
    public const uint ElationEquipmentWrenchId = 350115;
    private const uint ElationEquipmentAugmentId = 340401;

    private readonly List<(uint EnhanceId, uint Num)> _claraEnhancements = [];
    private bool _claraFielded;
    private uint _claraPendingUpgrades;
    private uint _claraNodesSinceUpgrade;
    private uint _claraUpgradeCount;
    private (uint ChapterId, uint SectionId) _claraNode;
    private uint _ahaGrowth;
    private uint _elationTemplateId;
    private readonly List<GridFightElationSlotState> _elationSlots = [];

    public IReadOnlyList<(uint EnhanceId, uint Num)> ClaraEnhancements => _claraEnhancements;
    public uint AhaGrowth => _ahaGrowth;
    public uint ElationTemplateId => _elationTemplateId;
    public IReadOnlyList<GridFightElationSlotState> ElationSlots => _elationSlots;

    private void InitializeSeasonTwoElation()
    {
        var rows = GridFightSeasonTwoTables.ElationTemplates.Where(row => row.Weight > 0).ToList();
        if (rows.Count == 0) return;
        var roll = Random.Shared.NextInt64(rows.Sum(row => (long)row.Weight));
        var template = rows.First(row => (roll -= row.Weight) < 0);
        _elationTemplateId = template.Id;
        _elationSlots.AddRange(template.PreEquipList.Select(id => new GridFightElationSlotState { PresetEquipmentId = id }));
    }

    // ---------------------------------------------------------------- Clara

    private void RefreshClara(GridFightSeasonTwoChanges changes)
    {
        var fielded = ResolveTraitLayer(ClaraTraitId) > 0;
        if (fielded && !_claraFielded)
        {
            // Clara receives her first upgrade immediately upon being fielded for the first time.
            _claraFielded = true;
            _claraPendingUpgrades++;
            _claraNode = (ChapterId, SectionId);
        }
        if (!fielded || _claraNode == (ChapterId, SectionId)) return;
        _claraNode = (ChapterId, SectionId);
        // The first ClaraEarlyUpgrades upgrades require 1 new node each; subsequent ones require 2.
        _claraNodesSinceUpgrade++;
        var interval = _claraUpgradeCount < ClaraEarlyUpgrades ? 1u : 2u;
        if (_claraNodesSinceUpgrade < interval) return;
        _claraNodesSinceUpgrade = 0;
        _claraPendingUpgrades++;
    }

    private void IssueClaraPending(GridFightSeasonTwoChanges changes)
    {
        if (_claraPendingUpgrades == 0 || ResolveTraitLayer(ClaraTraitId) == 0) return;
        var options = RollClaraOptions();
        if (options.Count == 0)
        {
            _claraPendingUpgrades = 0;
            return;
        }
        StartSeasonTwoPending(GridFightSeasonTwoPendingKind.ClaraEnhance, ClaraTraitId, ClaraEffectId, options, changes);
    }

    private uint ClaraOwned(uint enhanceId) =>
        _claraEnhancements.Where(entry => entry.EnhanceId == enhanceId).Select(entry => entry.Num).FirstOrDefault();

    /// <summary>
    ///     First offer: the three module entries. Later: unobtained rows whose CostCoin is at most the number of
    ///     enhancements already owned in that module, the summon chain only through its link rows, the Ultra once
    ///     after six upgrades, and 4001 as filler.
    /// </summary>
    private List<uint> RollClaraOptions()
    {
        if (_claraEnhancements.Count == 0) return [.. ClaraModuleEntries];
        var ownedByCategory = GridFightSeasonTwoTables.ClaraEnhance
            .GroupBy(row => row.Category)
            .ToDictionary(group => group.Key, group => (uint)group.Count(row => ClaraOwned(row.Id) > 0));
        var pool = GridFightSeasonTwoTables.ClaraEnhance
            .Where(row => row.Id != ClaraDefaultEnhanceId && row.Id != ClaraUltraEnhanceId &&
                          !ClaraSummonChain.Skip(1).Contains(row.Id) &&
                          (row.Limit == 0 || ClaraOwned(row.Id) < row.Limit) &&
                          (ClaraModuleEntries.Contains(row.Id) || ownedByCategory.GetValueOrDefault(row.Category) > 0) &&
                          row.CostCoin <= ownedByCategory.GetValueOrDefault(row.Category))
            .Where(row => !ClaraSummonChainTriggers.Contains(row.Id) || ClaraOwned(ClaraSummonChain[^1]) == 0)
            .Select(row => row.Id)
            .ToList();
        if (_claraUpgradeCount >= 6 && ClaraOwned(ClaraUltraEnhanceId) == 0) pool.Add(ClaraUltraEnhanceId);
        var options = new List<uint>();
        while (options.Count < ClaraOptionCount && pool.Count > 0)
        {
            var id = pool[Random.Shared.Next(pool.Count)];
            pool.Remove(id);
            options.Add(id);
        }
        if (options.Count < ClaraOptionCount) options.Add(ClaraDefaultEnhanceId);
        return options;
    }

    /// <summary>HandlePendingAction 1651 { HAFOKMHCGFM = enhance id } (an index is accepted defensively).</summary>
    public uint SelectClaraEnhance(uint queuePosition, uint value, out bool success)
    {
        success = false;
        if (queuePosition == 0 || !MatchesSeasonTwoPending(GridFightSeasonTwoPendingKind.ClaraEnhance, queuePosition))
            return 0;
        var options = _seasonTwoPending!.Options;
        var enhanceId = options.Contains(value) ? value : value < options.Count ? options[(int)value] : 0;
        if (enhanceId == 0) return 0;

        AddClaraEnhance(enhanceId);
        // Picking a snap-command variant (3005/3006/3007) advances the 3001 -> 3004 chain.
        if (ClaraSummonChainTriggers.Contains(enhanceId))
        {
            var next = ClaraSummonChain.FirstOrDefault(id => ClaraOwned(id) == 0);
            if (next != 0) AddClaraEnhance(next);
        }
        if (enhanceId == ClaraUltraEnhanceId) _claraPendingUpgrades += ClaraUltraUpgrades;
        _claraUpgradeCount++;
        if (_claraPendingUpgrades > 0) _claraPendingUpgrades--;
        success = true;
        return FinishSeasonTwoPending(GridFightSeasonTwoPendingKind.ClaraEnhance);
    }

    private void AddClaraEnhance(uint enhanceId)
    {
        var index = _claraEnhancements.FindIndex(entry => entry.EnhanceId == enhanceId);
        if (index < 0) _claraEnhancements.Add((enhanceId, 1));
        else _claraEnhancements[index] = (enhanceId, _claraEnhancements[index].Num + 1);
    }

    /// <summary>
    ///     4001 (GridFightClaraEnhance ParamList[0] = 0.1): +10% front/back strength per stack on Clara
    ///     in both lobby and battle property maps (permille fixpoint).
    /// </summary>
    internal void ApplyClaraEnhancePropertyScales(IDictionary<uint, uint> properties, GridFightRoleState? role)
    {
        if (!IsSeasonTwoRules || role?.RoleId != ClaraRoleId) return;
        var stacks = ClaraOwned(ClaraDefaultEnhanceId);
        if (stacks == 0) return;
        var bonus = stacks * 100u;
        var frontKey = (uint)March7thHoney.Enums.Avatar.AvatarPropertyTypeEnum.ExtraFrontPowerAddedRatio1;
        var backKey = (uint)March7thHoney.Enums.Avatar.AvatarPropertyTypeEnum.ExtraBackPowerAddedRatio1;
        properties[frontKey] = (properties.TryGetValue(frontKey, out var front) ? front : 0u) + bonus;
        properties[backKey] = (properties.TryGetValue(backKey, out var back) ? back : 0u) + bonus;
    }

    // ---------------------------------------------------------------- Aha

    private IReadOnlyList<uint> AhaGrowthRoleIds => _catalog.AhaGrowthRoleIds;
    private uint AhaSevenCostRoleId => _catalog.AhaSevenCostRoleId;

    /// <summary>The Aha tier the shop sells and special good 346 grants: the cheapest star-less tier; 0 without an Aha.</summary>
    public uint AhaBaseRoleId => AhaGrowthRoleIds.Count > 0 ? AhaGrowthRoleIds[0] : 0;

    /// <summary>The Aha tier the shop should currently offer as Aha upgrades from 4-cost -> 5-cost -> 7-cost.</summary>
    public uint CurrentAhaShopRoleId
    {
        get
        {
            if (!IsSeasonTwoRules || AhaBaseRoleId == 0) return 0;
            var owned = Roles.Where(role => IsAhaRole(role.RoleId))
                .OrderByDescending(role => AhaCost(role.RoleId))
                .FirstOrDefault();
            return owned?.RoleId ?? ResolveAhaTier(AhaBaseRoleId);
        }
    }

    private bool UpgradeAhaShop(uint nextRoleId)
    {
        if (nextRoleId == 0) return false;
        var changed = false;
        foreach (var slot in Shop.Where(slot =>
                     slot.SpecialGoodsId == 0 && slot.ElationItemId == 0 && !slot.SoldOut &&
                     IsAhaRole(slot.RoleId) && slot.RoleId != nextRoleId))
        {
            slot.RoleId = nextRoleId;
            slot.Price = _catalog.GetBuyPrice(nextRoleId, slot.Star);
            changed = true;
        }
        return changed;
    }

    internal bool IsAhaRole(uint roleId) =>
        roleId != 0 && (roleId == AhaSevenCostRoleId || AhaGrowthRoleIds.Contains(roleId));

    internal bool IsStarlessAhaRole(uint roleId) =>
        roleId != 0 && AhaGrowthRoleIds.Contains(roleId);

    private bool UsesLegacyAhaTiers => AhaGrowthRoleIds.Count >= AhaLegacyTierCount;

    /// <summary>Growth threshold at which the star-less tier with this index is reached.</summary>
    private uint AhaTierGrowthAt(int tier)
    {
        var steps = UsesLegacyAhaTiers ? AhaLegacyTierGrowth : AhaTierGrowth;
        return steps[Math.Min(tier, steps.Length - 1)];
    }

    /// <summary>Returns (growth required for the 7-cost tier, growth bar cap; 0 means open-ended).</summary>
    public (uint SevenCostGrowth, uint MaxGrowth) AhaGrowthRule =>
        UsesLegacyAhaTiers ? (AhaLegacySevenCostGrowth, 0u) : (AhaSevenCostGrowth, AhaMaxGrowth);

    /// <summary>Display cost for an Aha tier: its Rarity, or 7 for the seven-price tier.</summary>
    private uint AhaCost(uint roleId) =>
        roleId == AhaSevenCostRoleId ? 7 : GameData.GridFightRoleBasicInfoData.GetValueOrDefault(roleId)?.Rarity ?? 0;

    /// <summary>
    ///     Absorbs duplicate star-less Aha copies into growth and upgrades the keeper's tier on the same unique id.
    ///     Once an Aha reaches the 7-cost tier, other copies become 1-star 7-cost copies and merge normally.
    /// </summary>
    public (IReadOnlyList<GridFightRoleState> Changed, IReadOnlyList<uint> Absorbed, IReadOnlyList<GridFightRoleMergeStep> Merges)
        AbsorbAhaCopies()
    {
        if (!IsSeasonTwoRules) return ([], [], []);
        var ahas = Roles.Where(role => IsAhaRole(role.RoleId)).ToList();
        if (ahas.Count == 0) return ([], [], []);
        var changed = new List<GridFightRoleState>();
        var sevenCostRoleId = AhaSevenCostRoleId;
        if (ahas.Any(role => role.RoleId == sevenCostRoleId))
        {
            foreach (var copy in ahas.Where(role => role.RoleId != sevenCostRoleId))
            {
                copy.RoleId = sevenCostRoleId;
                copy.Star = 1;
                changed.Add(copy);
            }
            var merges = MergeRoles(sevenCostRoleId);
            if (changed.Count > 0 || merges.Count > 0) RecalculateRoleSwitches();
            return (changed, [], merges);
        }

        var tiers = AhaGrowthRoleIds.ToList();
        var maxGrowth = AhaGrowthRule.MaxGrowth;
        var keeper = ahas.OrderByDescending(role => IsActivePosition(role.Position))
            .ThenByDescending(role => tiers.IndexOf(role.RoleId))
            .ThenBy(role => role.UniqueId)
            .First();
        var absorbed = new List<uint>();
        foreach (var copy in ahas.Where(role => role != keeper))
        {
            DestroyDiceFilledOnRole(copy);
            Roles.Remove(copy);
            absorbed.Add(copy.UniqueId);
            _ahaGrowth += (uint)tiers.IndexOf(copy.RoleId) + 1;
            if (maxGrowth != 0) _ahaGrowth = Math.Min(_ahaGrowth, maxGrowth);
        }
        var target = ResolveAhaTier(keeper.RoleId);
        if (target != keeper.RoleId)
        {
            keeper.RoleId = target;
            changed.Add(keeper);
        }
        if (absorbed.Count > 0 && !changed.Contains(keeper)) changed.Add(keeper);
        if (absorbed.Count > 0 || changed.Count > 0) RecalculateRoleSwitches();
        return (changed, absorbed, []);
    }

    private uint ResolveAhaTier(uint current)
    {
        var tiers = AhaGrowthRoleIds;
        var index = tiers.ToList().IndexOf(current);
        if (index < 0) return current;
        if (index == tiers.Count - 1)
            return AhaSevenCostRoleId != 0 && _ahaGrowth >= AhaGrowthRule.SevenCostGrowth && HasAhaSevenCostCondition()
                ? AhaSevenCostRoleId
                : current;
        var reached = index;
        for (var tier = index + 1; tier < tiers.Count; tier++)
            if (_ahaGrowth >= AhaTierGrowthAt(tier))
                reached = tier;
        return tiers[reached];
    }

    /// <summary>7-cost leading-trait star condition: Elation total stars >= 10 or Moon Game total stars >= 12.</summary>
    private bool HasAhaSevenCostCondition() =>
        GetTraitTotalStars(ElationTraitId) >= 10 || GetTraitTotalStars(MoonGameTraitId) >= 12;

    private uint GetTraitTotalStars(uint traitId) =>
        ResolveTraitLayers().TryGetValue(traitId, out var state) ? (uint)state.Members.Sum(role => role.Star) : 0;

    private void ApplyAhaSavedValues(Dictionary<string, uint> values)
    {
        if (IsSeasonTwoRules && _ahaGrowth > 0) values[AhaGrowthSavedValueKey] = _ahaGrowth;
    }

    // ---------------------------------------------------------------- Elation (Aha equipment bar)

    public uint ResolveElationUnlockedSlots()
    {
        var layer = ResolveTraitLayer(ElationTraitId);
        return layer == 0 ? 0 : (uint)GetTraitEffectLayerParams(ElationEffectId, layer).FirstOrDefault();
    }

    public bool IsEquipmentOnAha(uint uniqueId) =>
        uniqueId != 0 && _elationSlots.Any(slot => slot.EquipmentUniqueId == uniqueId);

    private bool CanTransferElationEquipment => IsSeasonTwoRules && ActiveInvestmentIds.Contains(ElationEquipmentAugmentId);

    private static bool IsBasicElationCategory(uint equipmentId) =>
        GameData.GridFightEquipmentData.TryGetValue(equipmentId, out var equipment) &&
        equipment.EquipCategory is GridFightEquipCategoryEnum.Basic or GridFightEquipCategoryEnum.Material or
            GridFightEquipCategoryEnum.Trash;

    public void EnsureElationUnlockedPresets(List<GridFightEquipmentState>? added = null)
    {
        if (!IsSeasonTwoRules) return;
        var unlocked = (int)Math.Min(ResolveElationUnlockedSlots(), (uint)_elationSlots.Count);
        for (var index = 0; index < unlocked; index++)
        {
            var slot = _elationSlots[index];
            if (slot.EquipmentUniqueId != 0)
            {
                slot.PresetGranted = true;
                continue;
            }
            if (!slot.PresetGranted && slot.PresetEquipmentId != 0 &&
                GameData.GridFightEquipmentData.ContainsKey(slot.PresetEquipmentId))
            {
                var preset = CreateElationEquipment(slot.PresetEquipmentId);
                slot.EquipmentUniqueId = preset.UniqueId;
                slot.PresetGranted = true;
                added?.Add(preset);
            }
        }
    }

    private void RefreshElation(GridFightSeasonTwoChanges changes) =>
        EnsureElationUnlockedPresets(changes.AddedEquipments);

    private GridFightEquipmentState CreateElationEquipment(uint equipmentId)
    {
        var equipment = CreateEquipment(equipmentId, ElationEquipmentSource);
        equipment.IsElationEquipment = true;
        return equipment;
    }

    private void ReleaseElationEquipment(GridFightEquipmentState equipment)
    {
        var slot = _elationSlots.FirstOrDefault(candidate => candidate.EquipmentUniqueId == equipment.UniqueId);
        if (slot == null) return;
        slot.EquipmentUniqueId = 0;
        slot.PresetGranted = true;
        MarkElationEquipment(equipment);
    }

    private void RestoreElationEquipmentOwnership()
    {
        foreach (var slot in _elationSlots)
            if (slot.EquipmentUniqueId != 0)
                slot.PresetGranted = true;
        foreach (var equipment in Equipments)
        {
            var onAha = IsEquipmentOnAha(equipment.UniqueId);
            if (!equipment.IsElationEquipment && !onAha && equipment.Source != ElationEquipmentSource) continue;
            equipment.IsElationEquipment = true;
            if (equipment.Source is 0 or 1 or CraftedEquipmentSource or RolledEquipmentSource)
                equipment.Source = ElationEquipmentSource;
            if (!onAha) continue;
            foreach (var role in Roles)
                if (role.EquippedEquipmentUniqueIds.Remove(equipment.UniqueId))
                    RefreshEquipmentTrackCompletionForRole(role);
        }
    }

    public GridFightConsumableUseResult UseElationEquipmentWrench(uint groupId)
    {
        if (!IsSeasonTwoRules || !CanModifyEquipment()) return GridFightConsumableUseResult.Failed;
        var wrench = Consumables.FirstOrDefault(item => item.GroupId == groupId && item.ItemId == ElationEquipmentWrenchId);
        if (wrench == null || wrench.Count == 0) return GridFightConsumableUseResult.Failed;

        var unlocked = (int)Math.Min(ResolveElationUnlockedSlots(), (uint)_elationSlots.Count);
        var detached = new List<GridFightEquipmentState>();
        for (var index = 0; index < unlocked; index++)
        {
            var slot = _elationSlots[index];
            if (slot.EquipmentUniqueId == 0) continue;
            var equipment = Equipments.FirstOrDefault(item => item.UniqueId == slot.EquipmentUniqueId);
            if (equipment == null) continue;
            slot.EquipmentUniqueId = 0;
            slot.PresetGranted = true;
            MarkElationEquipment(equipment);
            if (detached.All(item => item.UniqueId != equipment.UniqueId)) detached.Add(equipment);
        }
        if (detached.Count == 0) return GridFightConsumableUseResult.Failed;
        var inventory = ConsumeConsumable(wrench, true);
        return new GridFightConsumableUseResult(true, ElationEquipmentWrenchId, GridFightConsumeTypeEnum.Remove,
            inventory, [], [], [], null, false, false) { UpdatedEquipments = detached };
    }

    /// <summary>
    ///     DressTo (TraitUpdate 1595 / 8): fills an unlocked empty slot directly, or combines with the first unlocked
    ///     basic-equipment slot into its crafted counterpart.
    /// </summary>
    public GridFightRewardApplication DressElationEquipment(uint uniqueId, out GridFightEquipmentState? consumed)
    {
        consumed = null;
        var failed = new GridFightRewardApplication();
        if (Phase != GridFightSessionPhase.Preparing || HasBlockingPendingSelection) return failed;
        var equipment = Equipments.FirstOrDefault(item => item.UniqueId == uniqueId);
        if (equipment == null || equipment.IsRestricted ||
            (equipment.Source != ElationEquipmentSource && !equipment.IsElationEquipment) ||
            FindEquipmentWearer(uniqueId) != null || IsEquipmentOnAha(uniqueId))
            return failed;
        var unlocked = (int)Math.Min(ResolveElationUnlockedSlots(), (uint)_elationSlots.Count);
        var checkedFirstBasicSlot = false;
        for (var index = 0; index < unlocked; index++)
        {
            var slot = _elationSlots[index];
            if (slot.EquipmentUniqueId == 0 && slot.PresetGranted)
            {
                slot.EquipmentUniqueId = equipment.UniqueId;
                slot.PresetGranted = true;
                MarkElationEquipment(equipment);
                consumed = null;
                var direct = new GridFightRewardApplication { Success = true };
                direct.UpdatedEquipments.Add(equipment);
                return direct;
            }
            if (slot.EquipmentUniqueId != 0)
            {
                var slotEquip = Equipments.FirstOrDefault(item => item.UniqueId == slot.EquipmentUniqueId);
                if (slotEquip == null) continue;
                if (!checkedFirstBasicSlot && IsBasicElationCategory(equipment.EquipmentId) &&
                    IsBasicElationCategory(slotEquip.EquipmentId))
                {
                    checkedFirstBasicSlot = true;
                    var crafted = ResolveCraftedEquipmentId(slotEquip.EquipmentId, equipment.EquipmentId);
                    if (crafted != 0)
                    {
                        var result = CreateElationEquipment(crafted);
                        Equipments.Remove(equipment);
                        Equipments.Remove(slotEquip);
                        slot.EquipmentUniqueId = result.UniqueId;
                        slot.PresetGranted = true;
                        consumed = equipment;
                        var application = new GridFightRewardApplication { Success = true };
                        application.RemovedEquipments.Add(slotEquip);
                        application.AddedEquipments.Add(result);
                        return application;
                    }
                }
                continue;
            }
            if (!slot.PresetGranted && slot.PresetEquipmentId != 0 &&
                !checkedFirstBasicSlot && IsBasicElationCategory(equipment.EquipmentId) &&
                IsBasicElationCategory(slot.PresetEquipmentId))
            {
                checkedFirstBasicSlot = true;
                var crafted = ResolveCraftedEquipmentId(slot.PresetEquipmentId, equipment.EquipmentId);
                if (crafted != 0)
                {
                    var result = CreateElationEquipment(crafted);
                    Equipments.Remove(equipment);
                    slot.EquipmentUniqueId = result.UniqueId;
                    slot.PresetGranted = true;
                    consumed = equipment;
                    var application = new GridFightRewardApplication { Success = true };
                    application.AddedEquipments.Add(result);
                    return application;
                }
            }
        }
        return failed;
    }

    public const uint AhaDelightAugmentId = 240901;
    private const uint AhaDelightElationDamageFixpoint = 400; // GridFightAugment 240901 EffectParamList[0] = 0.4

    public IReadOnlyDictionary<uint, uint> GetElationAdditionalProperties()
    {
        if (!IsSeasonTwoRules || ResolveTraitLayer(ElationTraitId) == 0 ||
            !ActiveInvestmentIds.Contains(AhaDelightAugmentId))
            return new Dictionary<uint, uint>();

        return new Dictionary<uint, uint>
        {
            [(uint)March7thHoney.Enums.Avatar.AvatarPropertyTypeEnum.ExtraAllDamageTypeAddedRatio1] =
                AhaDelightElationDamageFixpoint,
        };
    }

    public IReadOnlyList<(uint EquipmentId, uint UniqueId)> GetElationBattleEquipment()
    {
        var unlocked = (int)Math.Min(ResolveElationUnlockedSlots(), (uint)_elationSlots.Count);
        return _elationSlots.Take(unlocked).Select(slot =>
        {
            var equipment = Equipments.FirstOrDefault(item => item.UniqueId == slot.EquipmentUniqueId);
            if (equipment != null) return (equipment.EquipmentId, equipment.UniqueId);
            return !slot.PresetGranted && slot.PresetEquipmentId != 0 ? (slot.PresetEquipmentId, 0u) : (0u, 0u);
        }).Where(entry => entry.Item1 != 0).ToList();
    }
}

public sealed partial class GridFightManager
{
    private GridFightTraitEffectInfo BuildClaraEffectInfo(GridFightTraitEffectInfo info)
    {
        var session = Session!;
        info.PFEBKFJOGKO = new JBGJFECBCCL();
        info.PFEBKFJOGKO.EMAGFIBLNCJ.Add(session.ClaraEnhancements.Select(entry => new NJGBAAOPAOI
        {
            IGOHOJEJIGP = entry.EnhanceId,
            Num = entry.Num,
        }));
        return info;
    }

    private GridFightTraitEffectInfo? BuildElationEffectInfo(GridFightTraitEffectInfo info)
    {
        var session = Session!;
        var unlocked = session.ResolveElationUnlockedSlots();
        info.IFDICIIOHHI = new HDCJJFDLHIO();
        info.IFDICIIOHHI.POJGKJENENA.Add(session.ElationSlots.Select((slot, index) => new JHCEEAPHHGK
        {
            NHLBAOGCIAN = slot.PresetEquipmentId,
            IsUnlock = index < unlocked,
            ACAPGLCONJH = slot.EquipmentUniqueId,
            Pos = (uint)index,
        }));
        foreach (var (key, value) in session.GetElationAdditionalProperties())
            info.IFDICIIOHHI.AdditionalProperties[key] = value;
        return info;
    }

    private static GridFightPendingAction BuildClaraPendingAction(
        GridFightSession session,
        GridFightSeasonTwoPendingState pending,
        GridFightPendingAction action)
    {
        action.PFEBKFJOGKO = new FOCOJIDPAGO { TraitId = pending.TraitId, EffectId = pending.EffectId };
        action.PFEBKFJOGKO.EGJDILDEAKP.Add(pending.Options);
        return action;
    }

    private static void FillClaraBattleTraitEffect(GridFightSession session, BattleGridFightTraitEffectInfo effect)
    {
        // Clara's enhancements are separate stage-ability MazeBuffs (GetSeasonTwoBattleEffectBuffs).
        // This trait member carries only the Elation equipment bar.
        if (effect.EffectId != GridFightSession.ElationEffectId) return;
        effect.IFDICIIOHHI = new BFMDDFLMAKD();
        effect.IFDICIIOHHI.GridFightEquipmentList.Add(session.GetElationBattleEquipment().Select(entry =>
            new BattleGridFightEquipInfo { GridFightEquipmentId = entry.EquipmentId, UniqueId = entry.UniqueId }));
        foreach (var (key, value) in session.GetElationAdditionalProperties())
            effect.IFDICIIOHHI.AdditionalProperties[key] = value;
    }
}
