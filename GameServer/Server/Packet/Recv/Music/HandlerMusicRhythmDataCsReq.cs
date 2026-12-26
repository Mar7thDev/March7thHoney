using March7thHoney.GameServer.Game.Activity.MusicRhythm;
using March7thHoney.GameServer.Server.Packet.Send.Music;
using March7thHoney.Kcp;

namespace March7thHoney.GameServer.Server.Packet.Recv.Music;

[Opcode(CmdIds.MusicRhythmDataCsReq)]
public class HandlerMusicRhythmDataCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var response = player.GetComponent<MusicRhythmManager>().GetData();
        await connection.SendPacket(new PacketMusicRhythmDataScRsp(response));

        // Unlock max difficulty level
        await connection.SendPacket(CmdIds.MusicRhythmMaxDifficultyLevelsUnlockNotify);
    }
}
