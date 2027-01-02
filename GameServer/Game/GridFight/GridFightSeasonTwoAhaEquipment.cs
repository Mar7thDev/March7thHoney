using System.Collections;
using System.Reflection;
using March7thHoney.Data;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.GridFight;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.GridFight;

public enum GridFightElationEquipmentLocation : uint
{
    Bag = 0,
    AhaSlot = 1,
    Worn = 2,
}

public sealed record GridFightElationReforgeState(
    uint TargetEquipmentUniqueId,
    uint GroupId,
    uint TargetValue,
    GridFightElationEquipmentLocation Location,
    uint LocationId);

public sealed partial class GridFightSession
{
    private static readonly Logger AhaEquipLogger = new("GridFightAhaEquip");
    public const uint ElationEquipmentFurnaceId = 350116;
    public const uint ElationEquipmentPrivilegeCardId = 350117;
    public const uint ElationSimpleArmamentBoxId = 99989;
    public const uint ElationBasicEquipmentFirstId = 350201;
    public const uint ElationBasicEquipmentLastId = 350208;
    public const uint ElationEquipmentGoodsId = 1;
    public const uint ElationForgeGoodsId = 2;
    public const uint ElationCraftEquipGoodsId = 3;
    public const uint ElationWrenchGoodsId = 4;
    public const uint ElationFurnaceGoodsId = 5;
    public const uint ElationPrivilegeCardGoodsId = 6;
    public const uint ElationNormalEquipGoodsId = 8;
    public const uint ElationUpgradeGoodsOffset = 10;
    public const uint ElationBasicEquipmentPrice = 6;
    private const int ElationReforgeCandidateCount = 4;

    private GridFightElationReforgeState? _elationReforge;
    public uint ElationReforgeTarget => _elationReforge?.TargetValue ?? 0;

    /// <summary>
    ///     Client GridFightConsumableItemData checks source == 11 (TraitEffectElationLaughPoint) for the three
    ///     Aha equipment consumables (350115/350116/350117).
    /// </summary>
    public static uint GetConsumableWireSource(uint itemId) => itemId switch
    {
        ElationEquipmentWrenchId or ElationEquipmentFurnaceId or ElationEquipmentPrivilegeCardId => ElationEquipmentSource,
        _ => 0u,
    };

    private static bool IsUpgradedElationGoods(uint goodsId) => goodsId > ElationUpgradeGoodsOffset;

    private static uint BaseElationGoodsId(uint goodsId) =>
        goodsId > ElationUpgradeGoodsOffset ? goodsId - ElationUpgradeGoodsOffset : goodsId;

    private bool HasElationEquipmentOnAhaSlots() =>
        _elationSlots.Any(slot => slot.EquipmentUniqueId != 0);

    private bool HasAnyElationEquipmentForReforge() =>
        Equipments.Any(item => !item.IsRestricted &&
                               (HasElationEquipmentIdentity(item) || IsEquipmentOnAha(item.UniqueId)) &&
                               GameData.GridFightEquipmentData.TryGetValue(item.EquipmentId, out var cfg) &&
                               cfg.EquipCategory != GridFightEquipCategoryEnum.Emblem &&
                               cfg.EquipType != GridFightEquipmentTypeEnum.Implants);

    private bool HasUpgradeableElationEquipment() =>
        Equipments.Any(item => !item.IsRestricted &&
                               (HasElationEquipmentIdentity(item) || IsEquipmentOnAha(item.UniqueId)) &&
                               CanUpgradeElationEquipmentByPrivilegeCard(item.EquipmentId));

    private bool CanUpgradeElationEquipmentByPrivilegeCard(uint equipmentId) =>
        GridFightSeasonScope.IsItemInSeason(equipmentId, _catalog.CurrentSeason) &&
        GameData.GridFightEquipmentData.GetValueOrDefault(equipmentId)?.EquipCategory is
            GridFightEquipCategoryEnum.Craftable or GridFightEquipCategoryEnum.Trash &&
        GameData.GridFightEquipUpgradeData.TryGetValue(equipmentId, out var upgrade) &&
        GridFightSeasonScope.IsItemInSeason(upgrade.UpgradeID, _catalog.CurrentSeason) &&
        GameData.GridFightEquipmentData.GetValueOrDefault(upgrade.UpgradeID)?.EquipCategory is
            GridFightEquipCategoryEnum.Radiant or GridFightEquipCategoryEnum.GoldTrash;

    /// <summary>
    ///     Offers GridFightElationGoods (normal 1..8 and upgraded 11..18) in the shop when Elation is active.
    ///     At layer 3+ offers basic equipment; at layer 5+ unlocks the full Aha tool/item pool; at layer 6+
    ///     or with a fielded 4+ cost Aha upgrades the offer to the upgraded variants.
    /// </summary>
    private void ApplyElationEquipmentShopOffer()
    {
        if (!IsSeasonTwoRules || Shop.Count == 0 || _elationSlots.Count == 0) return;
        var elationLayer = ResolveTraitLayer(ElationTraitId);
        if (elationLayer == 0 || ResolveElationUnlockedSlots() == 0) return;

        var legalBasics = Enumerable.Range((int)ElationBasicEquipmentFirstId,
                (int)(ElationBasicEquipmentLastId - ElationBasicEquipmentFirstId + 1))
            .Select(id => (uint)id)
            .Where(GameData.GridFightEquipmentData.ContainsKey)
            .ToList();
        if (legalBasics.Count == 0) return;

        var unlocked = (int)Math.Min(ResolveElationUnlockedSlots(), (uint)_elationSlots.Count);
        var hasUnsynthesizedSlot = false;
        for (var slotIndex = 0; slotIndex < unlocked; slotIndex++)
        {
            var slotState = _elationSlots[slotIndex];
            if (slotState.EquipmentUniqueId != 0)
            {
                var equipment = Equipments.FirstOrDefault(item => item.UniqueId == slotState.EquipmentUniqueId);
                if (equipment != null && IsBasicElationCategory(equipment.EquipmentId))
                {
                    hasUnsynthesizedSlot = true;
                    break;
                }
                continue;
            }
            if (!slotState.PresetGranted && slotState.PresetEquipmentId != 0)
            {
                hasUnsynthesizedSlot = true;
                break;
            }
        }

        var hasFieldedFourPlusAha = Roles.Any(role =>
            IsAhaRole(role.RoleId) && IsActivePosition(role.Position) && AhaCost(role.RoleId) >= 4);
        var isUpgraded = elationLayer >= 6 || hasFieldedFourPlusAha;
        var baseChance = (elationLayer, hasUnsynthesizedSlot) switch
        {
            (>= 6, true) => 0.65,
            (>= 6, false) => 0.45,
            (>= 5, true) => 0.55,
            (>= 5, false) => 0.35,
            (_, true) => 0.45,
            _ => 0.25,
        };
        if (hasFieldedFourPlusAha && baseChance < 0.60)
            baseChance = hasUnsynthesizedSlot ? 0.60 : 0.40;
        if (Shop.Any(slot => slot.SpecialGoodsId != 0))
            baseChance *= 0.4;
        if (Random.Shared.NextDouble() >= baseChance) return;

        var offset = isUpgraded ? ElationUpgradeGoodsOffset : 0u;
        var candidates = new List<(uint GoodsId, uint ItemId, uint Price, int Weight)>();

        uint RollBasic() => legalBasics[Random.Shared.Next(legalBasics.Count)];
        var craftPool = GridFightSeasonScope.Equipment(_catalog.CurrentSeason)
            .Where(row => row.EquipCategory == GridFightEquipCategoryEnum.Craftable &&
                          row.EquipType != GridFightEquipmentTypeEnum.Implants)
            .Select(row => row.ID)
            .Distinct()
            .ToList();

        candidates.Add((ElationEquipmentGoodsId + offset, RollBasic(),
            isUpgraded ? 4u : ElationBasicEquipmentPrice,
            hasUnsynthesizedSlot ? 32 : 16));

        if (elationLayer >= 5)
        {
            if (GameData.GridFightForgeData.ContainsKey(ElationSimpleArmamentBoxId) && GetFreeBenchPosition() != 0)
                candidates.Add((ElationForgeGoodsId + offset, ElationSimpleArmamentBoxId,
                    isUpgraded ? 5u : 6u, 18));

            if (craftPool.Count > 0)
                candidates.Add((ElationCraftEquipGoodsId + offset, craftPool[Random.Shared.Next(craftPool.Count)],
                    isUpgraded ? 9u : 12u, isUpgraded ? 20 : 12));

            if (GameData.GridFightConsumablesData.ContainsKey(ElationEquipmentWrenchId) && HasElationEquipmentOnAhaSlots())
                candidates.Add((ElationWrenchGoodsId + offset, ElationEquipmentWrenchId,
                    isUpgraded ? 0u : 1u, 10));

            if (GameData.GridFightConsumablesData.ContainsKey(ElationEquipmentFurnaceId) && HasAnyElationEquipmentForReforge())
                candidates.Add((ElationFurnaceGoodsId + offset, ElationEquipmentFurnaceId,
                    isUpgraded ? 0u : 1u, 10));

            if (GameData.GridFightConsumablesData.ContainsKey(ElationEquipmentPrivilegeCardId) && HasUpgradeableElationEquipment())
                candidates.Add((ElationPrivilegeCardGoodsId + offset, ElationEquipmentPrivilegeCardId,
                    isUpgraded ? 15u : 20u, isUpgraded ? 9 : 5));

            var normalEquipId = isUpgraded && craftPool.Count > 0
                ? craftPool[Random.Shared.Next(craftPool.Count)]
                : RollBasic();
            candidates.Add((ElationNormalEquipGoodsId + offset, normalEquipId,
                isUpgraded && craftPool.Count > 0 ? 10u : 6u, 10));
        }

        var totalWeight = candidates.Sum(entry => entry.Weight);
        if (totalWeight <= 0) return;
        var roll = Random.Shared.Next(totalWeight);
        var chosen = candidates[0];
        foreach (var entry in candidates)
        {
            if (roll < entry.Weight)
            {
                chosen = entry;
                break;
            }
            roll -= entry.Weight;
        }

        var index = Shop.FindLastIndex(slot => slot.SpecialGoodsId == 0 && slot.ElationItemId == 0);
        if (index < 0) return;
        Shop[index] = new GridFightShopSlot
        {
            Index = Shop[index].Index,
            ElationItemId = chosen.ItemId,
            ElationGoodsId = chosen.GoodsId,
            Price = chosen.Price,
        };
    }

    public bool IsElationEquipmentSlot(uint index) =>
        Shop.FirstOrDefault(slot => slot.Index == index) is
        {
            SpecialGoodsId: 0,
            ElationItemId: not 0,
        };

    public bool IsElationEquipmentPurchase(IReadOnlyList<uint> indices) =>
        indices.Count > 0 &&
        indices.Distinct().Count() == indices.Count &&
        indices.All(index => Shop.FirstOrDefault(slot => slot.Index == index) is
        {
            SoldOut: false,
            SpecialGoodsId: 0,
            ElationItemId: not 0,
        });

    /// <summary>Buys one or more Elation shop goods (all 14 GridFightElationGoods rows) via the shop purchase request.</summary>
    public IReadOnlyList<GridFightElationEquipmentPurchaseResult> BuyElationEquipment(
        IReadOnlyList<uint> indices)
    {
        if (Phase != GridFightSessionPhase.Preparing || HasBlockingPendingSelection ||
            indices.Count == 0 ||
            indices.Distinct().Count() != indices.Count ||
            !indices.All(IsElationEquipmentSlot))
            return [];

        var results = new List<GridFightElationEquipmentPurchaseResult>();
        foreach (var index in indices)
        {
            var slot = Shop.FirstOrDefault(goods => goods.Index == index);
            if (slot == null || slot.SoldOut || slot.ElationItemId == 0) continue;
            if (Gold < slot.Price) break;

            GridFightRewardApplication application;
            switch (BaseElationGoodsId(slot.ElationGoodsId))
            {
                case ElationForgeGoodsId:
                case ElationWrenchGoodsId:
                case ElationFurnaceGoodsId:
                case ElationPrivilegeCardGoodsId:
                {
                    var snapshot = CaptureSeasonTwoRewardState();
                    application = ApplySeasonTwoRewards([
                        new GridFightRewardEntry(GridFightBonusTypeEnum.Item, slot.ElationItemId, 1),
                    ]);
                    if (!application.Success)
                    {
                        RestoreSeasonTwoRewardState(snapshot);
                        continue;
                    }
                    break;
                }
                case ElationNormalEquipGoodsId:
                {
                    if (!GameData.GridFightEquipmentData.ContainsKey(slot.ElationItemId)) continue;
                    var ordinary = CreateEquipment(slot.ElationItemId, 1);
                    application = new GridFightRewardApplication { Success = true };
                    application.AddedEquipments.Add(ordinary);
                    break;
                }
                default:
                {
                    if (!GameData.GridFightEquipmentData.ContainsKey(slot.ElationItemId)) continue;
                    var equipment = CreateElationEquipment(slot.ElationItemId);
                    application = new GridFightRewardApplication { Success = true };
                    application.AddedEquipments.Add(equipment);
                    break;
                }
            }

            if (slot.Price > 0)
            {
                SpendGold(slot.Price);
                application.GoldChanged = true;
            }
            slot.SoldOut = true;
            results.Add(new GridFightElationEquipmentPurchaseResult(
                index, slot.ElationItemId, slot.ElationGoodsId, application));
        }
        return results;
    }

    private GridFightRewardApplication ApplyAhaEquipmentToolGoods(uint goodsId)
    {
        uint[] itemIds = goodsId switch
        {
            350 => [ElationEquipmentWrenchId],
            450 => [ElationEquipmentWrenchId, ElationEquipmentFurnaceId],
            351 => [ElationEquipmentFurnaceId],
            451 => [ElationEquipmentFurnaceId, 350103],
            352 => [ElationEquipmentPrivilegeCardId],
            452 => [ElationEquipmentPrivilegeCardId, ElationSimpleArmamentBoxId],
            _ => [],
        };
        if (itemIds.Length == 0) return new GridFightRewardApplication();

        var snapshot = CaptureSeasonTwoRewardState();
        var application = ApplySeasonTwoRewards(itemIds.Select(id =>
            new GridFightRewardEntry(GridFightBonusTypeEnum.Item, id, 1)).ToArray());
        if (!application.Success) RestoreSeasonTwoRewardState(snapshot);
        return application;
    }

    private static bool HasElationEquipmentIdentity(GridFightEquipmentState equipment) =>
        equipment.IsElationEquipment || equipment.Source == ElationEquipmentSource;

    private static void MarkElationEquipment(GridFightEquipmentState equipment)
    {
        equipment.IsElationEquipment = true;
        equipment.Source = ElationEquipmentSource;
    }

    /// <summary>
    ///     Resolves an Aha equipment tool target by its exact equipment unique id.
    ///     Supports unlocked Aha slots, detached/shop items in the bag, and worn items under augment 340401.
    /// </summary>
    private bool TryResolveElationToolTarget(
        uint equipmentUniqueId,
        out GridFightEquipmentState equipment,
        out GridFightElationEquipmentLocation location,
        out uint locationId)
    {
        equipment = null!;
        location = GridFightElationEquipmentLocation.Bag;
        locationId = 0;
        if (equipmentUniqueId == 0) return false;
        var found = Equipments.FirstOrDefault(item => item.UniqueId == equipmentUniqueId);
        if (found == null || found.IsRestricted) return false;
        if (!HasElationEquipmentIdentity(found) && !IsEquipmentOnAha(found.UniqueId)) return false;
        var slotOwners = 0;
        var slotIndex = -1;
        for (var index = 0; index < _elationSlots.Count; index++)
        {
            if (_elationSlots[index].EquipmentUniqueId != found.UniqueId) continue;
            slotOwners++;
            slotIndex = index;
        }
        if (slotOwners > 1) return false;
        var wearer = FindEquipmentWearer(found.UniqueId);
        if (slotIndex >= 0)
        {
            if (wearer != null) return false;
            var unlocked = (int)Math.Min(ResolveElationUnlockedSlots(), (uint)_elationSlots.Count);
            if (slotIndex >= unlocked) return false;
            equipment = found;
            location = GridFightElationEquipmentLocation.AhaSlot;
            locationId = (uint)slotIndex;
            return true;
        }
        equipment = found;
        if (wearer != null)
        {
            location = GridFightElationEquipmentLocation.Worn;
            locationId = wearer.UniqueId;
        }
        return true;
    }

    private bool TryReplaceElationToolEquipment(
        GridFightEquipmentState oldEquipment,
        uint replacementEquipmentId,
        GridFightElationEquipmentLocation location,
        uint locationId,
        out GridFightEquipmentState replacement,
        out IReadOnlyList<GridFightRoleState> updatedRoles)
    {
        replacement = null!;
        updatedRoles = [];
        if (location == GridFightElationEquipmentLocation.AhaSlot)
        {
            if (locationId >= (uint)_elationSlots.Count) return false;
            var slot = _elationSlots[(int)locationId];
            if (slot.EquipmentUniqueId != oldEquipment.UniqueId) return false;
            replacement = CreateElationEquipment(replacementEquipmentId);
            Equipments.Remove(oldEquipment);
            slot.EquipmentUniqueId = replacement.UniqueId;
            slot.PresetGranted = true;
            return true;
        }
        if (location == GridFightElationEquipmentLocation.Worn)
        {
            var wearer = Roles.FirstOrDefault(role => role.UniqueId == locationId);
            if (wearer == null || !wearer.EquippedEquipmentUniqueIds.Contains(oldEquipment.UniqueId)) return false;
            if (IsDiceEquipment(oldEquipment.EquipmentId)) DestroyDiceFilledOnRole(wearer);
            var index = wearer.EquippedEquipmentUniqueIds.IndexOf(oldEquipment.UniqueId);
            if (index < 0) return false;
            replacement = CreateElationEquipment(replacementEquipmentId);
            Equipments.Remove(oldEquipment);
            wearer.EquippedEquipmentUniqueIds[index] = replacement.UniqueId;
            if (IsDiceEquipment(replacement.EquipmentId))
                ApplyDiceEquipmentToRole(wearer);
            RefreshEquipmentTrackCompletionForRole(wearer);
            updatedRoles = [wearer];
            return true;
        }
        replacement = CreateElationEquipment(replacementEquipmentId);
        Equipments.Remove(oldEquipment);
        return true;
    }

    private bool CanDressElationReplacement(
        GridFightRoleState role,
        uint replacementEquipmentId,
        IReadOnlyList<GridFightEquipmentState> remaining)
    {
        if (!GameData.GridFightEquipmentData.TryGetValue(replacementEquipmentId, out var config)) return false;
        if (config.EquipType == GridFightEquipmentTypeEnum.Implants && IsBenchPosition(role.Position)) return false;
        var normalEquipped = remaining
            .Where(candidate => GameData.GridFightEquipmentData.TryGetValue(candidate.EquipmentId, out var existing) &&
                                existing.EquipType != GridFightEquipmentTypeEnum.Implants)
            .ToList();
        if (config.EquipType != GridFightEquipmentTypeEnum.Implants && normalEquipped.Count >= NormalEquipmentSlotCount)
            return false;
        var roleTraits = ResolveRoleTraitIds(role);
        return config.DressRule switch
        {
            GridFightEquipDressTypeEnum.DressRuleNotUnique => true,
            GridFightEquipDressTypeEnum.DressRuleUnique =>
                remaining.All(candidate => candidate.EquipmentId != replacementEquipmentId),
            GridFightEquipDressTypeEnum.DressRuleAllSlotEmpty => normalEquipped.Count == 0,
            GridFightEquipDressTypeEnum.DressRuleLeader => role.Position == 1,
            GridFightEquipDressTypeEnum.DressRuleTraitOnly =>
                config.DressRuleParamList.Any(roleTraits.Contains),
            GridFightEquipDressTypeEnum.DressRuleUniqueAndExclusiveTrait =>
                remaining.All(candidate => candidate.EquipmentId != replacementEquipmentId) &&
                config.DressRuleParamList.All(traitId => !roleTraits.Contains(traitId)),
            GridFightEquipDressTypeEnum.DressRuleRoleOnly => config.DressRuleParamList.Contains(role.RoleId),
            _ => false,
        };
    }

    /// <summary>
    ///     350117: replaces the target Aha craftable/trash equipment with its configured privileged counterpart.
    /// </summary>
    public GridFightConsumableUseResult UseElationEquipmentPrivilegeCard(uint groupId, uint targetEquipmentUniqueId)
    {
        if (!IsSeasonTwoRules || !CanModifyEquipment()) return GridFightConsumableUseResult.Failed;
        var card = Consumables.FirstOrDefault(item =>
            item.GroupId == groupId && item.ItemId == ElationEquipmentPrivilegeCardId && item.Count > 0);
        if (card == null ||
            !TryResolveElationToolTarget(targetEquipmentUniqueId, out var equipment, out var location, out var locationId))
            return GridFightConsumableUseResult.Failed;
        if (!CanUpgradeElationEquipmentByPrivilegeCard(equipment.EquipmentId) ||
            !GameData.GridFightEquipUpgradeData.TryGetValue(equipment.EquipmentId, out var upgrade))
            return GridFightConsumableUseResult.Failed;
        if (location == GridFightElationEquipmentLocation.Worn)
        {
            var ownerRole = Roles.FirstOrDefault(role => role.UniqueId == locationId);
            if (ownerRole == null) return GridFightConsumableUseResult.Failed;
            var remaining = GetEquippedEquipment(ownerRole)
                .Where(item => item.UniqueId != equipment.UniqueId)
                .ToList();
            if (!CanDressElationReplacement(ownerRole, upgrade.UpgradeID, remaining))
                return GridFightConsumableUseResult.Failed;
        }

        var previousMaxActiveRoles = MaxActiveRoles;
        if (!TryReplaceElationToolEquipment(equipment, upgrade.UpgradeID, location, locationId,
                out var upgraded, out var updatedRoles))
            return GridFightConsumableUseResult.Failed;
        var inventory = ConsumeConsumable(card, true);
        RecalculateRoleSwitches();
        return new GridFightConsumableUseResult(true, ElationEquipmentPrivilegeCardId,
            GridFightConsumeTypeEnum.Upgrade, inventory, [equipment], [upgraded], updatedRoles, null, false,
            previousMaxActiveRoles != MaxActiveRoles);
    }

    /// <summary>350116: opens the shared Elation reforge four-choice pending action.</summary>
    public GridFightConsumableUseResult UseElationEquipmentFurnace(uint groupId, uint targetEquipmentUniqueId)
    {
        if (!StartElationEquipmentReforge(groupId, targetEquipmentUniqueId))
            return GridFightConsumableUseResult.Failed;
        return new GridFightConsumableUseResult(true, ElationEquipmentFurnaceId, GridFightConsumeTypeEnum.Roll,
            null, [], [], [], null, false, false)
        {
            ElationReforgeStarted = true,
        };
    }

    public bool StartElationEquipmentReforge(uint groupId, uint targetEquipmentUniqueId)
    {
        if (!IsSeasonTwoRules || !CanModifyEquipment() || HasPendingSelection)
            return false;

        var furnace = Consumables.FirstOrDefault(item =>
            item.GroupId == groupId && item.ItemId == ElationEquipmentFurnaceId && item.Count > 0);
        if (furnace == null ||
            !TryResolveElationToolTarget(targetEquipmentUniqueId, out var equipment, out var location, out var locationId) ||
            !GridFightSeasonScope.IsItemInSeason(equipment.EquipmentId, _catalog.CurrentSeason) ||
            !GameData.GridFightEquipmentData.TryGetValue(equipment.EquipmentId, out var equipExcel) ||
            equipExcel.EquipCategory == GridFightEquipCategoryEnum.Emblem ||
            equipExcel.EquipType == GridFightEquipmentTypeEnum.Implants)
            return false;

        var wornWearer = location == GridFightElationEquipmentLocation.Worn
            ? Roles.FirstOrDefault(role => role.UniqueId == locationId)
            : null;
        if (location == GridFightElationEquipmentLocation.Worn && wornWearer == null)
            return false;
        var wornRemaining = wornWearer == null
            ? null
            : GetEquippedEquipment(wornWearer)
                .Where(item => item.UniqueId != equipment.UniqueId)
                .ToList();

        var candidates = GridFightSeasonScope.Equipment(_catalog.CurrentSeason)
            .Where(row => row.EquipCategory == equipExcel.EquipCategory &&
                          row.EquipCategory != GridFightEquipCategoryEnum.Emblem &&
                          row.EquipType != GridFightEquipmentTypeEnum.Implants &&
                          row.ID != equipment.EquipmentId &&
                          (wornWearer == null ||
                           CanDressElationReplacement(wornWearer, row.ID, wornRemaining!)))
            .Select(row => row.ID)
            .Distinct()
            .ToList();
        if (candidates.Count == 0) return false;

        var selected = new List<uint>(ElationReforgeCandidateCount);
        while (selected.Count < ElationReforgeCandidateCount && candidates.Count > 0)
        {
            var pick = Random.Shared.Next(0, candidates.Count);
            selected.Add(candidates[pick]);
            candidates.RemoveAt(pick);
        }

        _elationReforge = new GridFightElationReforgeState(
            equipment.UniqueId, groupId, equipment.UniqueId, location, locationId);
        StartSeasonTwoPending(GridFightSeasonTwoPendingKind.ElationReforge, ElationTraitId, ElationEffectId,
            selected, new GridFightSeasonTwoChanges());
        return true;
    }

    public GridFightConsumableUseResult CompleteElationEquipmentReforge(
        uint queuePosition,
        uint selection,
        out uint finishedQueuePosition)
    {
        finishedQueuePosition = 0;
        if (!IsSeasonTwoRules || Phase != GridFightSessionPhase.Preparing || _elationReforge == null ||
            !MatchesSeasonTwoPending(GridFightSeasonTwoPendingKind.ElationReforge, queuePosition) ||
            _seasonTwoPending == null)
            return GridFightConsumableUseResult.Failed;

        uint chosenEquipmentId;
        if (_seasonTwoPending.Options.Contains(selection))
            chosenEquipmentId = selection;
        else if (selection < (uint)_seasonTwoPending.Options.Count)
            chosenEquipmentId = _seasonTwoPending.Options[(int)selection];
        else
            return GridFightConsumableUseResult.Failed;

        var reforge = _elationReforge;
        var furnace = Consumables.FirstOrDefault(item =>
            item.GroupId == reforge.GroupId && item.ItemId == ElationEquipmentFurnaceId && item.Count > 0);
        if (furnace == null ||
            !TryResolveElationToolTarget(reforge.TargetEquipmentUniqueId, out var oldEquipment, out var location,
                out var locationId) ||
            location != reforge.Location || locationId != reforge.LocationId)
            return GridFightConsumableUseResult.Failed;
        if (!GridFightSeasonScope.IsItemInSeason(chosenEquipmentId, _catalog.CurrentSeason) ||
            !GameData.GridFightEquipmentData.TryGetValue(chosenEquipmentId, out var chosenConfig) ||
            chosenConfig.EquipCategory == GridFightEquipCategoryEnum.Emblem ||
            chosenConfig.EquipType == GridFightEquipmentTypeEnum.Implants ||
            chosenEquipmentId == oldEquipment.EquipmentId)
            return GridFightConsumableUseResult.Failed;
        if (location == GridFightElationEquipmentLocation.Worn)
        {
            var wornWearer = Roles.FirstOrDefault(role => role.UniqueId == locationId);
            if (wornWearer == null) return GridFightConsumableUseResult.Failed;
            var wornRemaining = GetEquippedEquipment(wornWearer)
                .Where(item => item.UniqueId != oldEquipment.UniqueId)
                .ToList();
            if (!CanDressElationReplacement(wornWearer, chosenEquipmentId, wornRemaining))
                return GridFightConsumableUseResult.Failed;
        }

        var previousMaxActiveRoles = MaxActiveRoles;
        if (!TryReplaceElationToolEquipment(oldEquipment, chosenEquipmentId, location, locationId,
                out var replacement, out var updatedRoles))
            return GridFightConsumableUseResult.Failed;
        var inventory = ConsumeConsumable(furnace, true);
        _elationReforge = null;
        finishedQueuePosition = FinishSeasonTwoPending(GridFightSeasonTwoPendingKind.ElationReforge);
        RecalculateRoleSwitches();
        return new GridFightConsumableUseResult(true, ElationEquipmentFurnaceId,
            GridFightConsumeTypeEnum.Roll, inventory, [oldEquipment], [replacement], updatedRoles, null, false,
            previousMaxActiveRoles != MaxActiveRoles);
    }

    private const int AhaDelightBasicChoiceCount = 4;
    private const uint AhaDelightActiveQueueCounterKey = 24090100u;
    private const uint AhaDelightPendingChoiceCounterKey = 24090101u;
    private const uint AhaDelightDismantledSlotsCounterKey = 24090102u;

    internal void ScheduleAhaDelightEquipmentChoice()
    {
        if (!IsSeasonTwoRules ||
            _investmentNodeCounters.GetValueOrDefault(AhaDelightAugmentId) != 0 ||
            _investmentNodeCounters.ContainsKey(AhaDelightActiveQueueCounterKey))
            return;
        _investmentNodeCounters[AhaDelightPendingChoiceCounterKey] = 1;
    }

    internal bool IsAhaDelightRecommendationQueue(uint queuePosition) =>
        _investmentNodeCounters.TryGetValue(AhaDelightActiveQueueCounterKey, out var activeQueue) &&
        activeQueue == queuePosition;

    private bool TryStartAhaDelightChoice(GridFightSeasonTwoChanges changes)
    {
        if (!TryFlushDeferredAhaDelightChoice()) return false;
        changes.PendingStarted = true;
        return true;
    }

    internal bool TryFlushDeferredAhaDelightChoice()
    {
        if (_investmentNodeCounters.GetValueOrDefault(AhaDelightPendingChoiceCounterKey) == 0)
            return false;

        if (!IsSeasonTwoRules ||
            !ActiveInvestmentIds.Contains(AhaDelightAugmentId) ||
            _investmentNodeCounters.GetValueOrDefault(AhaDelightAugmentId) != 0 ||
            _investmentNodeCounters.ContainsKey(AhaDelightActiveQueueCounterKey))
        {
            _investmentNodeCounters.Remove(AhaDelightPendingChoiceCounterKey);
            return false;
        }

        if (Phase != GridFightSessionPhase.Preparing || HasPendingSelection)
        {
            _investmentNodeCounters[AhaDelightPendingChoiceCounterKey] = 1;
            return false;
        }

        var candidates = RollAhaDelightBasicEquipmentChoices();
        if (candidates.Count == 0)
        {
            _investmentNodeCounters.Remove(AhaDelightPendingChoiceCounterKey);
            return false;
        }

        EquipmentRecommendation = new GridFightEquipmentRecommendationState(PendingQueuePosition, 0, candidates);
        _investmentNodeCounters[AhaDelightActiveQueueCounterKey] = PendingQueuePosition;
        _investmentNodeCounters.Remove(AhaDelightPendingChoiceCounterKey);
        return true;
    }

    private List<uint> RollAhaDelightBasicEquipmentChoices()
    {
        var pool = GridFightSeasonTwoTables.ElationTemplates
            .Where(row => row.PreEquipList.Length > 0 && row.PreEquipList.All(id => id == row.PreEquipList[0]))
            .Select(row => row.PreEquipList[0])
            .Distinct()
            .Where(id => GameData.GridFightEquipmentData.TryGetValue(id, out var eq) &&
                         eq.EquipCategory == GridFightEquipCategoryEnum.Basic)
            .ToList();

        var choiceCount = ResolveAhaDelightChoiceCount();
        var selected = new List<uint>(Math.Min(choiceCount, pool.Count));
        while (selected.Count < choiceCount && pool.Count > 0)
        {
            var pick = Random.Shared.Next(0, pool.Count);
            selected.Add(pool[pick]);
            pool.RemoveAt(pick);
        }
        return selected;
    }

    private static readonly PropertyInfo? AhaDelightEffectParamListProperty =
        typeof(GridFightAugmentExcel).GetProperty("EffectParamList");

    private static int ResolveAhaDelightChoiceCount()
    {
        if (GameData.GridFightAugmentData.TryGetValue(AhaDelightAugmentId, out var aug) &&
            AhaDelightEffectParamListProperty?.GetValue(aug) is IEnumerable list)
        {
            double? second = null;
            var index = 0;
            foreach (var item in list)
            {
                if (index++ != 1) continue;
                second = item switch
                {
                    GridFightRatioValue ratio => ratio.Value,
                    double d => d,
                    float f => f,
                    int i => i,
                    uint u => u,
                    decimal m => (double)m,
                    _ => item?.GetType().GetProperty("Value")?.GetValue(item) is IConvertible c
                        ? c.ToDouble(System.Globalization.CultureInfo.InvariantCulture)
                        : double.NaN,
                };
                break;
            }
            if (second is { } count && count >= 1)
                return (int)Math.Round(count);
        }
        return AhaDelightBasicChoiceCount;
    }

    internal GridFightRewardApplication CompleteAhaDelightEquipmentChoice(uint chosenEquipmentId)
    {
        var app = new GridFightRewardApplication { Success = true, SourceItemId = AhaDelightAugmentId };
        DismantleAhaEquipmentForAhaDelight(app);

        var dismantledMask = _investmentNodeCounters.GetValueOrDefault(AhaDelightDismantledSlotsCounterKey);
        _investmentNodeCounters[AhaDelightAugmentId] = chosenEquipmentId;
        _investmentNodeCounters.Remove(AhaDelightActiveQueueCounterKey);
        _investmentNodeCounters.Remove(AhaDelightPendingChoiceCounterKey);
        _investmentNodeCounters.Remove(AhaDelightDismantledSlotsCounterKey);

        var uniformTemplate = GridFightSeasonTwoTables.ElationTemplates.FirstOrDefault(row =>
            row.PreEquipList.Length > 0 && row.PreEquipList.All(id => id == chosenEquipmentId));
        if (uniformTemplate != null)
            _elationTemplateId = uniformTemplate.Id;

        var unlocked = (int)Math.Min(ResolveElationUnlockedSlots(), (uint)_elationSlots.Count);
        for (var index = 0; index < _elationSlots.Count; index++)
        {
            var slot = _elationSlots[index];
            slot.PresetEquipmentId = chosenEquipmentId;

            if (slot.EquipmentUniqueId != 0)
            {
                var existing = Equipments.FirstOrDefault(item => item.UniqueId == slot.EquipmentUniqueId);
                if (existing == null)
                {
                    slot.EquipmentUniqueId = 0;
                    slot.PresetGranted = false;
                }
                else if (existing.EquipmentId != chosenEquipmentId &&
                         GameData.GridFightEquipmentData.TryGetValue(existing.EquipmentId, out var existingRow) &&
                         existingRow.EquipCategory == GridFightEquipCategoryEnum.Basic)
                {
                    Equipments.Remove(existing);
                    app.RemovedEquipments.Add(existing);
                    if (index < unlocked)
                    {
                        var replacement = CreateElationEquipment(chosenEquipmentId);
                        slot.EquipmentUniqueId = replacement.UniqueId;
                        slot.PresetGranted = true;
                        app.AddedEquipments.Add(replacement);
                    }
                    else
                    {
                        slot.EquipmentUniqueId = 0;
                        slot.PresetGranted = false;
                    }
                }
                else
                {
                    slot.PresetGranted = true;
                }
            }

            if (slot.EquipmentUniqueId == 0)
            {
                if ((dismantledMask & (1u << index)) != 0)
                    slot.PresetGranted = false;

                if (index < unlocked && !slot.PresetGranted &&
                    GameData.GridFightEquipmentData.ContainsKey(chosenEquipmentId))
                {
                    var materialized = CreateElationEquipment(chosenEquipmentId);
                    slot.EquipmentUniqueId = materialized.UniqueId;
                    slot.PresetGranted = true;
                    app.AddedEquipments.Add(materialized);
                }
            }
        }

        RecalculateRoleSwitches();
        return app;
    }

    private void DismantleAhaEquipmentForAhaDelight(GridFightRewardApplication? targetApplication)
    {
        if (!IsSeasonTwoRules) return;
        var removed = new List<GridFightEquipmentState>();
        var added = new List<GridFightEquipmentState>();
        var dismantledMask = _investmentNodeCounters.GetValueOrDefault(AhaDelightDismantledSlotsCounterKey);
        for (var slotIndex = 0; slotIndex < _elationSlots.Count; slotIndex++)
        {
            var slot = _elationSlots[slotIndex];
            if (slot.EquipmentUniqueId == 0) continue;
            var equipped = Equipments.FirstOrDefault(item => item.UniqueId == slot.EquipmentUniqueId);
            if (equipped == null || !GameData.GridFightEquipmentData.TryGetValue(equipped.EquipmentId, out var equipExcel))
                continue;
            if (equipExcel.EquipCategory == GridFightEquipCategoryEnum.Basic)
                continue;

            var lookupId = equipped.EquipmentId;
            if (equipExcel.EquipCategory == GridFightEquipCategoryEnum.Radiant &&
                GameData.GridFightEquipUpgradeData.Values.FirstOrDefault(row => row.UpgradeID == lookupId) is { } upgrade)
            {
                lookupId = upgrade.PreID;
            }

            var recipe = GridFightSeasonScope.Crafts(Season)
                .OrderBy(row => row.CraftID)
                .FirstOrDefault(row => row.CraftEquipID == lookupId);
            var returnedId = recipe?.CostEquipList.FirstOrDefault(id => id != slot.PresetEquipmentId) ?? 0;
            if (returnedId == 0)
                returnedId = recipe?.CostEquipList.FirstOrDefault() ?? 0;
            if (returnedId == 0 || !GameData.GridFightEquipmentData.ContainsKey(returnedId))
            {
                AhaEquipLogger.Warn($"AhaDelight (240901) skipped dismantling slot {slotIndex} equipment {equipped.EquipmentId} " +
                                    $"(lookup={lookupId}, season={Season}): missing craft recipe or valid component.");
                continue;
            }

            Equipments.Remove(equipped);
            slot.EquipmentUniqueId = 0;
            slot.PresetGranted = true;
            dismantledMask |= 1u << slotIndex;
            var returned = CreateEquipment(returnedId, CraftedEquipmentSource);
            removed.Add(equipped);
            added.Add(returned);
        }

        if (dismantledMask != 0)
            _investmentNodeCounters[AhaDelightDismantledSlotsCounterKey] = dismantledMask;

        if (removed.Count == 0 && added.Count == 0) return;
        RecalculateRoleSwitches();
        if (targetApplication != null)
        {
            targetApplication.RemovedEquipments.AddRange(removed);
            targetApplication.AddedEquipments.AddRange(added);
        }
        else
        {
            var app = new GridFightRewardApplication { Success = true, SourceItemId = 240901 };
            app.RemovedEquipments.AddRange(removed);
            app.AddedEquipments.AddRange(added);
            _augmentNodeEffects.Add(new GridFightAugmentEffectResult(240901, app, false, false));
        }
    }
}
