using March7thHoney.GameServer.Server.Packet.Send.Mission;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Mission;

[Opcode(CmdIds.FinishTalkMissionCsReq)]
public class HandlerFinishTalkMissionCsReq : Handler<FinishTalkMissionCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, FinishTalkMissionCsReq req)
    {
        // A plain NPC dialogue can report "0". It still receives its acknowledgement.
        if (player.MissionManager is { } missions)
            await missions.HandleTalkStr(req.TalkStr, req.SubMissionId, req.CustomValueList);
        await connection.SendPacket(new PacketFinishTalkMissionScRsp(req.TalkStr));
    }
}
