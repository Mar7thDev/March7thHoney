using March7thHoney.GameServer.Game.Activity.TreasureDungeon;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.TreasureDungeon;

[Opcode(CmdIds.GetTreasureDungeonActivityDataCsReq)]
public sealed class HandlerGetTreasureDungeonActivityDataCsReq : TreasureDungeonHandler<GetTreasureDungeonActivityDataCsReq>
{
    protected override Task Handle(Connection connection, TreasureDungeonManager manager,
        GetTreasureDungeonActivityDataCsReq request) =>
        connection.SendPacket(BasePacket.Create(CmdIds.GetTreasureDungeonActivityDataScRsp, manager.Info()));
}
