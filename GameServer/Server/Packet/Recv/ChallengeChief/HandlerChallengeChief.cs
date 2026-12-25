using March7thHoney.GameServer.Game.Activity.ChallengeChief;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet.Send.ChallengeChief;
using March7thHoney.GameServer.Server.Packet.Send.Scene;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.ChallengeChief;

// Ember Hunt (余烬讨伐) requests, sent by the client's network service EEMAKFOFKKB in the 4.8.51 dump, whose async
// methods keep their names: GetChallengeChiefDataAsync, StartChallengeChiefAsync and LeaveChallengeChiefAsync.

/// <summary>GetData (DHCCFHHMAPH, 11019, empty).</summary>
[Opcode(CmdIds.DHCCFHHMAPH)]
public sealed class HandlerChallengeChiefGetDataCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        await connection.SendPacket(
            new PacketChallengeChiefGetDataScRsp(player.GetComponent<ChallengeChiefManager>()));
    }
}

/// <summary>Start (JCBDHNHHBBO, 11009): DGAJAEMIAAI = challenge id, IDLHCIHGLFI = the team.</summary>
[Opcode(CmdIds.JCBDHNHHBBO)]
public sealed class HandlerChallengeChiefStartCsReq : Handler<JCBDHNHHBBO>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, JCBDHNHHBBO req)
    {
        var (retcode, battle) = player.GetComponent<ChallengeChiefManager>()
            .StartChallenge((int)req.DGAJAEMIAAI, req.IDLHCIHGLFI);
        await connection.SendPacket(new PacketChallengeChiefStartScRsp(retcode, req.DGAJAEMIAAI));
        if (battle != null) await connection.SendPacket(new PacketSceneEnterStageScRsp(battle));
    }
}

/// <summary>Leave (ILKKBOOJKJK, 11020, empty).</summary>
[Opcode(CmdIds.ILKKBOOJKJK)]
public sealed class HandlerChallengeChiefLeaveCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        player.GetComponent<ChallengeChiefManager>().LeaveChallenge();
        await connection.SendPacket(new PacketChallengeChiefLeaveScRsp());
    }
}
