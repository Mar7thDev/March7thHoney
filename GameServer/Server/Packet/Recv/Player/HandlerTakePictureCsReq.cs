using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet.Send.Player;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Player;

[Opcode(CmdIds.TakePictureCsReq)]
public class HandlerTakePictureCsReq : Handler<TakePictureCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, TakePictureCsReq req)
    {
        await connection.SendPacket(new PacketTakePictureScRsp());
        if (player.MissionManager != null)
            await player.MissionManager.TriggerCountEvent(MissionFinishTypeEnum.TakePictureCnt);
    }
}
