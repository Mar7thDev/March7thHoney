using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.GridFight;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet.Send.GridFight;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.GridFight;

[Opcode(CmdIds.GridFightEquipDressCsReq)]
public sealed class HandlerGridFightEquipDressCsReq : GridFightHandler<GridFightEquipDressCsReq>
{
    protected override async Task OnGridFightHandle(
        Connection connection,
        PlayerInstance player,
        GridFightEquipDressCsReq request)
    {
        var manager = player.GridFightManager!;
        var result = manager.Session?.DressEquipment(request.RoleUniqueId, request.EquipmentUniqueId) ??
                     GridFightEquipDressResult.Failed;
        if (result.Success)
            await connection.SendPacket(new PacketGridFightSyncUpdateResultScNotify(
                manager.BuildEquipDressSync(result)));
        await connection.SendPacket(BasePacket.Create(CmdIds.GridFightEquipDressScRsp,
            new GridFightEquipDressScRsp
            {
                Retcode = result.Success ? 0 : (uint)Retcode.RetFail,
            }));
        if (result.Success && result.AutoCrafted)
            foreach (var item in result.AddedEquipments) await manager.RecordCraft(item);
    }
}

[Opcode(CmdIds.GridFightEquipCraftCsReq)]
public sealed class HandlerGridFightEquipCraftCsReq : GridFightHandler<GridFightEquipCraftCsReq>
{
    protected override async Task OnGridFightHandle(
        Connection connection,
        PlayerInstance player,
        GridFightEquipCraftCsReq request)
    {
        var manager = player.GridFightManager!;
        var result = manager.Session?.CraftEquipment(
                         request.TargetEquipmentId,
                         request.MaterialUniqueIdList.ToList(),
                         request.Source,
                         request.TrackId) ??
                     GridFightEquipCraftResult.Failed;
        if (result.Success)
            await connection.SendPacket(new PacketGridFightSyncUpdateResultScNotify(
                manager.BuildEquipCraftSync(result)));
        await connection.SendPacket(BasePacket.Create(CmdIds.GridFightEquipCraftScRsp,
            new GridFightEquipCraftScRsp
            {
                Retcode = result.Success ? 0 : (uint)Retcode.RetFail,
            }));
        if (result.Success) await manager.RecordCraft(result.AddedEquipment);
    }
}

[Opcode(CmdIds.GridFightUseConsumableCsReq)]
public sealed class HandlerGridFightUseConsumableCsReq : GridFightHandler<GridFightUseConsumableCsReq>
{
    protected override async Task OnGridFightHandle(
        Connection connection,
        PlayerInstance player,
        GridFightUseConsumableCsReq request)
    {
        var manager = player.GridFightManager!;
        var target = request.Target;
        var session = manager.Session;
        var toolItemId = session?.Consumables.FirstOrDefault(item => item.GroupId == request.GroupId)?.ItemId ?? 0;
        if (toolItemId is GridFightSession.ElationEquipmentWrenchId or GridFightSession.ElationEquipmentFurnaceId or
            GridFightSession.ElationEquipmentPrivilegeCardId)
        {
            var toolResult = toolItemId switch
            {
                GridFightSession.ElationEquipmentWrenchId =>
                    session!.UseConsumable(request.GroupId, 0, 0),
                GridFightSession.ElationEquipmentFurnaceId =>
                    session!.UseConsumable(request.GroupId, 0, target?.RollTarget?.EquipmentUniqueId ?? 0),
                GridFightSession.ElationEquipmentPrivilegeCardId =>
                    session!.UseConsumable(request.GroupId, 0, target?.UpgradeTarget?.EquipmentUniqueId ?? 0),
                _ => GridFightConsumableUseResult.Failed,
            };
            if (toolResult.Success)
            {
                var sync = toolResult.ElationReforgeStarted
                    ? manager.BuildSeasonTwoPendingRefreshSync(includeLock: true)
                    : manager.BuildConsumableUseSync(toolResult);
                await connection.SendPacket(new PacketGridFightSyncUpdateResultScNotify(sync));
            }
            await connection.SendPacket(BasePacket.Create(CmdIds.GridFightUseConsumableScRsp,
                new GridFightUseConsumableScRsp { Retcode = toolResult.Success ? 0 : (uint)Retcode.RetFail }));
            if (toolResult.Success && !toolResult.ElationReforgeStarted)
                await manager.RecordGuideEvent(MissionFinishTypeEnum.GridFightUseConsumable, param: (int)toolResult.ItemId);
            return;
        }
        if (target?.DECONIENEJG != null && session != null)
        {
            // Spotlight (主角光环) consumable: consume, then open the granted spotlight selection for the target role.
            var spot = session.UseSpotLightConsumable(request.GroupId, target.DECONIENEJG.MDNAGANGNKK);
            if (spot.Success)
            {
                await connection.SendPacket(new PacketGridFightSyncUpdateResultScNotify(manager.BuildConsumableUseSync(spot)));
                await connection.SendPacket(new PacketGridFightSyncUpdateResultScNotify(manager.BuildSpotLightSync(null, 0)));
            }
            await connection.SendPacket(BasePacket.Create(CmdIds.GridFightUseConsumableScRsp,
                new GridFightUseConsumableScRsp { Retcode = spot.Success ? 0 : (uint)Retcode.RetFail }));
            return;
        }
        var roleUniqueId = target?.RemoveTarget?.RoleUniqueId ??
                           target?.RollTarget?.RoleUniqueId ??
                           target?.CopyTarget?.RoleUniqueId ??
                           target?.RecommendTarget?.RoleUniqueId ?? 0;
        var equipmentUniqueId = target?.RollTarget?.EquipmentUniqueId ??
                                target?.UpgradeTarget?.EquipmentUniqueId ?? 0;
        var chimeraUniqueId = target?.CEBGLMPKPDC?.FJLIFIIJGPH ?? 0;
        var result = manager.Session?.UseConsumable(
                         request.GroupId,
                         roleUniqueId,
                         equipmentUniqueId,
                         chimeraUniqueId) ??
                     GridFightConsumableUseResult.Failed;
        if (result.Success)
            await connection.SendPacket(new PacketGridFightSyncUpdateResultScNotify(
                manager.BuildConsumableUseSync(result)));
        await connection.SendPacket(BasePacket.Create(CmdIds.GridFightUseConsumableScRsp,
            new GridFightUseConsumableScRsp
            {
                Retcode = result.Success ? 0 : (uint)Retcode.RetFail,
            }));
        if (!result.Success) return;
        await manager.RecordGuideEvent(MissionFinishTypeEnum.GridFightUseConsumable, param: (int)result.ItemId);
        if (result.RoleAcquisition is { MergeSteps.Count: > 0 } merged && manager.Session is { } activeSession)
            await manager.ObserveRun(activeSession, merges: merged.MergeSteps);
    }
}

[Opcode(CmdIds.GridFightUpdateEquipTrackCsReq)]
public sealed class HandlerGridFightUpdateEquipTrackCsReq : GridFightHandler<GridFightUpdateEquipTrackCsReq>
{
    protected override async Task OnGridFightHandle(
        Connection connection,
        PlayerInstance player,
        GridFightUpdateEquipTrackCsReq request)
    {
        var manager = player.GridFightManager!;
        var retcode = manager.Session?.UpdateEquipmentTracks(request.DKEIDONNDCJ, request.Source) ??
                      (uint)Retcode.RetFail;
        if (retcode == 0)
            await connection.SendPacket(new PacketGridFightSyncUpdateResultScNotify(
                manager.BuildEquipmentTrackSync()));
        await connection.SendPacket(BasePacket.Create(CmdIds.GridFightUpdateEquipTrackScRsp,
            new GridFightUpdateEquipTrackScRsp { Retcode = retcode }));
    }
}
