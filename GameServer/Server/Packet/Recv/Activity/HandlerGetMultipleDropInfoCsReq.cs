using March7thHoney.GameServer.Game.Activity.PlayerReturn;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Activity;

[Opcode(CmdIds.GetMultipleDropInfoCsReq)]
public sealed class HandlerGetMultipleDropInfoCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var response = new GetMultipleDropInfoScRsp();
        if (player.ActivityManager is { } activities) response.MOPAGKNEMOD.AddRange(activities.GetMultipleDrops());
        if (player.GetComponentOrDefault<PlayerReturnManager>() is { } returning)
            foreach (var row in returning.GetDrops())
            {
                response.MOPAGKNEMOD.Add(PlayerReturnManager.Remaining(row));
                response.FAFFFJGJHHC.Add(row);
            }
        await connection.SendPacket(BasePacket.Create(CmdIds.GetMultipleDropInfoScRsp, response));
    }
}
