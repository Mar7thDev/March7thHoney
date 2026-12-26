using March7thHoney.GameServer.Game.GridFight;
using March7thHoney.GameServer.Server.Packet.Send.GridFight;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.GridFight;

[Opcode(CmdIds.GridFightGetFormationCsReq)]
public sealed class HandlerGridFightGetFormationCsReq : PlayerHandler
{
    protected override Task OnHandle(Connection connection, PlayerInstance player)
    {
        return connection.SendPacket(BasePacket.Create(
            CmdIds.GetGameFormationScRsp,
            new GetGameFormationScRsp()));
    }
}

[Opcode(CmdIds.GridFightFinishTutorialCsReq)]
public sealed class HandlerGridFightFinishTutorialCsReq : Handler<GridFightFinishTutorialCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, GridFightFinishTutorialCsReq req)
    {
        var manager = player.GridFightManager;
        if (manager != null) await manager.SyncTutorialMission();
        await connection.SendPacket(BasePacket.Create(CmdIds.GridFightFinishTutorialScRsp,
            new GridFightFinishTutorialScRsp { Retcode = manager == null ? (uint)Retcode.RetFail : 0 }));
    }
}

[Opcode(CmdIds.GridFightTrackTraitCsReq)]
public sealed class HandlerGridFightTraitTrackCsReq : GridFightHandler<GridFightTrackTraitCsReq>
{
    protected override async Task OnGridFightHandle(
        Connection connection,
        PlayerInstance player,
        GridFightTrackTraitCsReq request)
    {
        var manager = player.GridFightManager!;
        var retcode = manager.Session?.UpdateTraitTrack(request.COPNJMBGNDO, request.BJDOINAHDLN) ??
                      (uint)Retcode.RetFail;
        if (retcode == 0)
            await connection.SendPacket(new PacketGridFightSyncUpdateResultScNotify(
                manager.BuildTraitTrackSync()));
        await connection.SendPacket(BasePacket.Create(
            CmdIds.GridFightTrackTraitScRsp,
            new GridFightTrackTraitScRsp { Retcode = retcode }));
    }
}
