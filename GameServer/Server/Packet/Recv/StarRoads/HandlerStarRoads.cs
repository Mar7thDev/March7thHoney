using March7thHoney.GameServer.Game.Activity.StarRoads;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet.Send.StarRoads;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.StarRoads;

// Cosmos in a Box (匣中银河, client namespace RPG.Client.StarRoads, activity 50171), commands 10681-10775. They are unnamed
// in the 5.0 dump; which reply answers a request is read from the client's async state machines, which await the reply of
// the request they build. Changes are pushed before the reply: the client takes back what it predicted when the reply
// arrives without them. CEOAADIBJCN (10722) and CIDJMIKFOLO (10706) have no sender in the 4.8.51 client and no handler
// here.

/// <summary>GetData (DMCKCLKIIGP, empty): opens the galaxy map.</summary>
[Opcode(CmdIds.DMCKCLKIIGP)]
public sealed class HandlerStarRoadsGetDataCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        await connection.SendPacket(new PacketStarRoadsGetDataScRsp(player.GetComponent<StarRoadsManager>().GetData()));
    }
}

/// <summary>
///     Enter a galaxy (OBNPEOEALHL): KMLMHJHDMCN = StarRoadGalaxy id. The changes follow the reply here, which carries the
///     state they build on.
/// </summary>
[Opcode(CmdIds.OBNPEOEALHL)]
public sealed class HandlerStarRoadsEnterGalaxyCsReq : Handler<OBNPEOEALHL>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, OBNPEOEALHL req)
    {
        var manager = player.GetComponent<StarRoadsManager>();
        await connection.SendPacket(new PacketStarRoadsEnterGalaxyScRsp(manager.EnterGalaxy(req.KMLMHJHDMCN)));
        await manager.FlushAsync();
    }
}

/// <summary>Leave the galaxy (ANHKPCNKIAM): KMLMHJHDMCN = StarRoadGalaxy id.</summary>
[Opcode(CmdIds.ANHKPCNKIAM)]
public sealed class HandlerStarRoadsLeaveGalaxyCsReq : Handler<ANHKPCNKIAM>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, ANHKPCNKIAM req)
    {
        player.GetComponent<StarRoadsManager>().LeaveGalaxy();
        await connection.SendPacket(new PacketStarRoadsLeaveGalaxyScRsp());
    }
}

/// <summary>Add or remove a link (EKBCHDHEBPK).</summary>
[Opcode(CmdIds.EKBCHDHEBPK)]
public sealed class HandlerStarRoadsOperateLinkCsReq : Handler<EKBCHDHEBPK>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, EKBCHDHEBPK req)
    {
        var manager = player.GetComponent<StarRoadsManager>();
        var retcode = manager.OperateLink(req);
        await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsOperateLinkScRsp(req, retcode));
    }
}

/// <summary>Develop or upgrade a planet (JHBFGEBAEEA): NIGOLPFEKHB = the StarRoadBaseLevel base it gets.</summary>
[Opcode(CmdIds.JHBFGEBAEEA)]
public sealed class HandlerStarRoadsOperateBaseCsReq : Handler<JHBFGEBAEEA>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, JHBFGEBAEEA req)
    {
        var manager = player.GetComponent<StarRoadsManager>();
        var (retcode, planetBase) = manager.OperateBase(req);
        await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsOperateBaseScRsp(req.NCKLLHBKJCE, planetBase, retcode));
    }
}

/// <summary>Build a satellite or take one down (EGBMDHNPKFC).</summary>
[Opcode(CmdIds.EGBMDHNPKFC)]
public sealed class HandlerStarRoadsOperateFacilityCsReq : Handler<EGBMDHNPKFC>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, EGBMDHNPKFC req)
    {
        var manager = player.GetComponent<StarRoadsManager>();
        var (retcode, facility) = manager.OperateFacility(req);
        await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsOperateFacilityScRsp(req.NCKLLHBKJCE, facility, retcode));
    }
}

/// <summary>Build a facility into a planet's slot or take it out (EOGDFDDOMFB).</summary>
[Opcode(CmdIds.EOGDFDDOMFB)]
public sealed class HandlerStarRoadsOperatePlanetCsReq : Handler<EOGDFDDOMFB>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, EOGDFDDOMFB req)
    {
        var manager = player.GetComponent<StarRoadsManager>();
        var (retcode, slots) = manager.OperateSlot(req);
        await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsOperatePlanetScRsp(req, slots, retcode));
    }
}

/// <summary>Buy a satellite that stands on the map (HDBMBOCDFMP): BPLEMGODFNP = its instance id.</summary>
[Opcode(CmdIds.HDBMBOCDFMP)]
public sealed class HandlerStarRoadsBuySatelliteCsReq : Handler<HDBMBOCDFMP>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, HDBMBOCDFMP req)
    {
        var manager = player.GetComponent<StarRoadsManager>();
        var retcode = manager.BuySatellite(req.BPLEMGODFNP);
        await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsBuySatelliteScRsp(req.BPLEMGODFNP, retcode));
    }
}

/// <summary>Attack the beast of a sector (GHINAINALKH): BPLEMGODFNP = the sector id.</summary>
[Opcode(CmdIds.GHINAINALKH)]
public sealed class HandlerStarRoadsChallengeCsReq : Handler<GHINAINALKH>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, GHINAINALKH req)
    {
        var manager = player.GetComponent<StarRoadsManager>();
        var retcode = manager.Challenge(req.BPLEMGODFNP);
        await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsChallengeScRsp(req.BPLEMGODFNP, retcode));
    }
}

/// <summary>The settled map (HICHPBJNNGL), sent when a change asked for it.</summary>
[Opcode(CmdIds.HICHPBJNNGL)]
public sealed class HandlerStarRoadsSyncStateCsReq : Handler<HICHPBJNNGL>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, HICHPBJNNGL req)
    {
        var manager = player.GetComponent<StarRoadsManager>();
        var retcode = manager.SyncState(req.JBMJPJEKNGN);
        await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsSyncStateScRsp(retcode));
    }
}

/// <summary>
///     The stars inside each region (CCNIIHDHMED), reported once after entering. The regions are the ones the enter reply
///     lists; the server lists none, so there is nothing to keep.
/// </summary>
[Opcode(CmdIds.CCNIIHDHMED)]
public sealed class HandlerStarRoadsReportRegionsCsReq : Handler<CCNIIHDHMED>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, CCNIIHDHMED req)
    {
        await connection.SendPacket(new PacketStarRoadsReportRegionsScRsp());
    }
}

/// <summary>End the day (GOFKLLABLBH, empty).</summary>
[Opcode(CmdIds.GOFKLLABLBH)]
public sealed class HandlerStarRoadsAdvanceCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var manager = player.GetComponent<StarRoadsManager>();
        var retcode = manager.AdvanceStep();
        await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsAdvanceScRsp(retcode));
    }
}

/// <summary>A story was finished (JMCDPBJAHHH): LNAHJENGELA = StarRoadStory id, KFNMIEMBJGD = the options picked.</summary>
[Opcode(CmdIds.JMCDPBJAHHH)]
public sealed class HandlerStarRoadsCompleteStoryCsReq : Handler<JMCDPBJAHHH>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, JMCDPBJAHHH req)
    {
        var manager = player.GetComponent<StarRoadsManager>();
        var retcode = manager.CompleteStory(req.LNAHJENGELA, req.KFNMIEMBJGD);
        await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsCompleteStoryScRsp(req.LNAHJENGELA, retcode));
    }
}

/// <summary>A guide was finished (HKLIMLPHHGN): JGPJHGGMFAF = its id.</summary>
[Opcode(CmdIds.HKLIMLPHHGN)]
public sealed class HandlerStarRoadsFinishGuideCsReq : Handler<HKLIMLPHHGN>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, HKLIMLPHHGN req)
    {
        var manager = player.GetComponent<StarRoadsManager>();
        var retcode = manager.FinishGuide(req.JGPJHGGMFAF);
        await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsFinishGuideScRsp(req.JGPJHGGMFAF, retcode));
    }
}

/// <summary>Unlock a tech (GBAEBIHKFJO): GHMHMKINNEJ = StarRoadTech id.</summary>
[Opcode(CmdIds.GBAEBIHKFJO)]
public sealed class HandlerStarRoadsActivateTechCsReq : Handler<GBAEBIHKFJO>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, GBAEBIHKFJO req)
    {
        var manager = player.GetComponent<StarRoadsManager>();
        var retcode = manager.ActivateTech(req.GHMHMKINNEJ);
        await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsActivateTechScRsp(req.GHMHMKINNEJ, retcode));
    }
}

/// <summary>Reading progress of a fiction (OKDJDLGIJPO): KMLMHJHDMCN = chapter, EMIAIOMOLPO = sequence.</summary>
[Opcode(CmdIds.OKDJDLGIJPO)]
public sealed class HandlerStarRoadsFictionCheckpointCsReq : Handler<OKDJDLGIJPO>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, OKDJDLGIJPO req)
    {
        player.GetComponent<StarRoadsManager>().SaveFictionCheckpoint(req.KMLMHJHDMCN, req.EMIAIOMOLPO);
        await connection.SendPacket(new PacketStarRoadsFictionCheckpointScRsp(req));
    }
}
