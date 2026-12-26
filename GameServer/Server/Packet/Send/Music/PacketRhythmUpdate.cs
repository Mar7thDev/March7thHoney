using Google.Protobuf;
using March7thHoney.Kcp;

namespace March7thHoney.GameServer.Server.Packet.Send.Music;

public sealed class PacketRhythmUpdate : BasePacket
{
    public PacketRhythmUpdate(ushort commandId, IMessage message) : base(commandId) => SetData(message);
}
