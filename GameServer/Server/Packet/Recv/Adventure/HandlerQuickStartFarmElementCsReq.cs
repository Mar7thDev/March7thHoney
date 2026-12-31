using March7thHoney.Data.Excel;
using March7thHoney.GameServer.Game.Battle;
using March7thHoney.GameServer.Server.Packet.Send.Adventure;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Adventure;

[Opcode(CmdIds.QuickStartFarmElementCsReq)]
public class HandlerQuickStartFarmElementCsReq : Handler<QuickStartFarmElementCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player,
        QuickStartFarmElementCsReq req)
    {
        var id = (int)req.PAOFHFLFFHD;
        var worldLevel = (int)req.WorldLevel;
        var config = FarmElementConfigExcel.Find(id, worldLevel);

        var battle = config != null
            ? await player.BattleManager!.StartFarmElementStage(config, BattleManager.RequestedRuns(0, req.HECCOBFBJFI))
            : null;

        if (battle != null)
        {
            player.SceneInstance?.OnEnterStage();
            await connection.SendPacket(new PacketQuickStartFarmElementScRsp(battle, id, worldLevel));
        }
        else
        {
            await connection.SendPacket(new PacketQuickStartFarmElementScRsp());
        }
    }
}
