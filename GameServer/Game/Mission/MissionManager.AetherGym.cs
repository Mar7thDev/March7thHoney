using March7thHoney.Data.Config.Scene;
using March7thHoney.Enums.Mission;

namespace March7thHoney.GameServer.Game.Mission;

public partial class MissionManager
{
    // The gym maps have a single main-mission group containing many objectives. Group membership
    // alone cannot select the current guide marker after a teleport or a return from the lobby.
    private void IncludeAetherGymObjectives(FloorInfo? floor, int floorId, HashSet<int> subIds)
    {
        if (floor == null || !Enabled || floorId is not (43103001 or 43103002 or 43103003 or 43103004 or
            10101001 or 10101005 or 10102001 or 10201001 or 20003001 or 20122001 or 20132001 or 20134001 or 20136001))
            return;
        foreach (var step in GetRunningSubMissionList())
        {
            if (step.MainMissionID is < 8014101 or > 8014106 || step.LevelFloorID != floorId) continue;
            if (floor.Groups.ContainsKey(step.WayPointGroupID) ||
                step.GroupIDList?.Any(floor.Groups.ContainsKey) == true ||
                step.FinishType == MissionFinishTypeEnum.PropState && floor.Groups.ContainsKey(step.ParamInt1))
                subIds.Add(step.ID);
        }
    }

    // ShowFuncBtn names the current held object. The next conversation removes that object and
    // gives the pass and, except at the last stop, the next held object. The two terminals charge
    // the fixed costs in SubmitMissionItems. Neither should accept a report from another map.
    private bool CanCompleteAetherHandover(int id)
    {
        if (id is not (801410406 or 801410407 or 801410410 or 801410412 or 801410414 or 801410415))
            return true;
        if (Player.SceneInstance?.FloorId != 43103003 || Player.Data.FloorId != 43103003) return false;
        var held = id switch
        {
            801410406 => 140282,
            801410410 => 140283,
            801410412 => 140284,
            801410414 => 140285,
            _ => 0
        };
        return held == 0 || Player.InventoryManager?.GetRemovableCount(held) > 0;
    }

    // Reward 2000565 repeats the addMissionItem action of 801410109. Its SubRewardID references
    // a different reward (8004309), so the general sub-reward lookup cannot identify this copy.
    private bool AlreadyIssuedAetherItem(int mainId, int rewardId, int itemId, int count) =>
        mainId == 8014101 && rewardId == 2000565 && itemId == 140286 && count == 1 &&
        GetSubMissionStatus(801410109) == MissionPhaseEnum.Finish &&
        MissionItemGrants(GetSubMissionInfo(801410109)).Any(item => item.ItemId == itemId && item.Count == count) &&
        Player.InventoryManager?.GetRemovableCount(itemId) >= count;
}
