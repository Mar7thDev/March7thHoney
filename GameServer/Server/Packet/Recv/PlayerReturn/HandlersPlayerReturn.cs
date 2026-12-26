using March7thHoney.GameServer.Game.Activity.PlayerReturn;
using March7thHoney.GameServer.Server.Packet.Send.PlayerReturn;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.PlayerReturn;

[Opcode(CmdIds.CEINLELLFLF)]
public sealed class HandlerSelectPlayerReturnAssistGroup : Handler<CEINLELLFLF>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, CEINLELLFLF request)
    {
        var code = await player.GetComponent<PlayerReturnManager>().SelectGroup(request);
        await connection.SendPacket(BasePacket.Create(CmdIds.KFFEEDHEOOH, new KFFEEDHEOOH
        {
            Retcode = (uint)code, ACDPGFLDFHK = code == Retcode.RetSucc ? request.ACDPGFLDFHK : 0
        }));
    }
}

[Opcode(CmdIds.PlayerReturnInfoQueryCsReq)]
public sealed class HandlerPlayerReturnInfoQueryCsReq : PlayerHandler
{
    protected override Task OnHandle(Connection connection, PlayerInstance player) =>
        connection.SendPacket(BasePacket.Create(CmdIds.PlayerReturnInfoQueryScRsp,
            player.GetComponent<PlayerReturnManager>().Query()));
}

[Opcode(CmdIds.PlayerReturnTakeRewardCsReq)]
public sealed class HandlerPlayerReturnTakeRewardCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var (code, items) = await player.GetComponent<PlayerReturnManager>().TakeGift();
        await connection.SendPacket(PlayerReturnPackets.Gift(code, items));
    }
}

[Opcode(CmdIds.PlayerReturnSignCsReq)]
public sealed class HandlerPlayerReturnSignCsReq : Handler<PlayerReturnSignCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, PlayerReturnSignCsReq request)
    {
        var (code, rewards) = await player.GetComponent<PlayerReturnManager>().Sign(request);
        await connection.SendPacket(PlayerReturnPackets.Sign(request, code, rewards));
    }
}

[Opcode(CmdIds.PlayerReturnTakePointRewardCsReq)]
public sealed class HandlerPlayerReturnTakePointRewardCsReq : Handler<PlayerReturnTakePointRewardCsReq>
{
    protected override Task OnHandle(Connection connection, PlayerInstance player,
        PlayerReturnTakePointRewardCsReq request) =>
        connection.SendPacket(BasePacket.Create(CmdIds.PlayerReturnTakePointRewardScRsp,
            new PlayerReturnTakePointRewardScRsp
            {
                Retcode = (uint)player.GetComponent<PlayerReturnManager>().CheckPointClaim(),
                DACCGMCONBP = request.DACCGMCONBP, GMKKBFHOMCM = request.GMKKBFHOMCM
            }));
}

[Opcode(CmdIds.TakeReturnExtraHcoinRewardCsReq)]
public sealed class HandlerTakeReturnExtraHcoinRewardCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var (code, taken, items) = await player.GetComponent<PlayerReturnManager>().ClaimExtraJade();
        await connection.SendPacket(PlayerReturnPackets.ExtraJade(code, taken, items));
    }
}

[Opcode(CmdIds.GetPlayerReturnMultiDropInfoCsReq)]
public sealed class HandlerGetPlayerReturnMultiDropInfoCsReq : PlayerHandler
{
    protected override Task OnHandle(Connection connection, PlayerInstance player)
    {
        var response = new GetPlayerReturnMultiDropInfoScRsp();
        response.FAFFFJGJHHC.AddRange(player.GetComponent<PlayerReturnManager>().GetDrops());
        return connection.SendPacket(BasePacket.Create(CmdIds.GetPlayerReturnMultiDropInfoScRsp, response));
    }
}
