using March7thHoney.Database.Inventory;
using March7thHoney.GameServer.Game.Activity.BenefitV3;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.BenefitV3;

// Scratch card replies, read by the client's ActivityBenefitV3Activity. JKCOAIGJMMM is retcode. The notify for a term's
// remaining scratches (INPGOLIMGEL, 11029) is not sent: that number only grows at the daily reset.

/// <summary>GetData reply (CGOOACCGLOM, 11034): CDLMIIEGGCB = open terms, NCOCCKBCPPO = open cards.</summary>
public class PacketBenefitV3GetDataScRsp : BasePacket
{
    public PacketBenefitV3GetDataScRsp(BenefitV3Manager manager) : base(CmdIds.CGOOACCGLOM)
    {
        SetData(manager.ToProto());
    }
}

/// <summary>Scratch reply (EHNLCFANCAG, 11040): the card's scratched slots and the items of the new ones.</summary>
public class PacketBenefitV3ScratchScRsp : BasePacket
{
    public PacketBenefitV3ScratchScRsp(Retcode retcode, uint cardIndex, IEnumerable<int> slots,
        IEnumerable<ItemData> items) : base(CmdIds.EHNLCFANCAG)
    {
        var proto = new EHNLCFANCAG
        {
            JKCOAIGJMMM = (uint)retcode,
            AAIDCOJPLCI = cardIndex,
            DJOBNPIAEJP = new ItemList()
        };
        proto.LFLFEKEAOCL.AddRange(BenefitV3Manager.ToSlotProto(slots));
        proto.DJOBNPIAEJP.ItemList_.AddRange(items.Select(x => x.ToProto()));
        SetData(proto);
    }
}

/// <summary>Share reply (MPLGGHFBFOB, 11025): JIAEAABJHBC = term id, DJOBNPIAEJP = the items.</summary>
public class PacketBenefitV3TakeDivideRewardScRsp : BasePacket
{
    public PacketBenefitV3TakeDivideRewardScRsp(Retcode retcode, uint termId, IEnumerable<ItemData> items)
        : base(CmdIds.MPLGGHFBFOB)
    {
        var proto = new MPLGGHFBFOB
        {
            JKCOAIGJMMM = (uint)retcode,
            JIAEAABJHBC = termId,
            DJOBNPIAEJP = new ItemList()
        };
        proto.DJOBNPIAEJP.ItemList_.AddRange(items.Select(x => x.ToProto()));
        SetData(proto);
    }
}
