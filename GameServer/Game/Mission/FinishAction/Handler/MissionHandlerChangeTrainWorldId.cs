using March7thHoney.Data;
using March7thHoney.Enums.Mission;
using March7thHoney.Enums.Scene;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishAction.Handler;

/// <summary>
///     Updates the Astral Express exterior world to <c>[worldId]</c> (and optional <c>floorId</c>).
/// </summary>
[MissionFinishAction(FinishActionTypeEnum.ChangeTrainWorldId)]
public class MissionHandlerChangeTrainWorldId : MissionFinishActionHandler
{
    public override ValueTask OnHandle(List<int> @params, List<string> paramString, PlayerInstance player)
    {
        if (@params.Count < 1) return ValueTask.CompletedTask;
        var worldId = @params[0];
        var floorId = @params.Count >= 2 ? @params[1] : 0;

        if (floorId == 0)
        {
            var plane = GameData.MazePlaneData.Values
                .Where(x => x.WorldID == worldId)
                .OrderBy(x => x.PlaneType == PlaneTypeEnum.Town ? 0 : 1)
                .ThenBy(x => x.PlaneID)
                .FirstOrDefault();
            floorId = plane?.StartFloorID ?? 0;
        }

        if (floorId != 0)
            player.SetTrainWorld(worldId, floorId);

        return ValueTask.CompletedTask;
    }
}
