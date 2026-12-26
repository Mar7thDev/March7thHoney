using March7thHoney.GameServer.Game.Activity.ClockPark;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.ClockPark;

public sealed class PacketClockParkHandleWaitOperationScRsp : BasePacket
{
    public PacketClockParkHandleWaitOperationScRsp(uint roundId, ClockParkManager.Step step)
        : base(CmdIds.ClockParkHandleWaitOperationScRsp)
    {
        SetData(new ClockParkHandleWaitOperationScRsp
        {
            Retcode = (uint)step.Code,
            JGPHDBDHKKO = roundId,
            IGBHCBNKEBO = step.Lottery,
            LNPGHCLDOKG = step.Status
        });
    }
}

public sealed class PacketClockParkFinishScriptScNotify : BasePacket
{
    public PacketClockParkFinishScriptScNotify(GIPBHLBFDAH result) : base(CmdIds.ClockParkFinishScriptScNotify)
    {
        SetData(new ClockParkFinishScriptScNotify { NLEOMLNOKCC = result });
    }
}
