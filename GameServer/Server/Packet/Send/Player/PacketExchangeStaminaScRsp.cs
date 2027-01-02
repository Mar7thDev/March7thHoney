using March7thHoney.Data.Excel;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Player;

public class PacketExchangeStaminaScRsp : BasePacket
{
    public PacketExchangeStaminaScRsp(Retcode retcode, int exchangeTimes, StaminaSaleConfigExcel? sale = null,
        long lastRecoverTime = 0) : base(CmdIds.ExchangeStaminaScRsp)
    {
        var proto = new ExchangeStaminaScRsp
        {
            Retcode = (uint)retcode,
            ExchangeTimes = (uint)exchangeTimes,
            StaminaAdd = (uint)(sale?.ToStamina ?? 0),
            LastRecoverTime = lastRecoverTime
        };

        if (sale != null)
            foreach (var (itemId, amount) in sale.Price)
                if (itemId > 0 && amount > 0)
                    proto.ItemCostList.Add(new ItemCost
                    {
                        PileItem = new PileItem { ItemId = (uint)itemId, ItemNum = (uint)amount }
                    });

        SetData(proto);
    }
}
