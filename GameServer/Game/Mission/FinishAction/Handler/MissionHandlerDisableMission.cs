using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishAction.Handler;

/// <summary>
///     Closes each listed main mission (for example mutually exclusive side missions).
/// </summary>
[MissionFinishAction(FinishActionTypeEnum.DisableMission)]
public class MissionHandlerDisableMission : MissionFinishActionHandler
{
    public override async ValueTask OnHandle(List<int> @params, List<string> paramString, PlayerInstance player)
    {
        if (player.MissionManager is not { } missions) return;
        foreach (var mainMissionId in @params)
        {
            if (mainMissionId <= 0) continue;
            if (missions.GetMainMissionStatus(mainMissionId) == MissionPhaseEnum.Finish) continue;
            await missions.FinishMainMission(mainMissionId);
        }
    }
}
