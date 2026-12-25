using March7thHoney.GameServer.Game.Activity.StarRoads;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.StarRoads;

/// <summary>
///     GetData reply (GOKKFPGPKDG) of an account without progress: both lists empty and FEOONKKLCHA present but empty,
///     as the client's stand-in builds it. Progress is not stored yet.
/// </summary>
public class PacketStarRoadsGetDataScRsp : BasePacket
{
    public PacketStarRoadsGetDataScRsp() : base(CmdIds.GOKKFPGPKDG)
    {
        SetData(new GOKKFPGPKDG { FEOONKKLCHA = new IOIODMKIBCI() });
    }
}

/// <summary>Enter reply (FBIENCBGMEF): the galaxy's state. JEMPFGDENCA is always set by the stand-in.</summary>
public class PacketStarRoadsEnterGalaxyScRsp : BasePacket
{
    public PacketStarRoadsEnterGalaxyScRsp(EMHDIPGDLIK? galaxy) : base(CmdIds.FBIENCBGMEF)
    {
        SetData(galaxy == null
            ? new FBIENCBGMEF { JKCOAIGJMMM = (uint)Retcode.RetReqParaInvalid }
            : new FBIENCBGMEF { CDOOEKCFFPD = galaxy, JEMPFGDENCA = true });
    }
}

/// <summary>Facility operation reply (AEGOHPHIEIE): the action and the facility.</summary>
public class PacketStarRoadsOperateFacilityScRsp : BasePacket
{
    public PacketStarRoadsOperateFacilityScRsp(BABBPHKLEAF action, GACPIDOGGLB facility) : base(CmdIds.AEGOHPHIEIE)
    {
        SetData(new AEGOHPHIEIE { NCKLLHBKJCE = action, NCEEEKABNIA = facility });
    }
}

/// <summary>Planet operation reply (GNPFLJDAOLC): the action, the planet and its slots.</summary>
public class PacketStarRoadsOperatePlanetScRsp : BasePacket
{
    public PacketStarRoadsOperatePlanetScRsp(EOGDFDDOMFB request) : base(CmdIds.GNPFLJDAOLC)
    {
        SetData(new GNPFLJDAOLC
        {
            NCKLLHBKJCE = request.NCKLLHBKJCE,
            LOBPHAPPNNP = request.LOBPHAPPNNP,
            KDMPDCEPELF = StarRoadsManager.GetPlanetSlots(request)
        });
    }
}

/// <summary>State change notify (KJLLMHOLADK).</summary>
public class PacketStarRoadsChangeScNotify : BasePacket
{
    public PacketStarRoadsChangeScNotify(LFPJEHMINAN change) : base(CmdIds.KJLLMHOLADK)
    {
        SetData(new KJLLMHOLADK { DGNGMJMPFGK = { change } });
    }
}

/// <summary>End of round reply (IDGHKAIDFHD): retcode only.</summary>
public class PacketStarRoadsEndRoundScRsp : BasePacket
{
    public PacketStarRoadsEndRoundScRsp() : base(CmdIds.IDGHKAIDFHD)
    {
        SetData(new IDGHKAIDFHD());
    }
}
