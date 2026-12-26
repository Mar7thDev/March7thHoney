using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Music;

public class PacketMusicRhythmFinishLevelScRsp : BasePacket
{
    public PacketMusicRhythmFinishLevelScRsp(MusicRhythmFinishLevelScRsp response) : base(CmdIds.MusicRhythmFinishLevelScRsp)
    {
        SetData(response);
    }
}
