using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.GridFight;

public sealed partial class GridFightManager
{
    /// <summary>
    ///     Consumables dragged onto the Aha indicator use TraitUpdate 1595 / 2.
    ///     350115 removes the whole bar; 350116/350117 resolve the target equipment unique id from CBKPBAIKCCC.
    /// </summary>
    public GridFightSyncUpdateResultScNotify? HandleElationEquipmentConsumableRequest(
        GridFightTraitUpdateCsReq request,
        out uint? consumedItemId)
    {
        consumedItemId = null;
        var session = Session;
        if (session == null || !session.IsSeasonTwoRules ||
            request.TraitId != GridFightSession.ElationTraitId ||
            request.EffectId != GridFightSession.ElationEffectId ||
            request.IFDICIIOHHI?.HJJPILGEFKK is not { } consumable)
            return null;

        var item = session.Consumables.FirstOrDefault(entry => entry.GroupId == consumable.GroupId);
        var result = item?.ItemId switch
        {
            GridFightSession.ElationEquipmentWrenchId =>
                session.UseElationEquipmentWrench(consumable.GroupId),
            GridFightSession.ElationEquipmentFurnaceId =>
                session.UseElationEquipmentFurnace(consumable.GroupId, consumable.CBKPBAIKCCC),
            GridFightSession.ElationEquipmentPrivilegeCardId =>
                session.UseElationEquipmentPrivilegeCard(consumable.GroupId, consumable.CBKPBAIKCCC),
            _ => GridFightConsumableUseResult.Failed,
        };
        if (!result.Success) return null;
        consumedItemId = result.ElationReforgeStarted ? null : result.ItemId;
        return result.ElationReforgeStarted
            ? BuildSeasonTwoPendingRefreshSync(includeLock: true)
            : BuildConsumableUseSync(result);
    }
}
