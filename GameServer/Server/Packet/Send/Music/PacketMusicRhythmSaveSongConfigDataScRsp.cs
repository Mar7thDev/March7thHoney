using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Music;

public class PacketMusicRhythmSaveSongConfigDataScRsp : BasePacket
{
    public PacketMusicRhythmSaveSongConfigDataScRsp(MusicRhythmSaveSongConfigDataScRsp response) : base(CmdIds.MusicRhythmSaveSongConfigDataScRsp)
    {
        SetData(response);
    }
}
