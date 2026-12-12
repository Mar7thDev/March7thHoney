using March7thHoney.GameServer.Game.BattlePass;
using March7thHoney.GameServer.Server.Packet.Send.BattlePass;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.BattlePass;

[Opcode(CmdIds.TakeBpRewardCsReq)]
public class HandlerTakeBpRewardCsReq : Handler<TakeBpRewardCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, TakeBpRewardCsReq req)
    {
        var (code, items) = await player.GetComponent<BattlePassManager>().TakeReward(req.Level, req.Type);
        await connection.SendPacket(new PacketTakeBpRewardScRsp(code, items));
    }
}
