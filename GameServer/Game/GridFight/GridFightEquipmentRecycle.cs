using March7thHoney.Data;
using March7thHoney.Enums.GridFight;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.GridFight;

public sealed record GridFightEquipmentRecycleResult(
    GridFightEquipmentState Equipment,
    GridFightRoleState? Wearer,
    bool PopulationChanged,
    bool BackCellsChanged);

public sealed partial class GridFightSession
{
    /// <summary>
    ///     Unified equipment sell price (GridFightEquipmentInfo.MCGHFJCBBMK).
    ///     Basic = 1, Craftable / Emblem / Crown = 2, Radiant = 4.
    ///     Aha (Elation) equipment is sellable at its base price once in the bag (not on an Aha slot without
    ///     augment 340401); augment 340401 unlocks direct Aha-slot selling and adds +2 gold.
    ///     Ordinary equipment is sellable only with augment 304701/304702 at its base price.
    /// </summary>
    public uint GetEquipmentSellPrice(GridFightEquipmentState equipment)
    {
        if (!IsSeasonTwoRules || equipment.IsRestricted ||
            !GameData.GridFightEquipmentData.TryGetValue(equipment.EquipmentId, out var config))
            return 0u;

        var basePrice = config.EquipCategory switch
        {
            GridFightEquipCategoryEnum.Basic => 1u,
            GridFightEquipCategoryEnum.Craftable or
                GridFightEquipCategoryEnum.Emblem or
                GridFightEquipCategoryEnum.Crown => 2u,
            GridFightEquipCategoryEnum.Radiant => 4u,
            _ => 0u,
        };
        if (basePrice == 0) return 0u;

        var onAha = IsEquipmentOnAha(equipment.UniqueId);
        var isElation = HasElationEquipmentIdentity(equipment) || onAha;
        if (isElation)
        {
            if (onAha && !CanTransferElationEquipment) return 0u;
            return basePrice + (CanTransferElationEquipment ? 2u : 0u);
        }

        var hasLiquidation = ActiveInvestmentIds.Contains(304701) || ActiveInvestmentIds.Contains(304702);
        return hasLiquidation ? basePrice : 0u;
    }

    public GridFightEquipmentRecycleResult? RecycleEquipment(uint uniqueId)
    {
        if (!CanModifyEquipment() || !IsSeasonTwoRules) return null;

        var index = Equipments.FindIndex(item => item.UniqueId == uniqueId);
        if (index < 0) return null;
        var equipment = Equipments[index];
        var sellPrice = GetEquipmentSellPrice(equipment);
        if (sellPrice == 0) return null;
        var wearer = FindEquipmentWearer(uniqueId);

        var previousPopulation = MaxActiveRoles;
        var previousBackCells = OffFieldMaxCount;
        Equipments.RemoveAt(index);
        var populationChanged = previousPopulation != MaxActiveRoles;
        var backCellsChanged = previousBackCells != OffFieldMaxCount;
        var lastPosition = LastUnlockedBackPosition();
        bool InClosedCell(uint position) => IsBackPosition(position) && position > lastPosition;
        if ((populationChanged && CountPopulationRoles(Roles.Select(role => (role.UniqueId, role.Position))) > MaxActiveRoles) ||
            (backCellsChanged && (Roles.Any(role => InClosedCell(role.Position)) ||
                                  InClosedCell(PepeNpc?.Position ?? 0) ||
                                  InClosedCell(AstaDogNpc?.Position ?? 0) ||
                                  OwlbertNpcs.Any(npc => InClosedCell(npc.Position)))))
        {
            Equipments.Insert(index, equipment);
            return null;
        }

        if (wearer != null)
        {
            wearer.EquippedEquipmentUniqueIds.Remove(uniqueId);
            if (IsDiceEquipment(equipment.EquipmentId))
                DestroyDiceFilledOnRole(wearer);
            RefreshEquipmentTrackCompletionForRole(wearer);
        }

        ReleaseElationEquipment(equipment);
        AddGold(sellPrice);
        RecalculateRoleSwitches();
        return new GridFightEquipmentRecycleResult(equipment, wearer, populationChanged, backCellsChanged);
    }
}

public sealed partial class GridFightManager
{
    public GridFightSyncUpdateResultScNotify BuildEquipmentRecycleSync(GridFightEquipmentRecycleResult sale)
    {
        var notify = new GridFightSyncUpdateResultScNotify();
        if (Session is not { } session) return notify;

        const GridFightUpdateSrcType source = GridFightUpdateSrcType.KgridFightSrcNone;
        var result = new GridFightSyncResultData { UpdateSource = source };
        AppendEquipmentChanges(result, [sale.Equipment], []);
        if (sale.Wearer != null)
            result.UpdateDynamicList.Add(new GridFightSyncData { UpdateRoleInfo = BuildRole(sale.Wearer) });
        result.UpdateDynamicList.Add(new GridFightSyncData { ItemValue = session.Gold });
        if (sale.PopulationChanged)
            result.UpdateDynamicList.Add(new GridFightSyncData { MaxActiveRoleCount = session.MaxActiveRoles });
        if (sale.BackCellsChanged)
            result.UpdateDynamicList.Add(new GridFightSyncData { JLOCMDIDPCI = session.OffFieldMaxCount });
        if (session.EquipmentTracks.Count > 0) AppendEquipmentTrackState(result);
        notify.ResultList.Add(result);
        AppendDiceEquipmentRefreshSync(notify);
        AppendRoleDerivedStateResult(notify, source);
        AppendOotdRefreshResult(notify);
        AppendEconomyEffects(notify);
        notify.ResultList.Add(new GridFightSyncResultData());
        return notify;
    }
}
