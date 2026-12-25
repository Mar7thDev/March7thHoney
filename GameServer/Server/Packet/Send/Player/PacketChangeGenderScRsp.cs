using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Player;

public class PacketChangeGenderScRsp : BasePacket
{
    public PacketChangeGenderScRsp(Retcode retcode) : base(CmdIds.ChangeGenderScRsp)
    {
        var proto = new ChangeGenderScRsp
        {
            // JKCOAIGJMMM = retcode: PlayerModule._OnCmdChangeGenderScRsp shows an error tip when it is not zero.
            JKCOAIGJMMM = (uint)retcode
        };

        SetData(proto);
    }
}
