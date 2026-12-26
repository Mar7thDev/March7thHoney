using March7thHoney.Database.StarFight;
using March7thHoney.GameServer.Game.Activity.StarFight;
using March7thHoney.GameServer.Game.Battle;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.StarFight;

public sealed class PacketGetStarFightDataScRsp : BasePacket
{
    public PacketGetStarFightDataScRsp(StarFightManager manager) : base(CmdIds.GetStarFightDataScRsp)
    {
        var response = new GetStarFightDataScRsp();
        response.JJIDNKDKMLE.AddRange(manager.Records());
        SetData(response);
    }
}

public sealed class PacketStartStarFightLevelScRsp : BasePacket
{
    public PacketStartStarFightLevelScRsp(StartStarFightLevelCsReq request, Retcode code, BattleInstance? battle)
        : base(CmdIds.StartStarFightLevelScRsp)
    {
        SetData(new StartStarFightLevelScRsp
        {
            GroupId = request.GroupId,
            DBKHHCGGKNN = request.DBKHHCGGKNN,
            Retcode = (uint)code,
            BattleInfo = battle?.ToProto()
        });
    }
}

public sealed class PacketStarFightDataChangeNotify : BasePacket
{
    public PacketStarFightDataChangeNotify(int groupId, StarFightGroupRecord record)
        : base(CmdIds.StarFightDataChangeNotify)
    {
        SetData(new StarFightDataChangeNotify
        {
            GroupId = (uint)groupId,
            KDKKNFGPNAB = StarFightManager.ToProto(groupId, record)
        });
    }
}
