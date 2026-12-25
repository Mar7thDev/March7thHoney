using March7thHoney.GameServer.Game.Activity.ChallengeHoriz;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.ChallengeHoriz;

// Our Wondrous Journey (我见奇旅) replies. The dump leaves the command group 10802-10860 unnamed. Field roles were read
// from the client's converter MPPKEEOKLKG; JKCOAIGJMMM is the retcode and KHFHNDEBGDH the run in every message.

/// <summary>GetCurrentNode reply (MEEDKOKCPPK, 10851): AAAHKPNPMIF = the node in progress, absent when there is none.</summary>
public class PacketChallengeHorizGetCurrentNodeScRsp : BasePacket
{
    public PacketChallengeHorizGetCurrentNodeScRsp(ChallengeHorizManager manager) : base(CmdIds.MEEDKOKCPPK)
    {
        SetData(new MEEDKOKCPPK { AAAHKPNPMIF = manager.ToCurrentNodeProto() });
    }
}

/// <summary>
///     GetData reply (DBPPOFOBJAB, 10847): the run, the running season's history (the client fails without it) and one
///     summary per season. BPGICLCCHNI is not read by the client and is left out.
/// </summary>
public class PacketChallengeHorizGetDataScRsp : BasePacket
{
    public PacketChallengeHorizGetDataScRsp(ChallengeHorizManager manager) : base(CmdIds.DBPPOFOBJAB)
    {
        var proto = new DBPPOFOBJAB
        {
            KHFHNDEBGDH = manager.ToRunProto(),
            LNGLLPJFMJA = manager.ToCurrentHistoryProto()
        };
        proto.ADAMNMFBEDF.AddRange(manager.ToSeasonSummariesProto());
        SetData(proto);
    }
}

/// <summary>StartChallenge reply (IAMLEAKDNBJ, 10860).</summary>
public class PacketChallengeHorizStartRunScRsp : BasePacket
{
    public PacketChallengeHorizStartRunScRsp(Retcode retcode, ChallengeHorizManager manager) : base(CmdIds.IAMLEAKDNBJ)
    {
        SetData(new IAMLEAKDNBJ
        {
            JKCOAIGJMMM = (uint)retcode,
            KHFHNDEBGDH = retcode == Retcode.RetSucc ? manager.ToRunProto() : null
        });
    }
}

/// <summary>ReplaceSquad reply (NOLCKCDFBFC, 10823).</summary>
public class PacketChallengeHorizReplaceSquadScRsp : BasePacket
{
    public PacketChallengeHorizReplaceSquadScRsp(Retcode retcode, ChallengeHorizManager manager) : base(
        CmdIds.NOLCKCDFBFC)
    {
        SetData(new NOLCKCDFBFC
        {
            JKCOAIGJMMM = (uint)retcode,
            KHFHNDEBGDH = retcode == Retcode.RetSucc ? manager.ToRunProto() : null
        });
    }
}

/// <summary>SetNodeLineup reply (DNGHKMOFKIL, 10853).</summary>
public class PacketChallengeHorizSetNodeLineupScRsp : BasePacket
{
    public PacketChallengeHorizSetNodeLineupScRsp(Retcode retcode) : base(CmdIds.DNGHKMOFKIL)
    {
        SetData(new DNGHKMOFKIL { JKCOAIGJMMM = (uint)retcode });
    }
}

/// <summary>CheckNodeStart reply (GBIHKKHJLID, 10841): AGOCDNJGJBG = nodes in conflict with the team.</summary>
public class PacketChallengeHorizCheckNodeStartScRsp : BasePacket
{
    public PacketChallengeHorizCheckNodeStartScRsp(Retcode retcode, IEnumerable<int> conflicts) : base(
        CmdIds.GBIHKKHJLID)
    {
        var proto = new GBIHKKHJLID { JKCOAIGJMMM = (uint)retcode };
        proto.AGOCDNJGJBG.AddRange(conflicts.Select(x => (uint)x));
        SetData(proto);
    }
}

/// <summary>StartNode reply (ONNGDFEBMCC, 10858): AAAHKPNPMIF = the node entered.</summary>
public class PacketChallengeHorizStartNodeScRsp : BasePacket
{
    public PacketChallengeHorizStartNodeScRsp(Retcode retcode, ChallengeHorizManager manager) : base(
        CmdIds.ONNGDFEBMCC)
    {
        SetData(new ONNGDFEBMCC
        {
            JKCOAIGJMMM = (uint)retcode,
            AAAHKPNPMIF = retcode == Retcode.RetSucc ? manager.ToCurrentNodeProto() : null
        });
    }
}

/// <summary>Leave reply (DIDOIEBPELO, 10802).</summary>
public class PacketChallengeHorizLeaveScRsp : BasePacket
{
    public PacketChallengeHorizLeaveScRsp() : base(CmdIds.DIDOIEBPELO)
    {
        SetData(new DIDOIEBPELO());
    }
}

/// <summary>Restart reply (CELLJKMDOGK, 10817).</summary>
public class PacketChallengeHorizRestartScRsp : BasePacket
{
    public PacketChallengeHorizRestartScRsp(Retcode retcode, ChallengeHorizManager manager) : base(CmdIds.CELLJKMDOGK)
    {
        SetData(new CELLJKMDOGK
        {
            JKCOAIGJMMM = (uint)retcode,
            KHFHNDEBGDH = retcode == Retcode.RetSucc ? manager.ToRunProto() : null
        });
    }
}

/// <summary>Rollback reply (PABCPKKIFNH, 10826).</summary>
public class PacketChallengeHorizRollbackScRsp : BasePacket
{
    public PacketChallengeHorizRollbackScRsp(Retcode retcode) : base(CmdIds.PABCPKKIFNH)
    {
        SetData(new PABCPKKIFNH { JKCOAIGJMMM = (uint)retcode });
    }
}

/// <summary>FinishRun reply (FIBLLHIIDCG, 10828).</summary>
public class PacketChallengeHorizFinishRunScRsp : BasePacket
{
    public PacketChallengeHorizFinishRunScRsp(Retcode retcode) : base(CmdIds.FIBLLHIIDCG)
    {
        SetData(new FIBLLHIIDCG { JKCOAIGJMMM = (uint)retcode });
    }
}

/// <summary>ChooseAvatarBuff reply (PJKIBPLJBFP, 10812).</summary>
public class PacketChallengeHorizChooseBuffScRsp : BasePacket
{
    public PacketChallengeHorizChooseBuffScRsp(Retcode retcode, ChallengeHorizManager manager) : base(
        CmdIds.PJKIBPLJBFP)
    {
        SetData(new PJKIBPLJBFP
        {
            JKCOAIGJMMM = (uint)retcode,
            KHFHNDEBGDH = retcode == Retcode.RetSucc ? manager.ToRunProto() : null
        });
    }
}

/// <summary>RefreshAvatarBuff reply (NJONCJPPHJN, 10829): PAHPDBKIBBK = rerolls left, GKOJIOBCJLA = new candidates.</summary>
public class PacketChallengeHorizRefreshBuffScRsp : BasePacket
{
    public PacketChallengeHorizRefreshBuffScRsp(Retcode retcode, ChallengeHorizManager manager) : base(
        CmdIds.NJONCJPPHJN)
    {
        var pending = retcode == Retcode.RetSucc ? manager.ToPendingBuffProto() : null;
        SetData(new NJONCJPPHJN
        {
            JKCOAIGJMMM = (uint)retcode,
            PAHPDBKIBBK = pending?.PAHPDBKIBBK ?? 0,
            GKOJIOBCJLA = pending
        });
    }
}

/// <summary>Submit reply (HJDACBGEOJB, 10819).</summary>
public class PacketChallengeHorizSubmitResultScRsp : BasePacket
{
    public PacketChallengeHorizSubmitResultScRsp(Retcode retcode) : base(CmdIds.HJDACBGEOJB)
    {
        SetData(new HJDACBGEOJB { JKCOAIGJMMM = (uint)retcode });
    }
}

/// <summary>Claim reply (ABPOKALGEBJ, 10811): DJOBNPIAEJP = star count and items of every line paid.</summary>
public class PacketChallengeHorizTakeRewardScRsp : BasePacket
{
    public PacketChallengeHorizTakeRewardScRsp(Retcode retcode, List<OCCDNAKGKIP> rewards) : base(CmdIds.ABPOKALGEBJ)
    {
        var proto = new ABPOKALGEBJ { JKCOAIGJMMM = (uint)retcode };
        proto.DJOBNPIAEJP.AddRange(rewards);
        SetData(proto);
    }
}

/// <summary>History reply (MPCNKPFOOLI, 10824): LJMNNBMALLL = uid, NJHMPCBIHNK = that player's season.</summary>
public class PacketChallengeHorizGetHistoryScRsp : BasePacket
{
    public PacketChallengeHorizGetHistoryScRsp(uint uid, uint groupId) : base(CmdIds.MPCNKPFOOLI)
    {
        SetData(new MPCNKPFOOLI
        {
            LJMNNBMALLL = uid,
            NJHMPCBIHNK = ChallengeHorizManager.ToHistoryProto((int)uid, (int)groupId)
        });
    }
}

/// <summary>GetRecords reply (CJCPIFJJGLB, 10834).</summary>
public class PacketChallengeHorizGetSupportRecordsScRsp : BasePacket
{
    public PacketChallengeHorizGetSupportRecordsScRsp(ChallengeHorizManager manager) : base(CmdIds.CJCPIFJJGLB)
    {
        SetData(manager.ToSupportRecordsProto());
    }
}

/// <summary>GetAssistUsage reply (LNOGBIMEJED, 10844): NMIENAFCICC = one row per friend.</summary>
public class PacketChallengeHorizGetAssistUsageScRsp : BasePacket
{
    public PacketChallengeHorizGetAssistUsageScRsp(ChallengeHorizManager manager) : base(CmdIds.LNOGBIMEJED)
    {
        var proto = new LNOGBIMEJED();
        proto.NMIENAFCICC.AddRange(manager.ToAssistUsageProto());
        SetData(proto);
    }
}

/// <summary>Report reply (HFICNKIEDKE, 10843).</summary>
public class PacketChallengeHorizReportScRsp : BasePacket
{
    public PacketChallengeHorizReportScRsp() : base(CmdIds.HFICNKIEDKE)
    {
        SetData(new HFICNKIEDKE());
    }
}

/// <summary>
///     State change (FACOPPPLNFC, 10836), a oneof the client dispatches in LOBMPKNHDGE.EOFEHHHGKNG: run finished, run,
///     season history, node settled, node results removed, result to decide, plans removed, blessing to choose.
/// </summary>
public class PacketChallengeHorizStateScNotify : BasePacket
{
    public PacketChallengeHorizStateScNotify(FACOPPPLNFC proto) : base(CmdIds.FACOPPPLNFC)
    {
        SetData(proto);
    }
}
