using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.StarRoads;

/// <summary>GetData reply (GOKKFPGPKDG): galaxies, quests, tech tree and fiction progress.</summary>
public class PacketStarRoadsGetDataScRsp : BasePacket
{
    public PacketStarRoadsGetDataScRsp(GOKKFPGPKDG data) : base(CmdIds.GOKKFPGPKDG)
    {
        SetData(data);
    }
}

/// <summary>Enter reply (FBIENCBGMEF): the galaxy's state, JEMPFGDENCA on the first visit.</summary>
public class PacketStarRoadsEnterGalaxyScRsp : BasePacket
{
    public PacketStarRoadsEnterGalaxyScRsp(FBIENCBGMEF? galaxy) : base(CmdIds.FBIENCBGMEF)
    {
        SetData(galaxy ?? new FBIENCBGMEF { JKCOAIGJMMM = (uint)Retcode.RetReqParaInvalid });
    }
}

/// <summary>Leave reply (NOCPMHPDIPL): retcode only.</summary>
public class PacketStarRoadsLeaveGalaxyScRsp : BasePacket
{
    public PacketStarRoadsLeaveGalaxyScRsp(Retcode result) : base(CmdIds.NOCPMHPDIPL)
    {
        SetData(new NOCPMHPDIPL { JKCOAIGJMMM = (uint)result });
    }
}

/// <summary>Link reply (NFDDCAGEGJP): the operation and the link.</summary>
public class PacketStarRoadsOperateLinkScRsp : BasePacket
{
    public PacketStarRoadsOperateLinkScRsp(EKBCHDHEBPK request, Retcode retcode) : base(CmdIds.NFDDCAGEGJP)
    {
        SetData(new NFDDCAGEGJP
        {
            JKCOAIGJMMM = (uint)retcode, NCKLLHBKJCE = request.NCKLLHBKJCE, AGAJIPJKBFF = request.AGAJIPJKBFF
        });
    }
}

/// <summary>Planet base reply (LNEGOJFLIHE): the operation and the base the planet has now.</summary>
public class PacketStarRoadsOperateBaseScRsp : BasePacket
{
    public PacketStarRoadsOperateBaseScRsp(PONMLMCGLOP action, HODLNFBHGCM? planetBase, Retcode retcode)
        : base(CmdIds.LNEGOJFLIHE)
    {
        SetData(new LNEGOJFLIHE { JKCOAIGJMMM = (uint)retcode, NCKLLHBKJCE = action, PEDFLGGDHDP = planetBase });
    }
}

/// <summary>Satellite reply (AEGOHPHIEIE): the action and the satellite.</summary>
public class PacketStarRoadsOperateFacilityScRsp : BasePacket
{
    public PacketStarRoadsOperateFacilityScRsp(BABBPHKLEAF action, GACPIDOGGLB facility, Retcode retcode)
        : base(CmdIds.AEGOHPHIEIE)
    {
        SetData(new AEGOHPHIEIE { JKCOAIGJMMM = (uint)retcode, NCKLLHBKJCE = action, NCEEEKABNIA = facility });
    }
}

/// <summary>Slot reply (GNPFLJDAOLC): the action, the planet and all its slots.</summary>
public class PacketStarRoadsOperatePlanetScRsp : BasePacket
{
    public PacketStarRoadsOperatePlanetScRsp(EOGDFDDOMFB request, NBAKFPNDKFK? slots, Retcode retcode)
        : base(CmdIds.GNPFLJDAOLC)
    {
        SetData(new GNPFLJDAOLC
        {
            JKCOAIGJMMM = (uint)retcode,
            NCKLLHBKJCE = request.NCKLLHBKJCE,
            LOBPHAPPNNP = request.LOBPHAPPNNP,
            KDMPDCEPELF = slots
        });
    }
}

/// <summary>Buy reply (CDAANAPGCGC).</summary>
public class PacketStarRoadsBuySatelliteScRsp : BasePacket
{
    public PacketStarRoadsBuySatelliteScRsp(uint id, Retcode retcode) : base(CmdIds.CDAANAPGCGC)
    {
        SetData(new CDAANAPGCGC { JKCOAIGJMMM = (uint)retcode, BPLEMGODFNP = id });
    }
}

/// <summary>Attack reply (EEAPCMCIJNM). The client computes the outcome from the strengths it knows.</summary>
public class PacketStarRoadsChallengeScRsp : BasePacket
{
    public PacketStarRoadsChallengeScRsp(uint sectorId, Retcode retcode) : base(CmdIds.EEAPCMCIJNM)
    {
        SetData(new EEAPCMCIJNM { JKCOAIGJMMM = (uint)retcode, BPLEMGODFNP = sectorId });
    }
}

/// <summary>Map upload reply (ALMJNJMNGBN): retcode only.</summary>
public class PacketStarRoadsSyncStateScRsp : BasePacket
{
    public PacketStarRoadsSyncStateScRsp(Retcode retcode) : base(CmdIds.ALMJNJMNGBN)
    {
        SetData(new ALMJNJMNGBN { JKCOAIGJMMM = (uint)retcode });
    }
}

/// <summary>Region report reply (DMCDBDEEPOA): retcode only.</summary>
public class PacketStarRoadsReportRegionsScRsp : BasePacket
{
    public PacketStarRoadsReportRegionsScRsp(Retcode result) : base(CmdIds.DMCDBDEEPOA)
    {
        SetData(new DMCDBDEEPOA { JKCOAIGJMMM = (uint)result });
    }
}

/// <summary>End of day reply (IDGHKAIDFHD): retcode only.</summary>
public class PacketStarRoadsAdvanceScRsp : BasePacket
{
    public PacketStarRoadsAdvanceScRsp(Retcode retcode) : base(CmdIds.IDGHKAIDFHD)
    {
        SetData(new IDGHKAIDFHD { JKCOAIGJMMM = (uint)retcode });
    }
}

/// <summary>Story reply (GDLPGNCAGDC). The client marks the story read only when its id comes back.</summary>
public class PacketStarRoadsCompleteStoryScRsp : BasePacket
{
    public PacketStarRoadsCompleteStoryScRsp(uint storyId, Retcode retcode) : base(CmdIds.GDLPGNCAGDC)
    {
        SetData(new GDLPGNCAGDC { JKCOAIGJMMM = (uint)retcode, LNAHJENGELA = storyId });
    }
}

/// <summary>Guide reply (POCLKBGHLOH).</summary>
public class PacketStarRoadsFinishGuideScRsp : BasePacket
{
    public PacketStarRoadsFinishGuideScRsp(uint guideId, Retcode retcode) : base(CmdIds.POCLKBGHLOH)
    {
        SetData(new POCLKBGHLOH { JKCOAIGJMMM = (uint)retcode, JGPJHGGMFAF = guideId });
    }
}

/// <summary>Tech reply (NLHJOEEBFKG).</summary>
public class PacketStarRoadsActivateTechScRsp : BasePacket
{
    public PacketStarRoadsActivateTechScRsp(uint techId, Retcode retcode) : base(CmdIds.NLHJOEEBFKG)
    {
        SetData(new NLHJOEEBFKG { JKCOAIGJMMM = (uint)retcode, GHMHMKINNEJ = techId });
    }
}

/// <summary>Fiction progress reply (GBKLLIGAOOP): the chapter and the sequence, which the client compares.</summary>
public class PacketStarRoadsFictionCheckpointScRsp : BasePacket
{
    public PacketStarRoadsFictionCheckpointScRsp(OKDJDLGIJPO request, Retcode result) : base(CmdIds.GBKLLIGAOOP)
    {
        SetData(new GBKLLIGAOOP
        {
            JKCOAIGJMMM = (uint)result, KMLMHJHDMCN = request.KMLMHJHDMCN, EMIAIOMOLPO = request.EMIAIOMOLPO
        });
    }
}

/// <summary>State change notify (KJLLMHOLADK).</summary>
public class PacketStarRoadsChangeScNotify : BasePacket
{
    public PacketStarRoadsChangeScNotify(IEnumerable<LFPJEHMINAN> changes) : base(CmdIds.KJLLMHOLADK)
    {
        var proto = new KJLLMHOLADK();
        proto.DGNGMJMPFGK.AddRange(changes);
        SetData(proto);
    }
}

/// <summary>Settlement notify (GIFCIIODCMP): opens the result page of a finished galaxy.</summary>
public class PacketStarRoadsSettleScNotify : BasePacket
{
    public PacketStarRoadsSettleScNotify(GIFCIIODCMP settlement) : base(CmdIds.GIFCIIODCMP)
    {
        SetData(settlement);
    }
}
