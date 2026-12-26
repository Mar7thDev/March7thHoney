using Google.Protobuf;
using March7thHoney.Kcp;

namespace March7thHoney.GameServer.Server.Packet.Send.TrackPhoto;

public sealed class PacketTrackPhoto : BasePacket
{
    public PacketTrackPhoto(ushort commandId, IMessage message) : base(commandId) => SetData(message);
}
