using March7thHoney.GameServer.Game.BattlePass;
using March7thHoney.Kcp;

namespace March7thHoney.GameServer.Server.Packet.Send.BattlePass;

public class PacketBattlePassInfoNotify : BasePacket
{
    public PacketBattlePassInfoNotify(BattlePassManager manager) : base(CmdIds.BattlePassInfoNotify)
    {
        SetData(manager.ToProto());
    }
}
