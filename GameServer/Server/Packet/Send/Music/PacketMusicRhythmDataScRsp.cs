using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Music;

public class PacketMusicRhythmDataScRsp : BasePacket
{
    public PacketMusicRhythmDataScRsp(MusicRhythmDataScRsp response) : base(CmdIds.MusicRhythmDataScRsp)
    {
        SetData(response);
    }
}
