using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.BattlePass;

public class PacketBuyBpLevelScRsp : BasePacket
{
    public PacketBuyBpLevelScRsp(Retcode retcode) : base(CmdIds.BuyBpLevelScRsp)
    {
        SetData(new BuyBpLevelScRsp { Retcode = (uint)retcode });
    }
}
