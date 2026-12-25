using March7thHoney.Database.Inventory;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.BattlePass;

public class PacketTakeBpRewardScRsp : BasePacket
{
    public PacketTakeBpRewardScRsp(Retcode retcode, List<ItemData> items) : base(CmdIds.TakeBpRewardScRsp)
    {
        var proto = new TakeBpRewardScRsp
        {
            Retcode = (uint)retcode,
            Reward = new ItemList()
        };
        proto.Reward.ItemList_.Add(items.Select(item => item.ToProto()));
        SetData(proto);
    }
}
