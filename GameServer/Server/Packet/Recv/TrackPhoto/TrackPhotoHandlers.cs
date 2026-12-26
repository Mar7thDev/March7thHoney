using March7thHoney.GameServer.Game.Activity.TrackPhoto;
using March7thHoney.GameServer.Server.Packet.Send.TrackPhoto;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.TrackPhoto;

[Opcode(CmdIds.GetTrackPhotoActivityDataCsReq)]
public sealed class HandlerGetTrackPhotoActivityDataCsReq : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        var response = player.GetComponent<TrackPhotoManager>().GetData();
        await connection.SendPacket(new PacketTrackPhoto(CmdIds.GetTrackPhotoActivityDataScRsp, response));
    }
}

[Opcode(CmdIds.StartTrackPhotoStageCsReq)]
public sealed class HandlerStartTrackPhotoStageCsReq : Handler<StartTrackPhotoStageCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, StartTrackPhotoStageCsReq req)
    {
        var response = player.GetComponent<TrackPhotoManager>().Start(req);
        await connection.SendPacket(new PacketTrackPhoto(CmdIds.StartTrackPhotoStageScRsp, response));
    }
}

[Opcode(CmdIds.SettleTrackPhotoStageCsReq)]
public sealed class HandlerSettleTrackPhotoStageCsReq : Handler<SettleTrackPhotoStageCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, SettleTrackPhotoStageCsReq req)
    {
        var response = await player.GetComponent<TrackPhotoManager>().Settle(req);
        await connection.SendPacket(new PacketTrackPhoto(CmdIds.SettleTrackPhotoStageScRsp, response));
    }
}

[Opcode(CmdIds.QuitTrackPhotoStageCsReq)]
public sealed class HandlerQuitTrackPhotoStageCsReq : Handler<QuitTrackPhotoStageCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, QuitTrackPhotoStageCsReq req)
    {
        var response = player.GetComponent<TrackPhotoManager>().Quit(req.StageId);
        await connection.SendPacket(new PacketTrackPhoto(CmdIds.QuitTrackPhotoStageScRsp, response));
    }
}
