using March7thHoney.Database.Scene;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Raid;

public class PacketRaidCollectionEnterNextRaidScRsp : BasePacket
{
    public PacketRaidCollectionEnterNextRaidScRsp(RaidRecord record, PlayerInstance player) :
        base(CmdIds.RaidCollectionEnterNextRaidScRsp)
    {
        // Same scene payload as StartRaidScRsp: the client builds its raid instance from `scene`.
        var proto = new RaidCollectionEnterNextRaidScRsp();
        var lineup = player.LineupManager?.GetCurLineup();
        if (player.SceneInstance != null && lineup != null)
        {
            var lineupProto = lineup.ToProto();
            var maxMp = (uint)player.LineupManager!.GetMaxMp();
            lineupProto.MaxMp = maxMp;
            if (lineupProto.Mp > maxMp) lineupProto.Mp = maxMp;
            proto.Scene = new RaidSceneData
            {
                SceneInfo = player.SceneInstance.ToProto(),
                Lineup = lineupProto,
                RaidId = (uint)record.RaidId,
                WorldLevel = (uint)record.WorldLevel
            };
        }

        SetData(proto);
    }

    public PacketRaidCollectionEnterNextRaidScRsp(Retcode ret) : base(CmdIds.RaidCollectionEnterNextRaidScRsp)
    {
        SetData(new RaidCollectionEnterNextRaidScRsp { Retcode = (uint)ret });
    }
}
