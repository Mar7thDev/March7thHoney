using March7thHoney.Database.Inventory;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Scene;

public class PacketCocoonSweepScRsp : BasePacket
{
    public PacketCocoonSweepScRsp(Retcode code, int cocoonId) : base(CmdIds.CocoonSweepScRsp)
    {
        SetData(new CocoonSweepScRsp
        {
            Retcode = (uint)code,
            CocoonId = (uint)cocoonId
        });
    }

    public PacketCocoonSweepScRsp(int cocoonId, int sweepCount, List<ItemData> drops, List<ItemData> bonus) : base(CmdIds.CocoonSweepScRsp)
    {
        var multiple = new ItemList();
        multiple.ItemList_.AddRange(bonus.Select(drop => drop.ToProto()));
        var normal = new ItemList();
        normal.ItemList_.AddRange(drops.Select(drop => drop.ToProto()));

        SetData(new CocoonSweepScRsp
        {
            Retcode = (uint)Retcode.RetSucc,
            CocoonId = (uint)cocoonId,
            DropData = normal,
            MultipleDropData = multiple,
            NCEFJFOHGBI = (uint)sweepCount
        });
    }
}
