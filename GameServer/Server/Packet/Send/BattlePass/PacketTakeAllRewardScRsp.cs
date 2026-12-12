using March7thHoney.Database.Inventory;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.BattlePass;

public class PacketTakeAllRewardScRsp : BasePacket
{
    public PacketTakeAllRewardScRsp(Retcode retcode, List<ItemData> items) : base(CmdIds.TakeAllRewardScRsp)
    {
        var proto = new TakeAllRewardScRsp
        {
            Retcode = (uint)retcode,
            Reward = new ItemList()
        };
        proto.Reward.ItemList_.Add(items.Select(item => item.ToProto()));
        SetData(proto);
    }
}
