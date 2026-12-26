using March7thHoney.GameServer.Server.Packet.Send.Scene;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Scene;

[Opcode(CmdIds.WorldUnlockCsReq)]
public sealed class HandlerWorldUnlockCsReq : Handler<WorldUnlockCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, WorldUnlockCsReq req)
    {
        var code = player.MissionManager is { } missions
            ? await missions.UnlockWorld(req.CFDCEEMIOCO)
            : Retcode.RetFail;
        await connection.SendPacket(new PacketWorldUnlockScRsp(req.CFDCEEMIOCO, code));
    }
}
