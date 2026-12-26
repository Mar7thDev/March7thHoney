using March7thHoney.GameServer.Game.Player;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Raid;

public class PacketGetRaidInfoScRsp : BasePacket
{
    public PacketGetRaidInfoScRsp(PlayerInstance player) : base(CmdIds.GetRaidInfoScRsp)
    {
        var proto = new GetRaidInfoScRsp();

        if (player.RaidManager is { } raids)
            foreach (var (raidId, level) in raids.CompletedRaids())
                proto.FinishedRaidInfoList.Add(new FinishedRaidInfo { RaidId = (uint)raidId, WorldLevel = (uint)level });

        SetData(proto);
    }
}
