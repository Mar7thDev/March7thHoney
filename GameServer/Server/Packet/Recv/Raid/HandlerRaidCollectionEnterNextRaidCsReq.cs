using March7thHoney.Data;
using March7thHoney.GameServer.Server.Packet.Send.Raid;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Raid;

[Opcode(CmdIds.RaidCollectionEnterNextRaidCsReq)]
public class HandlerRaidCollectionEnterNextRaidCsReq : Handler<RaidCollectionEnterNextRaidCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player,
        RaidCollectionEnterNextRaidCsReq req)
    {
        // Only raids listed in ActivityRaidCollection can be started from the collection page, and only once the
        // client's own unlock rule (previous collection and group finished) is met.
        var raids = player.RaidManager!;
        if (!GameData.ActivityRaidCollectionData.Values.Any(x =>
                x.RaidID == (int)req.RaidId && raids.IsRaidCollectionUnlocked(x.RaidCollectionID)))
        {
            await connection.SendPacket(new PacketRaidCollectionEnterNextRaidScRsp(Retcode.RetReqParaInvalid));
            return;
        }

        // The collection raids have no difficulty column, so their RaidConfig rows are world level 0.
        var worldLevel = GameData.RaidConfigData.ContainsKey((int)req.RaidId * 100 + (int)req.WorldLevel)
            ? (int)req.WorldLevel
            : 0;
        var avatars = req.AvatarList.Select(x => (int)x).Where(id => id > 0).ToList();
        var record = await player.RaidManager!.EnterRaid((int)req.RaidId, worldLevel, avatars, req.IsSave == 1);

        if (record == null)
            await connection.SendPacket(new PacketRaidCollectionEnterNextRaidScRsp(Retcode.RetReqParaInvalid));
        else
            await connection.SendPacket(new PacketRaidCollectionEnterNextRaidScRsp(record, player));
    }
}
