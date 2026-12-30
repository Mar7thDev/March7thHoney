using March7thHoney.Data;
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
        var count = (int)(req.HECCOBFBJFI > 0 ? req.HECCOBFBJFI : 1);
        if (!GameData.FarmElementConfigData.TryGetValue(id, out var config))
            config = GameData.FarmElementConfigData.Values.FirstOrDefault(x =>
                x.ID == id && x.WorldLevel == worldLevel);

        var battle = config != null
            ? await player.BattleManager!.StartFarmElementStage(config, count)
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
