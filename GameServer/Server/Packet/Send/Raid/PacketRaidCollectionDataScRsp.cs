using March7thHoney.Data;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Raid;

public class PacketRaidCollectionDataScRsp : BasePacket
{
    public PacketRaidCollectionDataScRsp(PlayerInstance player) : base(CmdIds.RaidCollectionDataScRsp)
    {
        var proto = new RaidCollectionDataScRsp();

        // The client creates every collection from its own tables and unlocks them from what is finished, so the
        // list carries only the collections whose raid the player has already cleared.
        if (player.RaidManager is { } raids)
        {
            var cleared = raids.CompletedRaids().Select(x => x.Raid).ToHashSet();
            foreach (var row in GameData.ActivityRaidCollectionData.Values.OrderBy(x => x.RaidCollectionID))
                if (cleared.Contains(row.RaidID))
                    proto.ChallengeList.Add(new BOPOBHGDIKN { OBLCIENDLED = (uint)row.RaidCollectionID });
        }

        SetData(proto);
    }
}
