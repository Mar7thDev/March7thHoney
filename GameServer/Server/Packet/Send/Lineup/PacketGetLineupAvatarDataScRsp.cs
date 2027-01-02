using March7thHoney.GameServer.Game.Avatar;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Lineup;

public class PacketGetLineupAvatarDataScRsp : BasePacket
{
    public PacketGetLineupAvatarDataScRsp(PlayerInstance player) : base(CmdIds.GetLineupAvatarDataScRsp)
    {
        var rsp = new GetLineupAvatarDataScRsp();
        // The Trailblazer stays hidden until the story's gender prompt, see AvatarManager.IsHeroGenderPending.
        var hideHero = player.AvatarManager?.IsHeroGenderPending == true;

        // A mode with a team of its own keeps separate HP, and its revive page lists the downed from this answer.
        var lineup = player.LineupManager?.GetCurLineup();
        var modeTeam = lineup?.IsExtraLineup() == true
            ? lineup.BaseAvatars?.Where(slot => slot.SpecialAvatarId <= 0).Select(slot => slot.BaseAvatarId).ToHashSet()
            : null;

        player.AvatarManager?.Data?.FormalAvatars?.ForEach(avatar =>
        {
            if (hideHero && avatar.BaseAvatarId == TrailblazerAvatar.BaseAvatarId) return;
            var data = new LineupAvatarData
            {
                Id = (uint)avatar.AvatarId,
                Hp = (uint)avatar.GetCurHp(modeTeam?.Contains(avatar.BaseAvatarId) == true),
                AvatarType = AvatarType.AvatarFormalType
            };
            rsp.AvatarDataList.Add(data);
        });

        SetData(rsp);
    }
}
