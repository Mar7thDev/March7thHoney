using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Challenge;

[Opcode(CmdIds.RestartChallengePhaseCsReq)]
public sealed class HandlerRestartChallengePhaseCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var rc = player.ChallengeManager is { } manager
            ? await manager.RestartMemoryPhase() : Retcode.RetChallengeNotDoing;
        var scene = rc == Retcode.RetSucc ? player.SceneInstance : null;
        await connection.SendPacket(BasePacket.Create(CmdIds.RestartChallengePhaseScRsp,
            new RestartChallengePhaseScRsp { Retcode = (uint)rc, Scene = scene?.ToProto() }));
        scene?.MarkClientSceneSnapshotSynced();
    }
}
