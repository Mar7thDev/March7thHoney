using March7thHoney.GameServer.Game.Activity.StarRoads;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet.Send.StarRoads;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.StarRoads;

// Cosmos in a Box (匣中银河, client namespace RPG.Client.StarRoads, activity 50171). The commands are unnamed in the
// 5.0 dump. The client carries an in-process stand-in for this service (MNGNNADMFHA in the 4.8.51 dump) whose handlers
// show which reply answers each request. None of them has been seen from a real client yet.

/// <summary>GetData (DMCKCLKIIGP, empty).</summary>
[Opcode(CmdIds.DMCKCLKIIGP)]
public sealed class HandlerStarRoadsGetDataCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        await connection.SendPacket(new PacketStarRoadsGetDataScRsp());
    }
}

/// <summary>Enter a galaxy (OBNPEOEALHL): KMLMHJHDMCN = StarRoadGalaxy id.</summary>
[Opcode(CmdIds.OBNPEOEALHL)]
public sealed class HandlerStarRoadsEnterGalaxyCsReq : Handler<OBNPEOEALHL>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, OBNPEOEALHL req)
    {
        var galaxy = player.GetComponent<StarRoadsManager>().EnterGalaxy(req.KMLMHJHDMCN);
        await connection.SendPacket(new PacketStarRoadsEnterGalaxyScRsp(galaxy));
    }
}

/// <summary>Build or operate a facility (EGBMDHNPKFC).</summary>
[Opcode(CmdIds.EGBMDHNPKFC)]
public sealed class HandlerStarRoadsOperateFacilityCsReq : Handler<EGBMDHNPKFC>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, EGBMDHNPKFC req)
    {
        var facility = player.GetComponent<StarRoadsManager>().OperateFacility(req);
        await connection.SendPacket(new PacketStarRoadsOperateFacilityScRsp(req.NCKLLHBKJCE, facility));
    }
}

/// <summary>Operate a planet's slots (EOGDFDDOMFB).</summary>
[Opcode(CmdIds.EOGDFDDOMFB)]
public sealed class HandlerStarRoadsOperatePlanetCsReq : Handler<EOGDFDDOMFB>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, EOGDFDDOMFB req)
    {
        await connection.SendPacket(new PacketStarRoadsOperatePlanetScRsp(req));
    }
}

/// <summary>End the round (GOFKLLABLBH, empty). The change is pushed before the reply, as the stand-in does.</summary>
[Opcode(CmdIds.GOFKLLABLBH)]
public sealed class HandlerStarRoadsEndRoundCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var change = player.GetComponent<StarRoadsManager>().AdvanceRound();
        await connection.SendPacket(new PacketStarRoadsChangeScNotify(change));
        await connection.SendPacket(new PacketStarRoadsEndRoundScRsp());
    }
}
