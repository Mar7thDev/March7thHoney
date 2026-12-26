using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.LimaoNews;

public sealed class PacketLimaoNewsDataChangeScNotify : BasePacket
{
    public PacketLimaoNewsDataChangeScNotify(LimaoNewsDataChangeScNotify changes) : base(CmdIds.LimaoNewsDataChangeScNotify)
    {
        SetData(changes);
    }
}

public sealed class PacketLimaoNewsGetDataScRsp : BasePacket
{
    public PacketLimaoNewsGetDataScRsp(LimaoNewsGetDataScRsp data) : base(CmdIds.LimaoNewsGetDataScRsp)
    {
        SetData(data);
    }
}

public sealed class PacketLimaoNewsSubmitPostScRsp : BasePacket
{
    public PacketLimaoNewsSubmitPostScRsp(Retcode result, PBLBAAMLNLH? post) : base(CmdIds.LimaoNewsSubmitPostScRsp)
    {
        var response = new LimaoNewsSubmitPostScRsp { Retcode = (uint)result };
        if (post != null) response.AMFEFIDDMDA = post;
        SetData(response);
    }
}
