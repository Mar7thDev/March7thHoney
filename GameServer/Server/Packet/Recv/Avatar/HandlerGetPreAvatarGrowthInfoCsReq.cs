using March7thHoney.GameServer.Server.Packet.Send.Avatar;
using March7thHoney.Kcp;

namespace March7thHoney.GameServer.Server.Packet.Recv.Avatar;

[Opcode(CmdIds.GetPreAvatarGrowthInfoCsReq)]
public class HandlerGetPreAvatarGrowthInfoCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        await connection.SendPacket(new PacketGetPreAvatarGrowthInfoScRsp());
    }
}
