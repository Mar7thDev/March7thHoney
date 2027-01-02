using March7thHoney.GameServer.Game.Activity.Marble;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Marble;

[Opcode(CmdIds.MarbleGetDataCsReq)]
public sealed class HandlerMarbleGetData : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var manager = player.GetComponent<MarbleManager>();
        var rsp = new MarbleGetDataScRsp();
        // The client reads field 12 as the owned seals and field 9 as the shown ones.
        rsp.KJJCIMANKOA.AddRange(manager.OwnedSeals().Select(id => (uint)id));
        rsp.IKGIIIJLLBL.AddRange(manager.Data.ShownSeals.Select(id => (uint)id));
        await connection.SendPacket(BasePacket.Create(CmdIds.MarbleGetDataScRsp, rsp));
    }
}

[Opcode(CmdIds.MarbleShopBuyCsReq)]
public sealed class HandlerMarbleShopBuy : Handler<MarbleShopBuyCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, MarbleShopBuyCsReq req)
    {
        var manager = player.GetComponent<MarbleManager>();
        var ok = await manager.Buy(req.EGCLLKDHIAE.Select(id => (int)id).ToList());
        var rsp = new MarbleShopBuyScRsp { Retcode = (uint)(ok ? Retcode.RetSucc : Retcode.RetFail) };
        rsp.EGCLLKDHIAE.AddRange(manager.OwnedSeals().Select(id => (uint)id));
        await connection.SendPacket(BasePacket.Create(CmdIds.MarbleShopBuyScRsp, rsp));
    }
}

[Opcode(CmdIds.MarbleUpdateShownSealCsReq)]
public sealed class HandlerMarbleUpdateShownSeal : Handler<MarbleUpdateShownSealCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, MarbleUpdateShownSealCsReq req)
    {
        var manager = player.GetComponent<MarbleManager>();
        var ok = manager.Show(req.GFADCIHMDNN.Select(id => (int)id).ToList());
        var rsp = new MarbleUpdateShownSealScRsp { Retcode = (uint)(ok ? Retcode.RetSucc : Retcode.RetFail) };
        rsp.GFADCIHMDNN.AddRange(manager.Data.ShownSeals.Select(id => (uint)id));
        await connection.SendPacket(BasePacket.Create(CmdIds.MarbleUpdateShownSealScRsp, rsp));
    }
}

[Opcode(CmdIds.MarbleLevelFinishCsReq)]
public sealed class HandlerMarbleLevelFinish : Handler<MarbleLevelFinishCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, MarbleLevelFinishCsReq req)
    {
        var ok = await player.GetComponent<MarbleManager>().FinishMatch((int)req.MatchId);
        await connection.SendPacket(BasePacket.Create(CmdIds.MarbleLevelFinishScRsp,
            new MarbleLevelFinishScRsp
                { MatchId = req.MatchId, Retcode = (uint)(ok ? Retcode.RetSucc : Retcode.RetFail) }));
    }
}
