using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.ContentPackage;

public class PacketContentPackageSyncDataScNotify : BasePacket
{
    public PacketContentPackageSyncDataScNotify(ContentPackageData data) : base(CmdIds.ContentPackageSyncDataScNotify)
    {
        SetData(new ContentPackageSyncDataScNotify { Data = data });
    }
}
