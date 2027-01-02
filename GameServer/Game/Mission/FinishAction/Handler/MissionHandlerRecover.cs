using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet.Send.Lineup;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Mission.FinishAction.Handler;

/// <summary>Heals the active lineup to full HP when a mission step finishes.</summary>
[MissionFinishAction(FinishActionTypeEnum.Recover)]
public class MissionHandlerRecover : MissionFinishActionHandler
{
    public override async ValueTask OnHandle(List<int> @params, List<string> paramString, PlayerInstance player)
    {
        var lineup = player.LineupManager?.GetCurLineup();
        if (lineup?.Heal(GameConstants.FULL_HP, true) == true)
            await player.SendPacket(new PacketSyncLineupNotify(lineup));
    }
}
