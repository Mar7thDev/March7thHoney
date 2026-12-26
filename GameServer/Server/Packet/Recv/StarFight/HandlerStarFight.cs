using March7thHoney.GameServer.Game.Activity.StarFight;
using March7thHoney.GameServer.Server.Packet.Send.StarFight;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.StarFight;

[Opcode(CmdIds.GetStarFightDataCsReq)]
public sealed class HandlerGetStarFightDataCsReq : PlayerHandler
{
    protected override Task OnHandle(Connection connection, PlayerInstance player) =>
        connection.SendPacket(new PacketGetStarFightDataScRsp(player.GetComponent<StarFightManager>()));
}

[Opcode(CmdIds.StartStarFightLevelCsReq)]
public sealed class HandlerStartStarFightLevelCsReq : Handler<StartStarFightLevelCsReq>
{
    protected override Task OnHandle(Connection connection, PlayerInstance player, StartStarFightLevelCsReq request)
    {
        var (code, battle) = player.GetComponent<StarFightManager>()
            .Start(request.GroupId, request.DBKHHCGGKNN, request.AvatarList);
        return connection.SendPacket(new PacketStartStarFightLevelScRsp(request, code, battle));
    }
}
