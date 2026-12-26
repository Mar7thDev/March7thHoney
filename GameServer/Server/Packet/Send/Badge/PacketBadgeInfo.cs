using March7thHoney.GameServer.Game.Activity.Badge;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Badge;

public sealed class PacketGetBadgeInfoScRsp : BasePacket
{
    public PacketGetBadgeInfoScRsp(PlayerInstance player) : base(CmdIds.GetBadgeInfoScRsp)
    {
        SetData(new GetBadgeInfoScRsp { AIANIJCIBGE = ChallengeBadges.Snapshot(player) });
    }
}

public sealed class PacketBadgeInfoScNotify : BasePacket
{
    public PacketBadgeInfoScNotify(PlayerInstance player) : base(CmdIds.BadgeInfoScNotify)
    {
        SetData(new BadgeInfoScNotify { AIANIJCIBGE = ChallengeBadges.Snapshot(player) });
    }
}
