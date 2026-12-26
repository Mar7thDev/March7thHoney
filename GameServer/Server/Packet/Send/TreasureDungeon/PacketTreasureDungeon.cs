using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.TreasureDungeon;

public sealed class PacketTreasureDungeonDataScNotify : BasePacket
{
    public PacketTreasureDungeonDataScNotify(PPONNIHFJAP level) : base(CmdIds.TreasureDungeonDataScNotify)
    {
        SetData(new TreasureDungeonDataScNotify { IMHNGDFGJJA = level });
    }
}

public sealed class PacketTreasureDungeonFinishScNotify : BasePacket
{
    public PacketTreasureDungeonFinishScNotify(TreasureDungeonFinishScNotify result)
        : base(CmdIds.TreasureDungeonFinishScNotify) => SetData(result);
}
