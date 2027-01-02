using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet.Send.GridFight;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.GridFight;

[Opcode(CmdIds.GridFightRecycleItemCsReq)]
public sealed class HandlerGridFightRecycleItemCsReq : GridFightHandler<GridFightRecycleItemCsReq>
{
    protected override async Task OnGridFightHandle(
        Connection connection,
        PlayerInstance player,
        GridFightRecycleItemCsReq request)
    {
        var manager = player.GridFightManager!;
        var sale = manager.Session?.RecycleEquipment(request.PEBCBLBLMPH);
        if (sale != null)
            await connection.SendPacket(new PacketGridFightSyncUpdateResultScNotify(manager.BuildEquipmentRecycleSync(sale)));
        await connection.SendPacket(BasePacket.Create(CmdIds.GridFightRecycleItemScRsp,
            new GridFightRecycleItemScRsp { Retcode = sale == null ? (uint)Retcode.RetFail : 0 }));
    }
}
