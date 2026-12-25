using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Mission;

public class PacketRewindSubMissionRestoreCheckpointScRsp : BasePacket
{
    /// <summary>
    ///     The client looks its pending request up by sub-mission ID, so a failure has to carry the ID as well.
    /// </summary>
    public PacketRewindSubMissionRestoreCheckpointScRsp(Retcode retcode, uint subMissionId) : base(
        CmdIds.RewindSubMissionRestoreCheckpointScRsp)
    {
        // PEFINJIBOEH is the sub-mission ID, JKCOAIGJMMM the retcode.
        SetData(new RewindSubMissionRestoreCheckpointScRsp
        {
            PEFINJIBOEH = subMissionId,
            JKCOAIGJMMM = (uint)retcode
        });
    }
}
