using March7thHoney.GameServer.Game.Player;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Archive;

public class PacketGetUpdatedArchiveDataScRsp : BasePacket
{
    public PacketGetUpdatedArchiveDataScRsp(PlayerInstance player) : base(CmdIds.GetUpdatedArchiveDataScRsp)
    {
        SetData(new GetUpdatedArchiveDataScRsp { ArchiveData = PacketGetArchiveDataScRsp.Build(player) });
    }
}
