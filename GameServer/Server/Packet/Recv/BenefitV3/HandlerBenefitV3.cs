using March7thHoney.GameServer.Game.Activity.BenefitV3;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet.Send.BenefitV3;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.BenefitV3;

// Scratch card requests, sent by the client's network service GBEBIGACBEA in the 4.8.51 dump.

/// <summary>GetData (PMHCHHFHNGO, 11039, empty), sent only while the activity module is in its schedule.</summary>
[Opcode(CmdIds.PMHCHHFHNGO)]
public sealed class HandlerBenefitV3GetDataCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        await connection.SendPacket(new PacketBenefitV3GetDataScRsp(player.GetComponent<BenefitV3Manager>()));
    }
}

/// <summary>Scratch a card (HPMLIKAJCMO, 11026): AAIDCOJPLCI = card index.</summary>
[Opcode(CmdIds.HPMLIKAJCMO)]
public sealed class HandlerBenefitV3ScratchCsReq : Handler<HPMLIKAJCMO>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, HPMLIKAJCMO req)
    {
        var (retcode, slots, items) =
            await player.GetComponent<BenefitV3Manager>().ScratchCard((int)req.AAIDCOJPLCI);
        await connection.SendPacket(new PacketBenefitV3ScratchScRsp(retcode, req.AAIDCOJPLCI, slots, items));
    }
}

/// <summary>Take the share of a drawn term (MLPDAPAEJIG, 11028): JIAEAABJHBC = term id.</summary>
[Opcode(CmdIds.MLPDAPAEJIG)]
public sealed class HandlerBenefitV3TakeDivideRewardCsReq : Handler<MLPDAPAEJIG>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, MLPDAPAEJIG req)
    {
        var (retcode, items) = await player.GetComponent<BenefitV3Manager>().TakeDivideReward((int)req.JIAEAABJHBC);
        await connection.SendPacket(new PacketBenefitV3TakeDivideRewardScRsp(retcode, req.JIAEAABJHBC, items));
    }
}
