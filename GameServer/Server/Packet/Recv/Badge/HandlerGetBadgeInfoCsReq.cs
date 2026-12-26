using March7thHoney.GameServer.Server.Packet.Send.Badge;
using March7thHoney.Kcp;

namespace March7thHoney.GameServer.Server.Packet.Recv.Badge;

[Opcode(CmdIds.EJBNBFIIBGM)]
public sealed class HandlerGetBadgeInfoCsReq : PlayerHandler
{
    protected override Task OnHandle(Connection connection, PlayerInstance player) =>
        connection.SendPacket(new PacketGetBadgeInfoScRsp(player));
}
