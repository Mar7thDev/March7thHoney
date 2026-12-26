using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Music;

public class PacketMusicRhythmStartLevelScRsp : BasePacket
{
    public PacketMusicRhythmStartLevelScRsp(MusicRhythmStartLevelScRsp response) : base(CmdIds.MusicRhythmStartLevelScRsp)
    {
        SetData(response);
    }
}
