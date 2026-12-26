using March7thHoney.GameServer.Game.Activity.MusicRhythm;
using March7thHoney.GameServer.Server.Packet.Send.Music;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Music;

[Opcode(CmdIds.MusicRhythmSaveSongConfigDataCsReq)]
public class HandlerMusicRhythmSaveSongConfigDataCsReq : Handler<MusicRhythmSaveSongConfigDataCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, MusicRhythmSaveSongConfigDataCsReq req)
    {
        var response = await player.GetComponent<MusicRhythmManager>().Save(req);
        await connection.SendPacket(new PacketMusicRhythmSaveSongConfigDataScRsp(response));
    }
}
