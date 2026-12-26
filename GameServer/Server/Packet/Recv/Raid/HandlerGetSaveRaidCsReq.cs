using March7thHoney.GameServer.Game.Activity.TrackPhoto;
using March7thHoney.GameServer.Server.Packet.Send.TrackPhoto;
using March7thHoney.GameServer.Server.Packet.Send.Activity.B51Racing;
using March7thHoney.GameServer.Server.Packet.Send.Raid;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Raid;

[Opcode(CmdIds.GetSaveRaidCsReq)]
public class HandlerGetSaveRaidCsReq : Handler<GetSaveRaidCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, GetSaveRaidCsReq req)
    {
        if (TrackPhotoManager.IsPhotoRaid(req.RaidId))
        {
            await connection.SendPacket(new PacketTrackPhoto(CmdIds.GetSaveRaidScRsp,
                new GetSaveRaidScRsp { RaidId = req.RaidId, WorldLevel = req.WorldLevel }));
            return;
        }

        if (player.B51RacingManager?.IsRacingRaid(req.RaidId) == true)
        {
            await connection.SendPacket(new PacketB51RacingData(CmdIds.GetSaveRaidScRsp,
                new GetSaveRaidScRsp { RaidId = req.RaidId, WorldLevel = req.WorldLevel }));
            return;
        }

        await connection.SendPacket(
            new PacketGetSaveRaidScRsp(player, (int)req.RaidId, (int)req.WorldLevel));
    }
}
