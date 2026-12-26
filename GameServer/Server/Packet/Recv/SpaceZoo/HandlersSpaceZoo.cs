using March7thHoney.GameServer.Game.Activity.SpaceZoo;
using March7thHoney.GameServer.Server.Packet.Send.PlayerSync;
using March7thHoney.GameServer.Server.Packet.Send.SpaceZoo;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.SpaceZoo;

[Opcode(CmdIds.SpaceZooDataCsReq)]
public sealed class HandlerSpaceZooData : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player) =>
        await connection.SendPacket(SpaceZooPackets.Data(await player.GetComponent<SpaceZooManager>().Query()));
}

[Opcode(CmdIds.SpaceZooBornCsReq)]
public sealed class HandlerSpaceZooBorn : Handler<SpaceZooBornCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SpaceZooBornCsReq req)
    {
        var manager = player.GetComponent<SpaceZooManager>();
        var (rc, cat, state) = manager.Breed(req.MOAOBPPHLDC);
        await connection.SendPacket(SpaceZooPackets.Born(rc, cat, state));
        if (rc == Retcode.RetSucc) await manager.Advance(true);
    }
}

[Opcode(CmdIds.SpaceZooMutateCsReq)]
public sealed class HandlerSpaceZooMutate : Handler<SpaceZooMutateCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SpaceZooMutateCsReq req)
    {
        var manager = player.GetComponent<SpaceZooManager>();
        var (rc, cat, state, cost) = manager.Mutate(req.ONIAFLNBNPN, req.ItemId);
        await connection.SendPacket(SpaceZooPackets.Mutated(rc, cat, state));
        if (cost != null) await connection.SendPacket(new PacketPlayerSyncScNotify(cost));
        if (rc == Retcode.RetSucc) await manager.Advance(true);
    }
}

[Opcode(CmdIds.SpaceZooExchangeItemCsReq)]
public sealed class HandlerSpaceZooExchangeItem : Handler<SpaceZooExchangeItemCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SpaceZooExchangeItemCsReq req)
    {
        var rc = await player.GetComponent<SpaceZooManager>().Exchange(req.ItemId);
        await connection.SendPacket(BasePacket.Create(CmdIds.SpaceZooExchangeItemScRsp,
            new SpaceZooExchangeItemScRsp { Retcode = (uint)rc, ItemId = req.ItemId }));
    }
}

[Opcode(CmdIds.SpaceZooOpCatteryCsReq)]
public sealed class HandlerSpaceZooOpCattery : Handler<SpaceZooOpCatteryCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SpaceZooOpCatteryCsReq req)
    {
        var manager = player.GetComponent<SpaceZooManager>();
        var (rc, slots) = manager.Place(req.FEPDLPHPHGI, req.OCKGDJCGKLH, req.OpType);
        await connection.SendPacket(BasePacket.Create(CmdIds.SpaceZooOpCatteryScRsp,
            new SpaceZooOpCatteryScRsp { Retcode = (uint)rc, MDFEBNNOKLG = { slots } }));
        if (rc == Retcode.RetSucc) await manager.Advance(false);
    }
}

[Opcode(CmdIds.SpaceZooDeleteCatCsReq)]
public sealed class HandlerSpaceZooDeleteCat : Handler<SpaceZooDeleteCatCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SpaceZooDeleteCatCsReq req)
    {
        var rc = player.GetComponent<SpaceZooManager>().Release(req.GBIEAFKKAPI);
        var result = new SpaceZooDeleteCatScRsp { Retcode = (uint)rc };
        if (rc == Retcode.RetSucc) result.ANHNMANNAEP.Add(req.GBIEAFKKAPI);
        await connection.SendPacket(BasePacket.Create(CmdIds.SpaceZooDeleteCatScRsp, result));
    }
}

[Opcode(CmdIds.SpaceZooTakeCsReq)]
public sealed class HandlerSpaceZooTake : Handler<SpaceZooTakeCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SpaceZooTakeCsReq req)
    {
        // The 4.8.51 SpaceZooChannelConfig has no per-channel RewardID. The resident research
        // rewards belong to QuestData 6016181–6016186 and are claimed through TakeQuestReward.
        await connection.SendPacket(BasePacket.Create(CmdIds.SpaceZooTakeScRsp, new SpaceZooTakeScRsp
        {
            Retcode = (uint)Retcode.RetSpaceZooActivityCatConfigNotFound, KIFKGLGCLEJ = req.KIFKGLGCLEJ,
            Reward = new ItemList()
        }));
    }
}
