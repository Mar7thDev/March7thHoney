using March7thHoney.GameServer.Server.Packet.Send.TrainParty;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.TrainParty;

[Opcode(CmdIds.TrainPartyBuildDiyCsReq)]
public class HandlerTrainPartyBuildDiyCsReq : Handler
{
    public override async Task OnHandle(Connection connection, byte[] header, byte[] data)
    {
        var req = TrainPartyBuildDiyCsReq.Parser.ParseFrom(data);
        var manager = connection.Player!.TrainPartyManager!;
        var rsp = manager.BuildDiy(req);
        await connection.SendPacket(new PacketTrainPartyBuildDiyScRsp(rsp));
        if (rsp.Retcode == 0) await manager.UpdateBuildMissions();
    }
}
