using March7thHoney.GameServer.Server.Packet.Send.Mission;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Mission;

[Opcode(CmdIds.FinishCosumeItemMissionCsReq)]
public class HandlerFinishCosumeItemMissionCsReq : Handler<FinishCosumeItemMissionCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, FinishCosumeItemMissionCsReq req)
    {
        var result = player.MissionManager is { } manager
            ? await manager.SubmitMissionItems((int)req.SubMissionId, req.ItemList)
            : Retcode.RetMissionNotDoing;
        await connection.SendPacket(new PacketFinishCosumeItemMissionScRsp(req.SubMissionId, result));
    }
}
