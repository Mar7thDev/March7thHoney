using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Player;

public class PacketTakePictureScRsp : BasePacket
{
    public PacketTakePictureScRsp() : base(CmdIds.TakePictureScRsp)
    {
        SetData(new TakePictureScRsp());
    }
}
