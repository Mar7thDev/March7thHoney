using March7thHoney.GameServer.Game.Activity.Museum;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Museum;

internal static class MuseumReply
{
    public static uint Code(bool done) => done ? 0u : (uint)Retcode.RetFail;
}

[Opcode(CmdIds.GetMuseumInfoCsReq)]
public sealed class HandlerGetMuseumInfoCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player) =>
        await connection.SendPacket(BasePacket.Create(CmdIds.GetMuseumInfoScRsp,
            player.GetComponent<MuseumManager>().GetInfo()));
}

[Opcode(CmdIds.SetStuffToAreaCsReq)]
public sealed class HandlerSetStuffToAreaCsReq : Handler<SetStuffToAreaCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SetStuffToAreaCsReq req)
    {
        var done = await player.GetComponent<MuseumManager>()
            .Assign((int)req.CEAMLKCMMGD, (int)req.PIKEPJNDJPE, (int)req.Pos);
        await connection.SendPacket(BasePacket.Create(CmdIds.SetStuffToAreaScRsp, new SetStuffToAreaScRsp
        {
            Retcode = MuseumReply.Code(done), CEAMLKCMMGD = req.CEAMLKCMMGD, PIKEPJNDJPE = req.PIKEPJNDJPE, Pos = req.Pos
        }));
    }
}

[Opcode(CmdIds.RemoveStuffFromAreaCsReq)]
public sealed class HandlerRemoveStuffFromAreaCsReq : Handler<RemoveStuffFromAreaCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, RemoveStuffFromAreaCsReq req)
    {
        var done = await player.GetComponent<MuseumManager>().Unassign((int)req.CEAMLKCMMGD);
        await connection.SendPacket(BasePacket.Create(CmdIds.RemoveStuffFromAreaScRsp,
            new RemoveStuffFromAreaScRsp { Retcode = MuseumReply.Code(done), CEAMLKCMMGD = req.CEAMLKCMMGD }));
    }
}

[Opcode(CmdIds.BuyNpcStuffCsReq)]
public sealed class HandlerBuyNpcStuffCsReq : Handler<BuyNpcStuffCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, BuyNpcStuffCsReq req)
    {
        var done = await player.GetComponent<MuseumManager>().Hire((int)req.CEAMLKCMMGD);
        await connection.SendPacket(BasePacket.Create(CmdIds.BuyNpcStuffScRsp,
            new BuyNpcStuffScRsp { Retcode = MuseumReply.Code(done), CEAMLKCMMGD = req.CEAMLKCMMGD }));
    }
}

[Opcode(CmdIds.TakeCollectRewardCsReq)]
public sealed class HandlerTakeCollectRewardCsReq : Handler<TakeCollectRewardCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, TakeCollectRewardCsReq req)
    {
        var items = await player.GetComponent<MuseumManager>().TakeCollectReward((int)req.ItemId);
        var rsp = new TakeCollectRewardRsp
        {
            Retcode = MuseumReply.Code(items != null), ItemId = req.ItemId, Reward = new ItemList()
        };
        if (items != null) rsp.Reward.ItemList_.AddRange(items.Select(item => item.ToProto()));
        await connection.SendPacket(BasePacket.Create(CmdIds.TakeCollectRewardRsp, rsp));
    }
}

[Opcode(CmdIds.UpgradeAreaCsReq)]
public sealed class HandlerUpgradeAreaCsReq : Handler<UpgradeAreaCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, UpgradeAreaCsReq req)
    {
        var done = await player.GetComponent<MuseumManager>().UpgradeArea((int)req.AreaId);
        await connection.SendPacket(BasePacket.Create(CmdIds.UpgradeAreaScRsp,
            new UpgradeAreaScRsp { Retcode = MuseumReply.Code(done), AreaId = req.AreaId, Level = req.Level }));
    }
}

[Opcode(CmdIds.UpgradeAreaStatCsReq)]
public sealed class HandlerUpgradeAreaStatCsReq : Handler<UpgradeAreaStatCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, UpgradeAreaStatCsReq req)
    {
        var done = await player.GetComponent<MuseumManager>().UpgradeStat((int)req.AreaId, (int)req.GNBKDCHLDGL);
        await connection.SendPacket(BasePacket.Create(CmdIds.UpgradeAreaStatScRsp, new UpgradeAreaStatScRsp
        {
            Retcode = MuseumReply.Code(done), AreaId = req.AreaId, Level = req.Level, GNBKDCHLDGL = req.GNBKDCHLDGL
        }));
    }
}

[Opcode(CmdIds.FinishCurTurnCsReq)]
public sealed class HandlerFinishCurTurnCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        await player.GetComponent<MuseumManager>().FinishTurn();
        await connection.SendPacket(BasePacket.Create(CmdIds.FinishCurTurnScRsp, new FinishCurTurnScRsp()));
    }
}

[Opcode(CmdIds.MuseumRandomEventQueryCsReq)]
public sealed class HandlerMuseumRandomEventQueryCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player) =>
        await connection.SendPacket(BasePacket.Create(CmdIds.MuseumRandomEventQueryScRsp,
            new MuseumRandomEventQueryScRsp { Info = new CDNPKGOKEPK() }));
}
