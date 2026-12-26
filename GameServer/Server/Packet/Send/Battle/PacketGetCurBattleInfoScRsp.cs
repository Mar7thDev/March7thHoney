using March7thHoney.GameServer.Game.Activity.AetherDivide;
using March7thHoney.GameServer.Server.Packet.Send.AetherDivide;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Battle;

public class PacketGetCurBattleInfoScRsp : BasePacket
{
    public PacketGetCurBattleInfoScRsp() : this(null) { }

    internal PacketGetCurBattleInfoScRsp(AetherEncounter? encounter) : base(CmdIds.GetCurBattleInfoScRsp)
    {
        var proto = new GetCurBattleInfoScRsp();
        if (encounter == null) proto.BattleInfo = new SceneBattleInfo();
        else proto.HIDIEJALFIE = AetherPackets.Battle(encounter);

        SetData(proto);
    }
}
