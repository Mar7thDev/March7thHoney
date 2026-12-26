using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.TalkEvent;

public class PacketFinishFirstTalkByPerformanceNpcScRsp : BasePacket
{
    public PacketFinishFirstTalkByPerformanceNpcScRsp(uint performanceId, Retcode result) : base(
        CmdIds.FinishFirstTalkByPerformanceNpcScRsp)
    {
        SetData(new FinishFirstTalkByPerformanceNpcScRsp
        {
            PerformanceId = performanceId,
            Retcode = (uint)result,
            Reward = new ItemList()
        });
    }
}