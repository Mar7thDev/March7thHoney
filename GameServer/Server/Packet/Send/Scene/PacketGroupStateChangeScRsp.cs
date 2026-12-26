using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Scene;

public sealed class PacketGroupStateChangeScRsp : BasePacket
{
    public PacketGroupStateChangeScRsp(Retcode result, GroupStateInfo? state) : base(CmdIds.GroupStateChangeScRsp)
    {
        var response = new GroupStateChangeScRsp { Retcode = (uint)result };
        if (state != null) response.GroupStateInfo = state;
        SetData(response);
    }
}
