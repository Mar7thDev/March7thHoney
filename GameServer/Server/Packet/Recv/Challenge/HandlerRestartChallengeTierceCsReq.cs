using March7thHoney.GameServer.Server.Packet.Send.Challenge;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Challenge;

[Opcode(CmdIds.RestartChallengeTierceCsReq)]
public class HandlerRestartChallengeTierceCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var ok = player.BattleInstance == null && player.ChallengeTierceManager is { } manager &&
                 await manager.Restart();
        var scene = ok ? player.SceneInstance : null;
        await connection.SendPacket(new PacketRestartChallengeTierceScRsp(
            scene != null ? 0u : (uint)Retcode.RetChallengeNotExist, scene?.ToProto()));
        scene?.MarkClientSceneSnapshotSynced();
    }
}
