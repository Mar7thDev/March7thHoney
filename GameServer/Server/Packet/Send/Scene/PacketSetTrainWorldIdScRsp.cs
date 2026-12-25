using March7thHoney.GameServer.Game.Player;
using March7thHoney.Kcp;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Server.Packet.Send.Scene;

public class PacketSetTrainWorldIdScRsp : BasePacket
{
    public PacketSetTrainWorldIdScRsp(PlayerInstance player, Retcode retcode) : base(CmdIds.SetTrainWorldIdScRsp)
    {
        // The client copies world and floor into its current train location without looking at the retcode, so a
        // refused jump still carries the location the train is at.
        SetData(new SetTrainWorldIdScRsp
        {
            Retcode = (uint)retcode,
            CFDCEEMIOCO = (uint)(player.SceneData is { TrainWorldId: > 0 } data
                ? data.TrainWorldId
                : GameConstants.LAST_TRAIN_WORLD_ID),
            JKNIJAKICDG = (uint)(player.SceneData?.TrainWorldFloorId ?? 0)
        });
    }
}
