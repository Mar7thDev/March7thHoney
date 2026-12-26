using March7thHoney.GameServer.Server.Packet.Send.ContentPackage;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.ContentPackage;

[Opcode(CmdIds.ContentPackageGetDataCsReq)]
public class HandlerContentPackageGetDataCsReq : Handler<ContentPackageGetDataCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, ContentPackageGetDataCsReq req)
    {
        if (player.ActivityManager is { } activities)
            await connection.SendPacket(new PacketContentPackageGetDataScRsp(activities.ContentPackages()));
    }
}
