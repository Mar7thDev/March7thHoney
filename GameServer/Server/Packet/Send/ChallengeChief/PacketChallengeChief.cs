using March7thHoney.Database.ChallengeChief;
using March7thHoney.GameServer.Game.Activity.ChallengeChief;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.ChallengeChief;

// Ember Hunt (余烬讨伐) replies. The messages and their fields are unnamed in the 5.0 dump; the meanings below come from
// the client code that reads them. JKCOAIGJMMM is retcode in every one.

/// <summary>
///     GetData reply (NALDCOODMNG, 11014), read by LHPJLAFMKCI.GJNCAOMDBOB: HFLOPHNBKGN = records (a challenge without
///     one is reset), LGPIIBOEMOG = MonsterGroupID of the bosses in the boss book, IODKLFENPAL = the challenge being
///     played. The client does not read MNCIKLIANAE.
/// </summary>
public class PacketChallengeChiefGetDataScRsp : BasePacket
{
    public PacketChallengeChiefGetDataScRsp(ChallengeChiefManager manager) : base(CmdIds.NALDCOODMNG)
    {
        var proto = new NALDCOODMNG { IODKLFENPAL = (uint)manager.CurrentChallengeId };
        proto.HFLOPHNBKGN.AddRange(manager.Data.Challenges.Values.Select(ChallengeChiefManager.ToRecordProto));
        proto.LGPIIBOEMOG.AddRange(manager.Data.DiscoveredMonsterGroups.Select(x => (uint)x));
        SetData(proto);
    }
}

/// <summary>Start reply (EBEANPDEEHD, 11006): DGAJAEMIAAI = challenge id. The battle follows on its own.</summary>
public class PacketChallengeChiefStartScRsp : BasePacket
{
    public PacketChallengeChiefStartScRsp(Retcode retcode, uint challengeId) : base(CmdIds.EBEANPDEEHD)
    {
        SetData(new EBEANPDEEHD { JKCOAIGJMMM = (uint)retcode, DGAJAEMIAAI = challengeId });
    }
}

/// <summary>Leave reply (HEJGLNGLMCJ, 11008): retcode only.</summary>
public class PacketChallengeChiefLeaveScRsp : BasePacket
{
    public PacketChallengeChiefLeaveScRsp() : base(CmdIds.HEJGLNGLMCJ)
    {
        SetData(new HEJGLNGLMCJ());
    }
}

/// <summary>
///     Settlement (LHPKCLOCNOD, 11018), read by LHPJLAFMKCI.OODDGNJIOIH and sent before PVEBattleResultScRsp:
///     DGAJAEMIAAI = challenge id, EKFDEEHCKDH = won, IDCGICECPHO = the record after a win, ENGHMIAMPLG = the rewards
///     of the targets reached for the first time. A lost battle needs only the id. The client does not read PMIKPMPDLLC.
/// </summary>
public class PacketChallengeChiefSettleScNotify : BasePacket
{
    public PacketChallengeChiefSettleScNotify(int challengeId) : base(CmdIds.LHPKCLOCNOD)
    {
        SetData(new LHPKCLOCNOD { DGAJAEMIAAI = (uint)challengeId });
    }

    public PacketChallengeChiefSettleScNotify(ChallengeChiefRecord record, ItemList rewards)
        : base(CmdIds.LHPKCLOCNOD)
    {
        SetData(new LHPKCLOCNOD
        {
            DGAJAEMIAAI = (uint)record.ChallengeId,
            EKFDEEHCKDH = true,
            IDCGICECPHO = ChallengeChiefManager.ToRecordProto(record),
            ENGHMIAMPLG = rewards
        });
    }
}
