using March7thHoney.Data;
using March7thHoney.Enums.Mission;
using March7thHoney.Enums.Scene;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Scene.Entity;

namespace March7thHoney.GameServer.Game.Mission.FinishAction.Handler;

/// <summary>
///     Unlocks a Space Anchor / teleport waypoint named as <c>[entryId, groupId, propInstId]</c>.
/// </summary>
[MissionFinishAction(FinishActionTypeEnum.ActivateAnchor)]
public class MissionHandlerActivateAnchor : MissionFinishActionHandler
{
    public override async ValueTask OnHandle(List<int> @params, List<string> paramString, PlayerInstance player)
    {
        if (@params.Count < 3) return;
        var entryId = @params[0];
        var groupId = @params[1];
        var instId = @params[2];

        if (!GameData.MapEntranceData.TryGetValue(entryId, out var entrance)) return;
        var floorInfo = GameData.GetFloorInfo(entrance.FloorID);
        var propInfo = floorInfo?.Groups.GetValueOrDefault(groupId)?.PropList.FirstOrDefault(x => x.ID == instId);
        if (propInfo == null) return;

        if (player.SceneInstance?.FloorId == entrance.FloorID &&
            player.SceneInstance.GetEntitiesInGroup<EntityProp>(groupId)
                .FirstOrDefault(p => p.InstId == instId && !p.IsGmSpawned) is { } prop)
        {
            await prop.SetState(PropStateEnum.CheckPointEnable);
            return;
        }

        if (propInfo.MappingInfoID != 0)
            await player.RecordTeleportUnlock(entrance.FloorID, propInfo.MappingInfoID, true);
    }
}
