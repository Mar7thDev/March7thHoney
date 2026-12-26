using March7thHoney.GameServer.Game.Activity.PlayerReturn;
using March7thHoney.GameServer.Server.Packet.Send.Lineup;
using LineupInfo = March7thHoney.Database.Lineup.LineupInfo;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Lineup;

[Opcode(CmdIds.SwitchLineupIndexCsReq)]
public class HandlerSwitchLineupIndexCsReq : Handler<SwitchLineupIndexCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SwitchLineupIndexCsReq req)
    {
        if (req.Index == LineupInfo.ReturnTeamIndex)
        {
            var code = await player.GetComponent<PlayerReturnManager>().SwitchTeam();
            await connection.SendPacket(BasePacket.Create(CmdIds.SwitchLineupIndexScRsp,
                new SwitchLineupIndexScRsp { Index = req.Index, Retcode = (uint)code }));
            return;
        }
        if (await player.LineupManager!
                .SetCurLineup((int)req.Index)) // SetCurLineup returns true if the index is valid
            await connection.SendPacket(new PacketSwitchLineupIndexScRsp(req.Index));
    }
}
