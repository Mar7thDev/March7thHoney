using March7thHoney.GameServer.Server.Packet.Send.Archive;
using March7thHoney.Kcp;

namespace March7thHoney.GameServer.Server.Packet.Recv.Archive;

// Reopening the Data Bank asks for this; without an answer the page keeps what it got at login.
[Opcode(CmdIds.GetUpdatedArchiveDataCsReq)]
public class HandlerGetUpdatedArchiveDataCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        await connection.SendPacket(new PacketGetUpdatedArchiveDataScRsp(player));
    }
}
