using March7thHoney.GameServer.Server.Packet.Send.BattlePass;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.BattlePass;

[Opcode(CmdIds.BuyBpLevelCsReq)]
public class HandlerBuyBpLevelCsReq : Handler<BuyBpLevelCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, BuyBpLevelCsReq req)
    {
        // Direct level purchases require a verified price table.
        await connection.SendPacket(new PacketBuyBpLevelScRsp(Retcode.RetFail));
    }
}
