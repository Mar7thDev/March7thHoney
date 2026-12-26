using March7thHoney.GameServer.Game.Activity.MusicRhythm;
using March7thHoney.GameServer.Server.Packet.Send.Music;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Music;

[Opcode(CmdIds.MusicRhythmFinishLevelCsReq)]
public class HandlerMusicRhythmFinishLevelCsReq : Handler<MusicRhythmFinishLevelCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, MusicRhythmFinishLevelCsReq req)
    {
        var response = await player.GetComponent<MusicRhythmManager>().Finish(req);
        await connection.SendPacket(new PacketMusicRhythmFinishLevelScRsp(response));
    }
}
