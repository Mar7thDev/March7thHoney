using March7thHoney.Data;
using March7thHoney.Database.Inventory;
using March7thHoney.GameServer.Game.Battle;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.BoxingClub;

internal static class BoxingClubPackets
{
    internal static BasePacket Start(uint id, Retcode code, BattleInstance? battle)
    {
        var response = new StartBoxingClubBattleScRsp { Retcode = (uint)code, ChallengeId = id };
        if (battle?.ActivityLineupOverride is { } team)
        {
            response.BattleInfo = battle.ToProto();
            // StageAbility_SetFullHPandHalfSP applies on every opponent. Only the temporary
            // battle packet is reset, leaving both normal and story lineup resources intact.
            for (var i = 0; i < team.Count; i++)
            {
                var avatar = response.BattleInfo.BattleAvatarList[i];
                avatar.Hp = 10000;
                avatar.SpBar = GameData.AvatarEnergy.ToSpBar(team[i].AvatarInfo.AvatarId, 5000, false);
            }
        }
        return BasePacket.Create(CmdIds.StartBoxingClubBattleScRsp, response);
    }

    internal static BasePacket Update(CIEEKOEECHB state) =>
        BasePacket.Create(CmdIds.BoxingClubChallengeUpdateScNotify,
            new BoxingClubChallengeUpdateScNotify { OCDLPDDMCLP = state });

    internal static BasePacket Reward(int challenge, int rounds, bool won, List<ItemData> items)
    {
        var response = new BoxingClubRewardScNotify
        {
            ChallengeId = (uint)challenge, EAFICCLCLLA = (uint)rounds, IsWin = won, Reward = new ItemList()
        };
        response.Reward.ItemList_.AddRange(items.Select(item => item.ToProto()));
        return BasePacket.Create(CmdIds.BoxingClubRewardScNotify, response);
    }
}
