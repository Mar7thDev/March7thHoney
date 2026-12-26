using March7thHoney.GameServer.Game.Activity.FlyingSaucer;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet.Send.FlyingSaucer;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.FlyingSaucer;

// The shooter inside the flying saucer (client module RaidenModule). The requests are unnamed in the 5.0 dump, but the
// module sends each one together with the command id of the reply it waits for. Levels whose LevelSettings.GameMode is
// Roller are confirmed by the client alone and send no enter, transfer or revive point request.

/// <summary>Enter a level from the map (PEBDNBOFPEJ): level IGOOJKMPMDC, entrance entity GBNDACHEEGE.</summary>
[Opcode(CmdIds.PEBDNBOFPEJ)]
public sealed class HandlerEnterRaidenGameCsReq : Handler<PEBDNBOFPEJ>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, PEBDNBOFPEJ req)
    {
        var session = player.GetComponent<FlyingSaucerManager>().EnterLevel(req.IGOOJKMPMDC, req.GBNDACHEEGE);
        await connection.SendPacket(new PacketEnterRaidenGameScRsp(session));
    }
}

/// <summary>Move from the running level to another one (KMKMFKDNOKB). PHDBGKBIKHM is the session being left.</summary>
[Opcode(CmdIds.KMKMFKDNOKB)]
public sealed class HandlerRaidenGameTransferCsReq : Handler<KMKMFKDNOKB>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, KMKMFKDNOKB req)
    {
        var session = player.GetComponent<FlyingSaucerManager>()
            .EnterLevel(req.IGOOJKMPMDC, req.GBNDACHEEGE, req.PHDBGKBIKHM);
        await connection.SendPacket(new PacketRaidenGameTransferScRsp(req.PHDBGKBIKHM, session));
    }
}

/// <summary>Leave the level (KBAPJIKDAIA): exit AIILCPNGBBN, session PHDBGKBIKHM.</summary>
[Opcode(CmdIds.KBAPJIKDAIA)]
public sealed class HandlerLeaveRaidenGameCsReq : Handler<KBAPJIKDAIA>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, KBAPJIKDAIA req)
    {
        var sessions = player.GetComponent<FlyingSaucerManager>().LeaveLevel(req.PHDBGKBIKHM, req.AIILCPNGBBN);
        await connection.SendPacket(new PacketLeaveRaidenGameScRsp(req, sessions,
            player.SceneInstance?.ClientPosVersion ?? 0));
    }
}

/// <summary>Reached a revive point (FIAKKOMHMDI).</summary>
[Opcode(CmdIds.FIAKKOMHMDI)]
public sealed class HandlerUpdateRaidenRevivePointCsReq : Handler<FIAKKOMHMDI>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, FIAKKOMHMDI req)
    {
        var updated = player.GetComponent<FlyingSaucerManager>()
            .UpdateLevelRevivePoint(req.JKIHICLOPKM, req.GNIDDPLCHGA);
        await connection.SendPacket(new PacketUpdateRaidenRevivePointScRsp(
            updated ? Retcode.RetSucc : Retcode.RetReqParaInvalid, req));
    }
}

/// <summary>Revive for a revival coin (FMNFGAAOGJK).</summary>
[Opcode(CmdIds.FMNFGAAOGJK)]
public sealed class HandlerRaidenReviveCsReq : Handler<FMNFGAAOGJK>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, FMNFGAAOGJK req)
    {
        var retcode = await player.GetComponent<FlyingSaucerManager>().Revive(req.JKIHICLOPKM);
        await connection.SendPacket(new PacketRaidenReviveScRsp(retcode, req.JKIHICLOPKM));
    }
}

/// <summary>Choose the difficulty (KOFKFDCOFPL): GPKMILCHAJA = RaidenDifficulty.</summary>
[Opcode(CmdIds.KOFKFDCOFPL)]
public sealed class HandlerSetRaidenDifficultyCsReq : Handler<KOFKFDCOFPL>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, KOFKFDCOFPL req)
    {
        var saucer = player.GetComponent<FlyingSaucerManager>();
        var retcode = saucer.SetDifficulty(req.GPKMILCHAJA);
        await connection.SendPacket(new PacketSetRaidenDifficultyScRsp(retcode, saucer.ToGlobalProto()));
    }
}

/// <summary>Buy talents (EHJCJJIFIJL): BDGMNPIJDDL = RaidenSkill ids.</summary>
[Opcode(CmdIds.EHJCJJIFIJL)]
public sealed class HandlerUnlockRaidenTalentCsReq : Handler<EHJCJJIFIJL>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, EHJCJJIFIJL req)
    {
        var saucer = player.GetComponent<FlyingSaucerManager>();
        var retcode = saucer.UnlockTalents(req.BDGMNPIJDDL);
        await connection.SendPacket(new PacketUnlockRaidenTalentScRsp(retcode, saucer.ToRaidenProto()));
    }
}

/// <summary>Refund talents (CDPFLPAKHEJ): BDGMNPIJDDL = RaidenSkill ids.</summary>
[Opcode(CmdIds.CDPFLPAKHEJ)]
public sealed class HandlerResetRaidenTalentsCsReq : Handler<CDPFLPAKHEJ>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, CDPFLPAKHEJ req)
    {
        var saucer = player.GetComponent<FlyingSaucerManager>();
        var retcode = saucer.ResetTalents(req.BDGMNPIJDDL);
        await connection.SendPacket(new PacketResetRaidenTalentsScRsp(retcode, saucer.ToRaidenProto()));
    }
}
