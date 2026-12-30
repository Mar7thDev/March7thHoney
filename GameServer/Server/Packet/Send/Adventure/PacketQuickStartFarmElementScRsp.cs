using March7thHoney.GameServer.Game.Battle;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Adventure;

public class PacketQuickStartFarmElementScRsp : BasePacket
{
    public PacketQuickStartFarmElementScRsp(Retcode retcode = Retcode.RetFail) : base(
        CmdIds.QuickStartFarmElementScRsp)
    {
        SetData(new QuickStartFarmElementScRsp { Retcode = (uint)retcode });
    }

    public PacketQuickStartFarmElementScRsp(BattleInstance battle, int farmElementId, int worldLevel) : base(
        CmdIds.QuickStartFarmElementScRsp)
    {
        SetData(new QuickStartFarmElementScRsp
        {
            PAOFHFLFFHD = (uint)farmElementId,
            WorldLevel = (uint)worldLevel,
            BattleInfo = battle.ToProto()
        });
    }
}
