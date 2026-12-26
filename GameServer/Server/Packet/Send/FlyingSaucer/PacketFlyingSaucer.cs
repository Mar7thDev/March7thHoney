using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.FlyingSaucer;

// Replies of the flying saucer and Raiden commands. The client's saucer service throws on a failure code or a missing
// session, and its Raiden module matches a reply by command id and by the session id it echoes.

/// <summary>Global data reply (HALGCDDBNEN).</summary>
public class PacketFlyingSaucerGetDataScRsp : BasePacket
{
    public PacketFlyingSaucerGetDataScRsp(FHKACKCAGGA data) : base(CmdIds.HALGCDDBNEN)
    {
        SetData(new HALGCDDBNEN { NENIGJMDAME = data });
    }
}

/// <summary>Global data push (PBFFNLPBMMF): talent points, skills, heart fragments or skins changed.</summary>
public class PacketFlyingSaucerGlobalDataScNotify : BasePacket
{
    public PacketFlyingSaucerGlobalDataScNotify(FHKACKCAGGA data) : base(CmdIds.PBFFNLPBMMF)
    {
        SetData(new PBFFNLPBMMF { NENIGJMDAME = data });
    }
}

/// <summary>Skin change reply (FPMMMMGBFIB).</summary>
public class PacketFlyingSaucerChangeSkinScRsp : BasePacket
{
    public PacketFlyingSaucerChangeSkinScRsp(Retcode retcode, FHKACKCAGGA data) : base(CmdIds.FPMMMMGBFIB)
    {
        SetData(new FPMMMMGBFIB { JKCOAIGJMMM = (uint)retcode, NENIGJMDAME = data });
    }
}

/// <summary>Boarding reply (OGNNGDFDGMP).</summary>
public class PacketFlyingSaucerEnterScRsp : BasePacket
{
    public PacketFlyingSaucerEnterScRsp(DPGJOIHOIJP session) : base(CmdIds.OGNNGDFDGMP)
    {
        SetData(new OGNNGDFDGMP { CFDIKLBINHK = session });
    }
}

/// <summary>Leaving reply (ONBBDOPEFPG). No session is left, and the client accepts the reply without one.</summary>
public class PacketFlyingSaucerLeaveScRsp : BasePacket
{
    public PacketFlyingSaucerLeaveScRsp() : base(CmdIds.ONBBDOPEFPG)
    {
        SetData(new ONBBDOPEFPG());
    }
}

/// <summary>
///     Ground change reply (FGKHICHGHCK). PNPKDBOMDLP is the client position version: the client stores it in its map
///     (MapDef.ClientPosVersion) and reports it back with SceneUpdatePositionVersionNotify.
/// </summary>
public class PacketFlyingSaucerUpdateGroundScRsp : BasePacket
{
    public PacketFlyingSaucerUpdateGroundScRsp(DPGJOIHOIJP? session, int clientPosVersion) : base(CmdIds.FGKHICHGHCK)
    {
        var proto = new FGKHICHGHCK { CFDIKLBINHK = session, PNPKDBOMDLP = (uint)clientPosVersion };
        if (session == null) proto.JKCOAIGJMMM = (uint)Retcode.RetReqParaInvalid;
        SetData(proto);
    }
}

/// <summary>Saucer revive point reply (ICIIPKJIPLP).</summary>
public class PacketFlyingSaucerUpdateRevivePointScRsp : BasePacket
{
    public PacketFlyingSaucerUpdateRevivePointScRsp(DPGJOIHOIJP? session) : base(CmdIds.ICIIPKJIPLP)
    {
        var proto = new ICIIPKJIPLP { CFDIKLBINHK = session };
        if (session == null) proto.JKCOAIGJMMM = (uint)Retcode.RetReqParaInvalid;
        SetData(proto);
    }
}

public class PacketSetRaidenDifficultyScRsp : BasePacket
{
    public PacketSetRaidenDifficultyScRsp(Retcode retcode, FHKACKCAGGA data) : base(CmdIds.SetRaidenDifficultyScRsp)
    {
        SetData(new SetRaidenDifficultyScRsp { JKCOAIGJMMM = (uint)retcode, NENIGJMDAME = data });
    }
}

public class PacketUnlockRaidenTalentScRsp : BasePacket
{
    public PacketUnlockRaidenTalentScRsp(Retcode retcode, MIEMGAFFFDA data) : base(CmdIds.UnlockRaidenTalentScRsp)
    {
        SetData(new UnlockRaidenTalentScRsp { JKCOAIGJMMM = (uint)retcode, NENIGJMDAME = data });
    }
}

public class PacketResetRaidenTalentsScRsp : BasePacket
{
    public PacketResetRaidenTalentsScRsp(Retcode retcode, MIEMGAFFFDA data) : base(CmdIds.ResetRaidenTalentsScRsp)
    {
        SetData(new ResetRaidenTalentsScRsp { JKCOAIGJMMM = (uint)retcode, NENIGJMDAME = data });
    }
}

public class PacketEnterRaidenGameScRsp : BasePacket
{
    public PacketEnterRaidenGameScRsp(FFOAKLMLECC? session) : base(CmdIds.EnterRaidenGameScRsp)
    {
        var proto = new EnterRaidenGameScRsp { CFDIKLBINHK = session };
        if (session == null) proto.JKCOAIGJMMM = (uint)Retcode.RetReqParaInvalid;
        SetData(proto);
    }
}

public class PacketRaidenGameTransferScRsp : BasePacket
{
    public PacketRaidenGameTransferScRsp(ulong sourceSessionId, FFOAKLMLECC? session) : base(
        CmdIds.RaidenGameTransferScRsp)
    {
        var proto = new RaidenGameTransferScRsp { PHDBGKBIKHM = sourceSessionId, CFDIKLBINHK = session };
        if (session == null) proto.JKCOAIGJMMM = (uint)Retcode.RetReqParaInvalid;
        SetData(proto);
    }
}

/// <summary>
///     Leave reply. The client moves the player to the exit it echoes, and checks the saucer session against the saucer
///     the exit carries. PNPKDBOMDLP is the client position version, as in the saucer's ground change reply.
/// </summary>
public class PacketLeaveRaidenGameScRsp : BasePacket
{
    public PacketLeaveRaidenGameScRsp(KBAPJIKDAIA request, EEICMIDKAMJ? sessions, int clientPosVersion) : base(
        CmdIds.LeaveRaidenGameScRsp)
    {
        SetData(new LeaveRaidenGameScRsp
        {
            PHDBGKBIKHM = request.PHDBGKBIKHM,
            JKCOAIGJMMM = sessions == null ? (uint)Retcode.RetReqParaInvalid : 0,
            AIILCPNGBBN = sessions == null ? null : request.AIILCPNGBBN,
            CFDIKLBINHK = sessions,
            PNPKDBOMDLP = (uint)clientPosVersion
        });
    }
}

public class PacketRaidenReviveScRsp : BasePacket
{
    public PacketRaidenReviveScRsp(Retcode retcode, ulong sessionId) : base(CmdIds.RaidenReviveScRsp)
    {
        SetData(new RaidenReviveScRsp { JKCOAIGJMMM = (uint)retcode, JKIHICLOPKM = sessionId });
    }
}

public class PacketUpdateRaidenRevivePointScRsp : BasePacket
{
    public PacketUpdateRaidenRevivePointScRsp(Retcode retcode, FIAKKOMHMDI request) : base(
        CmdIds.UpdateRaidenRevivePointScRsp)
    {
        SetData(new UpdateRaidenRevivePointScRsp
        {
            JKCOAIGJMMM = (uint)retcode,
            GNIDDPLCHGA = request.GNIDDPLCHGA,
            JKIHICLOPKM = request.JKIHICLOPKM
        });
    }
}
