using Google.Protobuf;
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

/// <summary>Preserve the operation, change notification and reply order across concurrent requests.</summary>
public abstract class StarRoadsHandler<TReq> : Handler<TReq> where TReq : IMessage<TReq>, new()
{
    protected sealed override async Task OnHandle(Connection connection, PlayerInstance player, TReq req)
    {
        var manager = player.GetComponent<StarRoadsManager>();
        await manager.Requests.WaitAsync();
        try
        {
            await Handle(connection, manager, req);
        }
        finally
        {
            manager.Requests.Release();
        }
    }

    protected abstract Task Handle(Connection connection, StarRoadsManager manager, TReq req);
}

/// <summary>GetData (DMCKCLKIIGP, empty): opens the galaxy map.</summary>
[Opcode(CmdIds.DMCKCLKIIGP)]
public sealed class HandlerStarRoadsGetDataCsReq : StarRoadsHandler<DMCKCLKIIGP>
{
    protected override async Task Handle(Connection connection, StarRoadsManager manager, DMCKCLKIIGP req)
    {
        await connection.SendPacket(new PacketStarRoadsGetDataScRsp(manager.GetData()));
        await manager.UpdateActivityQuests();
    }
}

/// <summary>
///     Enter a galaxy (OBNPEOEALHL): KMLMHJHDMCN = StarRoadGalaxy id. The changes follow the reply here, which carries the
///     state they build on.
/// </summary>
[Opcode(CmdIds.OBNPEOEALHL)]
public sealed class HandlerStarRoadsEnterGalaxyCsReq : StarRoadsHandler<OBNPEOEALHL>
{
    protected override async Task Handle(Connection connection, StarRoadsManager manager, OBNPEOEALHL req)
    {
        var state = manager.EnterGalaxy(req.KMLMHJHDMCN);
        await connection.SendPacket(new PacketStarRoadsEnterGalaxyScRsp(state));
        if (state != null) await manager.FlushAsync();
    }
}

/// <summary>Leave the galaxy (ANHKPCNKIAM): KMLMHJHDMCN = StarRoadGalaxy id.</summary>
[Opcode(CmdIds.ANHKPCNKIAM)]
public sealed class HandlerStarRoadsLeaveGalaxyCsReq : StarRoadsHandler<ANHKPCNKIAM>
{
    protected override async Task Handle(Connection connection, StarRoadsManager manager, ANHKPCNKIAM req)
    {
        var result = manager.LeaveGalaxy(req.KMLMHJHDMCN);
        await connection.SendPacket(new PacketStarRoadsLeaveGalaxyScRsp(result));
    }
}

/// <summary>Add or remove a link (EKBCHDHEBPK).</summary>
[Opcode(CmdIds.EKBCHDHEBPK)]
public sealed class HandlerStarRoadsOperateLinkCsReq : StarRoadsHandler<EKBCHDHEBPK>
{
    protected override async Task Handle(Connection connection, StarRoadsManager manager, EKBCHDHEBPK req)
    {
        var retcode = manager.OperateLink(req);
        if (retcode == Retcode.RetSucc) await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsOperateLinkScRsp(req, retcode));
    }
}

/// <summary>Develop or upgrade a planet (JHBFGEBAEEA): NIGOLPFEKHB = the StarRoadBaseLevel base it gets.</summary>
[Opcode(CmdIds.JHBFGEBAEEA)]
public sealed class HandlerStarRoadsOperateBaseCsReq : StarRoadsHandler<JHBFGEBAEEA>
{
    protected override async Task Handle(Connection connection, StarRoadsManager manager, JHBFGEBAEEA req)
    {
        var (retcode, planetBase) = manager.OperateBase(req);
        if (retcode == Retcode.RetSucc) await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsOperateBaseScRsp(req.NCKLLHBKJCE, planetBase, retcode));
    }
}

/// <summary>Build a satellite or take one down (EGBMDHNPKFC).</summary>
[Opcode(CmdIds.EGBMDHNPKFC)]
public sealed class HandlerStarRoadsOperateFacilityCsReq : StarRoadsHandler<EGBMDHNPKFC>
{
    protected override async Task Handle(Connection connection, StarRoadsManager manager, EGBMDHNPKFC req)
    {
        var (retcode, facility) = manager.OperateFacility(req);
        if (retcode == Retcode.RetSucc) await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsOperateFacilityScRsp(req.NCKLLHBKJCE, facility, retcode));
    }
}

/// <summary>Build a facility into a planet's slot or take it out (EOGDFDDOMFB).</summary>
[Opcode(CmdIds.EOGDFDDOMFB)]
public sealed class HandlerStarRoadsOperatePlanetCsReq : StarRoadsHandler<EOGDFDDOMFB>
{
    protected override async Task Handle(Connection connection, StarRoadsManager manager, EOGDFDDOMFB req)
    {
        var (retcode, slots) = manager.OperateSlot(req);
        if (retcode == Retcode.RetSucc) await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsOperatePlanetScRsp(req, slots, retcode));
    }
}

/// <summary>Buy a satellite that stands on the map (HDBMBOCDFMP): BPLEMGODFNP = its instance id.</summary>
[Opcode(CmdIds.HDBMBOCDFMP)]
public sealed class HandlerStarRoadsBuySatelliteCsReq : StarRoadsHandler<HDBMBOCDFMP>
{
    protected override async Task Handle(Connection connection, StarRoadsManager manager, HDBMBOCDFMP req)
    {
        var retcode = manager.BuySatellite(req.BPLEMGODFNP);
        if (retcode == Retcode.RetSucc) await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsBuySatelliteScRsp(req.BPLEMGODFNP, retcode));
    }
}

/// <summary>Attack the beast of a sector (GHINAINALKH): BPLEMGODFNP = the sector id.</summary>
[Opcode(CmdIds.GHINAINALKH)]
public sealed class HandlerStarRoadsChallengeCsReq : StarRoadsHandler<GHINAINALKH>
{
    protected override async Task Handle(Connection connection, StarRoadsManager manager, GHINAINALKH req)
    {
        var retcode = manager.Challenge(req.BPLEMGODFNP);
        if (retcode == Retcode.RetSucc) await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsChallengeScRsp(req.BPLEMGODFNP, retcode));
    }
}

/// <summary>The settled map (HICHPBJNNGL), sent when a change asked for it.</summary>
[Opcode(CmdIds.HICHPBJNNGL)]
public sealed class HandlerStarRoadsSyncStateCsReq : StarRoadsHandler<HICHPBJNNGL>
{
    protected override async Task Handle(Connection connection, StarRoadsManager manager, HICHPBJNNGL req)
    {
        var retcode = manager.SyncState(req.JBMJPJEKNGN);
        if (retcode == Retcode.RetSucc) await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsSyncStateScRsp(retcode));
    }
}

/// <summary>
///     The stars inside each region (CCNIIHDHMED), reported once after entering. The regions are the ones the enter reply
///     lists and can differ from its story and election sectors.
/// </summary>
[Opcode(CmdIds.CCNIIHDHMED)]
public sealed class HandlerStarRoadsReportRegionsCsReq : StarRoadsHandler<CCNIIHDHMED>
{
    protected override async Task Handle(Connection connection, StarRoadsManager manager, CCNIIHDHMED req)
    {
        var result = manager.ReportRegions(req.LJJMANCNKJF);
        await connection.SendPacket(new PacketStarRoadsReportRegionsScRsp(result));
    }
}

/// <summary>End the day (GOFKLLABLBH, empty).</summary>
[Opcode(CmdIds.GOFKLLABLBH)]
public sealed class HandlerStarRoadsAdvanceCsReq : StarRoadsHandler<GOFKLLABLBH>
{
    protected override async Task Handle(Connection connection, StarRoadsManager manager, GOFKLLABLBH req)
    {
        var retcode = manager.AdvanceStep();
        if (retcode == Retcode.RetSucc) await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsAdvanceScRsp(retcode));
    }
}

/// <summary>A story was finished (JMCDPBJAHHH): LNAHJENGELA = StarRoadStory id, KFNMIEMBJGD = the options picked.</summary>
[Opcode(CmdIds.JMCDPBJAHHH)]
public sealed class HandlerStarRoadsCompleteStoryCsReq : StarRoadsHandler<JMCDPBJAHHH>
{
    protected override async Task Handle(Connection connection, StarRoadsManager manager, JMCDPBJAHHH req)
    {
        var retcode = manager.CompleteStory(req.LNAHJENGELA, req.KFNMIEMBJGD);
        if (retcode == Retcode.RetSucc) await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsCompleteStoryScRsp(req.LNAHJENGELA, retcode));
    }
}

/// <summary>A guide was finished (HKLIMLPHHGN): JGPJHGGMFAF = its id.</summary>
[Opcode(CmdIds.HKLIMLPHHGN)]
public sealed class HandlerStarRoadsFinishGuideCsReq : StarRoadsHandler<HKLIMLPHHGN>
{
    protected override async Task Handle(Connection connection, StarRoadsManager manager, HKLIMLPHHGN req)
    {
        var retcode = manager.FinishGuide(req.JGPJHGGMFAF);
        if (retcode == Retcode.RetSucc) await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsFinishGuideScRsp(req.JGPJHGGMFAF, retcode));
    }
}

/// <summary>Unlock a tech (GBAEBIHKFJO): GHMHMKINNEJ = StarRoadTech id.</summary>
[Opcode(CmdIds.GBAEBIHKFJO)]
public sealed class HandlerStarRoadsActivateTechCsReq : StarRoadsHandler<GBAEBIHKFJO>
{
    protected override async Task Handle(Connection connection, StarRoadsManager manager, GBAEBIHKFJO req)
    {
        var retcode = manager.ActivateTech(req.GHMHMKINNEJ);
        if (retcode == Retcode.RetSucc) await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsActivateTechScRsp(req.GHMHMKINNEJ, retcode));
    }
}

/// <summary>Reading progress of a fiction (OKDJDLGIJPO): KMLMHJHDMCN = chapter, EMIAIOMOLPO = sequence.</summary>
[Opcode(CmdIds.OKDJDLGIJPO)]
public sealed class HandlerStarRoadsFictionCheckpointCsReq : StarRoadsHandler<OKDJDLGIJPO>
{
    protected override async Task Handle(Connection connection, StarRoadsManager manager, OKDJDLGIJPO req)
    {
        var result = manager.SaveFictionCheckpoint(req.KMLMHJHDMCN, req.EMIAIOMOLPO);
        if (result == Retcode.RetSucc) await manager.FlushAsync();
        await connection.SendPacket(new PacketStarRoadsFictionCheckpointScRsp(req, result));
    }
}
