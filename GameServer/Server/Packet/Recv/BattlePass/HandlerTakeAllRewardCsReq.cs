using March7thHoney.GameServer.Game.BattlePass;
using March7thHoney.GameServer.Server.Packet.Send.BattlePass;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.BattlePass;

[Opcode(CmdIds.TakeAllRewardCsReq)]
public class HandlerTakeAllRewardCsReq : Handler<TakeAllRewardCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, TakeAllRewardCsReq req)
    {
        var (code, items) = await player.GetComponent<BattlePassManager>().TakeAllRewards();
        await connection.SendPacket(new PacketTakeAllRewardScRsp(code, items));
    }
}
