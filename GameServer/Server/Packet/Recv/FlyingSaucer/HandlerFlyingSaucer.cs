using March7thHoney.GameServer.Game.Activity.FlyingSaucer;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet.Send.FlyingSaucer;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.FlyingSaucer;

// The flying saucer (client namespace RPG.Client.FlyingSaucer). Its requests are unnamed in the 5.0 dump. The client
// sends them through one generic call that names only the reply type, so which request a reply answers follows from the
// fields each async method fills in. None of them has been seen from a real client yet.

/// <summary>Get data (BLCHMANGNEG, empty): skins and Raiden talents, asked for when the saucer service starts.</summary>
[Opcode(CmdIds.BLCHMANGNEG)]
public sealed class HandlerFlyingSaucerGetDataCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var saucer = player.GetComponent<FlyingSaucerManager>();
        saucer.CollectSavedPickups();
        await connection.SendPacket(new PacketFlyingSaucerGetDataScRsp(saucer.ToGlobalProto()));
    }
}

/// <summary>Change skin (OEOOHKEFALK): NHBMHFEMGKP = UFOSkin id.</summary>
[Opcode(CmdIds.OEOOHKEFALK)]
public sealed class HandlerFlyingSaucerChangeSkinCsReq : Handler<OEOOHKEFALK>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, OEOOHKEFALK req)
    {
        var saucer = player.GetComponent<FlyingSaucerManager>();
        var retcode = saucer.ChangeSkin(req.NHBMHFEMGKP);
        await connection.SendPacket(new PacketFlyingSaucerChangeSkinScRsp(retcode, saucer.ToGlobalProto()));
    }
}

/// <summary>
///     Board (IGADHOBAIAN): group IMNGBHHAKAN, prop IFHDJGEFOFH, ground KOGINPDLJHL and motion LAOOMFFKKPD. The client
///     fills these four and leaves the nested entry DPDPGECAION empty.
/// </summary>
[Opcode(CmdIds.IGADHOBAIAN)]
public sealed class HandlerFlyingSaucerEnterCsReq : Handler<IGADHOBAIAN>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, IGADHOBAIAN req)
    {
        var session = player.GetComponent<FlyingSaucerManager>()
            .EnterSaucer(req.IMNGBHHAKAN, req.IFHDJGEFOFH, req.KOGINPDLJHL, req.LAOOMFFKKPD);
        await connection.SendPacket(new PacketFlyingSaucerEnterScRsp(session));
    }
}

/// <summary>Get out (BMJCOOHLLOJ, empty).</summary>
[Opcode(CmdIds.BMJCOOHLLOJ)]
public sealed class HandlerFlyingSaucerLeaveCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        player.GetComponent<FlyingSaucerManager>().LeaveSaucer();
        await connection.SendPacket(new PacketFlyingSaucerLeaveScRsp());
    }
}

/// <summary>Change ground (JOPLMBBECPH): motion KLDGMNCPKGO and ground KOGINPDLJHL.</summary>
[Opcode(CmdIds.JOPLMBBECPH)]
public sealed class HandlerFlyingSaucerUpdateGroundCsReq : Handler<JOPLMBBECPH>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, JOPLMBBECPH req)
    {
        var session = player.GetComponent<FlyingSaucerManager>().UpdateSaucerGround(req.KOGINPDLJHL, req.KLDGMNCPKGO);
        await connection.SendPacket(new PacketFlyingSaucerUpdateGroundScRsp(session,
            player.SceneInstance?.ClientPosVersion ?? 0));
    }
}

/// <summary>Set the saucer's revive point (OKNNPKOBGGM): GNIDDPLCHGA = revive point id.</summary>
[Opcode(CmdIds.OKNNPKOBGGM)]
public sealed class HandlerFlyingSaucerUpdateRevivePointCsReq : Handler<OKNNPKOBGGM>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, OKNNPKOBGGM req)
    {
        var session = player.GetComponent<FlyingSaucerManager>().UpdateSaucerRevivePoint(req.GNIDDPLCHGA);
        await connection.SendPacket(new PacketFlyingSaucerUpdateRevivePointScRsp(session));
    }
}
