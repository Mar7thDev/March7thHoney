using March7thHoney.GameServer.Server.Packet.Send.Scene;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Scene;

[Opcode(CmdIds.StartCocoonStageCsReq)]
public class HandlerStartCocoonStageCsReq : Handler<StartCocoonStageCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, StartCocoonStageCsReq req)
    {
        // The 4.8+ client sends multi-attempt calyx counts in HECCOBFBJFI with Wave = 0.
        var wave = (int)(req.Wave > 0 ? req.Wave : req.HECCOBFBJFI > 0 ? req.HECCOBFBJFI : 1);
        var battle =
            await player.BattleManager!.StartCocoonStage((int)req.CocoonId, wave,
                (int)req.WorldLevel);
        player.SceneInstance?.OnEnterStage();

        if (battle != null)
            await connection.SendPacket(new PacketStartCocoonStageScRsp(battle, (int)req.CocoonId, wave,
                (int)req.HECCOBFBJFI));
        else
            await connection.SendPacket(new PacketStartCocoonStageScRsp());
    }
}
