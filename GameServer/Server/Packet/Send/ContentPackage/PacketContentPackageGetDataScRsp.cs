using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.ContentPackage;

public class PacketContentPackageGetDataScRsp : BasePacket
{
    public PacketContentPackageGetDataScRsp(ContentPackageData data) : base(CmdIds.ContentPackageGetDataScRsp)
    {
        SetData(new ContentPackageGetDataScRsp { Data = data });
    }
}
