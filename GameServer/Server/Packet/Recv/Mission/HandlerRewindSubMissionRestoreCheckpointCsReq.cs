using March7thHoney.GameServer.Server.Packet.Send.Mission;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Mission;

[Opcode(CmdIds.RewindSubMissionRestoreCheckpointCsReq)]
public class HandlerRewindSubMissionRestoreCheckpointCsReq : Handler<RewindSubMissionRestoreCheckpointCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player,
        RewindSubMissionRestoreCheckpointCsReq req)
    {
        // The client redraws the ending page when the response arrives, so the state syncs go out first.
        var retcode = await player.MissionManager!.RestoreRewindCheckpoint((int)req.PEFINJIBOEH);
        await connection.SendPacket(new PacketRewindSubMissionRestoreCheckpointScRsp(retcode, req.PEFINJIBOEH));
    }
}
