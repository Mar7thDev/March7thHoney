using Google.Protobuf;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.Alley;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Alley;

internal static class AlleyReply
{
    public static async Task Send(Connection connection, int cmdId, IMessage message) =>
        await connection.SendPacket(BasePacket.Create(cmdId, message));

    public static AlleyManager Manager(PlayerInstance player) => player.GetComponent<AlleyManager>();

    public static uint Code(bool ok) => (uint)(ok ? Retcode.RetSucc : Retcode.RetFail);
}

[Opcode(CmdIds.GetAlleyInfoCsReq)]
public sealed class HandlerGetAlleyInfo : PlayerHandler
{
    protected override Task OnHandle(Connection connection, PlayerInstance player) =>
        AlleyReply.Send(connection, CmdIds.GetAlleyInfoScRsp, AlleyReply.Manager(player).Query());
}

[Opcode(CmdIds.GetSaveLogisticsMapCsReq)]
public sealed class HandlerGetSaveLogisticsMap : PlayerHandler
{
    protected override Task OnHandle(Connection connection, PlayerInstance player) =>
        AlleyReply.Send(connection, CmdIds.GetSaveLogisticsMapScRsp, AlleyReply.Manager(player).SavedMapsRsp());
}

[Opcode(CmdIds.AlleyPlacingGameCsReq)]
public sealed class HandlerAlleyPlacingGame : Handler<AlleyPlacingGameCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, AlleyPlacingGameCsReq req)
    {
        var alley = AlleyReply.Manager(player);
        var rsp = await alley.Ship(req);
        await AlleyReply.Send(connection, CmdIds.AlleyPlacingGameScRsp, rsp);
        if (rsp.Retcode == 0) await alley.AdvanceShipmentSteps(req.CAAHDGFMNNO > 0);
    }
}

[Opcode(CmdIds.ActivityRaidPlacingGameCsReq)]
public sealed class HandlerActivityRaidPlacingGame : Handler<ActivityRaidPlacingGameCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player,
        ActivityRaidPlacingGameCsReq req)
    {
        // The alley raids only ever ask for a normal order.
        var ok = AlleyReply.Manager(player).ShipRaidOrder((int)req.GFHGCDEJFIE, req.GPOMFKNHCPB);
        var rsp = new ActivityRaidPlacingGameScRsp { Retcode = AlleyReply.Code(ok) };
        if (ok) rsp.GFHGCDEJFIE = req.GFHGCDEJFIE;
        await AlleyReply.Send(connection, CmdIds.ActivityRaidPlacingGameScRsp, rsp);
        if (ok)
            await player.MissionManager!.HandleFinishType(MissionFinishTypeEnum.ActivityRaidAlleyOrderFinishById);
    }
}

[Opcode(CmdIds.LogisticsGameCsReq)]
public sealed class HandlerLogisticsGame : Handler<LogisticsGameCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, LogisticsGameCsReq req)
    {
        var (rsp, linked) = await AlleyReply.Manager(player).SubmitMap(req);
        await AlleyReply.Send(connection, CmdIds.LogisticsGameScRsp, rsp);
        if (rsp.Retcode == 0)
            await player.MissionManager!.HandleFinishType(MissionFinishTypeEnum.AlleyLogisticsShopLink,
                new AlleyShopsLinked(linked));
    }
}

[Opcode(CmdIds.LogisticsDetonateStarSkiffCsReq)]
public sealed class HandlerLogisticsDetonateStarSkiff : PlayerHandler
{
    protected override Task OnHandle(Connection connection, PlayerInstance player) =>
        AlleyReply.Send(connection, CmdIds.LogisticsDetonateStarSkiffScRsp, new LogisticsDetonateStarSkiffScRsp());
}

[Opcode(CmdIds.StartAlleyEventCsReq)]
public sealed class HandlerStartAlleyEvent : Handler<StartAlleyEventCsReq>
{
    protected override Task OnHandle(Connection connection, PlayerInstance player, StartAlleyEventCsReq req) =>
        AlleyReply.Send(connection, CmdIds.StartAlleyEventScRsp, new StartAlleyEventScRsp { EventId = req.EventId });
}

[Opcode(CmdIds.AlleyTakeEventRewardCsReq)]
public sealed class HandlerAlleyTakeEventReward : Handler<AlleyTakeEventRewardCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, AlleyTakeEventRewardCsReq req)
    {
        var reward = await AlleyReply.Manager(player).TakeEventReward((int)req.EventId);
        await AlleyReply.Send(connection, CmdIds.AlleyTakeEventRewardScRsp, new AlleyTakeEventRewardScRsp
            { Retcode = AlleyReply.Code(reward != null), Reward = reward ?? new ItemList() });
    }
}

[Opcode(CmdIds.PrestigeLevelUpCsReq)]
public sealed class HandlerPrestigeLevelUp : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var alley = AlleyReply.Manager(player);
        var ok = await alley.LevelUpPrestige();
        await AlleyReply.Send(connection, CmdIds.PrestigeLevelUpScRsp, new PrestigeLevelUpScRsp
            { Retcode = AlleyReply.Code(ok), Level = (uint)alley.Data.PrestigeLevel });
    }
}

[Opcode(CmdIds.TakePrestigeRewardCsReq)]
public sealed class HandlerTakePrestigeReward : Handler<TakePrestigeRewardCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, TakePrestigeRewardCsReq req)
    {
        var reward = await AlleyReply.Manager(player).TakePrestigeReward((int)req.Level);
        await AlleyReply.Send(connection, CmdIds.TakePrestigeRewardScRsp, new TakePrestigeRewardScRsp
            { Retcode = AlleyReply.Code(reward != null), Level = req.Level, Reward = reward ?? new ItemList() });
    }
}
