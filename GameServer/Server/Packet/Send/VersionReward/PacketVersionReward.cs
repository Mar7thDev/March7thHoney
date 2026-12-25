using March7thHoney.GameServer.Game.Activity.VersionReward;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.VersionReward;

// Version reward replies, read by the client's ActivityVersionRewardModule. JKCOAIGJMMM is retcode. The progress notify
// (DataScNotify, 10989) is not sent: progress only moves inside the data query, whose reply carries the same fields.

/// <summary>
///     GetData reply (OIBAEEHOIDH, 10994): MJBHFCPNLKP = term id, KFLMINKOCEB = active days of this week,
///     CEEEPJHENGF = completed weeks, MAJAALIIMFK = claimed reward indexes. Term id 0 clears the client's data
///     (_ApplyServerData), which is how it learns that no term is running.
/// </summary>
public class PacketVersionRewardGetDataScRsp : BasePacket
{
    public PacketVersionRewardGetDataScRsp(VersionRewardManager manager) : base(CmdIds.OIBAEEHOIDH)
    {
        var proto = new OIBAEEHOIDH();
        if (manager.Refresh() is { } term)
        {
            proto.MJBHFCPNLKP = (uint)term.Id;
            proto.KFLMINKOCEB = (uint)manager.Data.WeekActiveDays;
            proto.CEEEPJHENGF = (uint)manager.Data.FinishedWeeks;
            proto.MAJAALIIMFK.AddRange(manager.Data.TakenIndexes.Select(x => (uint)x));
        }

        SetData(proto);
    }
}

/// <summary>DJOBNPIAEJP = the claimed reward indexes, each with its items.</summary>
public class PacketTakeWeeklyRewardScRsp : BasePacket
{
    public PacketTakeWeeklyRewardScRsp(Retcode retcode, IEnumerable<JFOAEPIMCCP> rewards)
        : base(CmdIds.TakeWeeklyRewardScRsp)
    {
        var proto = new TakeWeeklyRewardScRsp { JKCOAIGJMMM = (uint)retcode };
        proto.DJOBNPIAEJP.AddRange(rewards);
        SetData(proto);
    }
}

/// <summary>DJOBNPIAEJP = the claimed reward indexes, each with its items.</summary>
public class PacketTakeRepeatRewardScRsp : BasePacket
{
    public PacketTakeRepeatRewardScRsp(Retcode retcode, IEnumerable<JFOAEPIMCCP> rewards)
        : base(CmdIds.TakeRepeatRewardScRsp)
    {
        var proto = new TakeRepeatRewardScRsp { JKCOAIGJMMM = (uint)retcode };
        proto.DJOBNPIAEJP.AddRange(rewards);
        SetData(proto);
    }
}
