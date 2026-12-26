using March7thHoney.GameServer.Game.Activity.TrackPhoto;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Scene;

public class PacketGetCurSceneInfoScRsp : BasePacket
{
    public PacketGetCurSceneInfoScRsp(PlayerInstance player) : base(CmdIds.GetCurSceneInfoScRsp)
    {
        var scene = player.SceneInstance!;
        var raid = player.GetComponentOrDefault<TrackPhotoManager>()?.GetRaidScene() ??
                   player.B51RacingManager?.GetRaidScene();
        var proto = new GetCurSceneInfoScRsp { Scene = raid ?? scene.ToProto() };
        if (raid == null) scene.MarkClientSceneSnapshotSynced();

        SetData(proto);
    }
}
