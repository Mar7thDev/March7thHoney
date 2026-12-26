using March7thHoney.GameServer.Game.Activity.ClockPark;
using March7thHoney.Data;
using March7thHoney.Data.Config.Scene;
using March7thHoney.Enums.Mission;

namespace March7thHoney.GameServer.Game.Mission;

public partial class MissionManager
{
    // The client uses the map group to locate an activity before entering its floor. The saved-value
    // names and the sub-missions opening them come from the group and the guide's finish actions.
    // The map icon is client data and is absent from cached NpcInfo, so keep only these associations.
    private readonly record struct Entrance(int Group, int Guide, int Module);

    private static readonly Dictionary<int, Entrance[]> ActivityEntrances = new()
    {
        // The train's gaming console is the permanent group after the 8050200 introduction.
        [10000004] = [new(74, 8050200, 5016301)],
        [20321001] =
        [
            new(196, 8022101, 5001202), new(303, 8022101, 5001202),
            new(290, 8022102, 5001202), new(292, 8022102, 5001202), new(291, 8022104, 5001202)
        ],
        [20322001] = [new(372, 8037100, 7100001)],
        [20581001] = [new(235, 8050100, 5016402)],
        [10201001] = [new(275, 8024101, 5001501)],
        [20004001] = [new(168, 8016201, 3000801), new(191, 8026114, 5002202)],
        [10306001] =
        [
            new(358, 8026101, 5002202), new(19, 8026110, 5002202),
            new(206, 8026113, 5002202), new(208, 8026116, 5002202)
        ],
        [10001001] = [new(159, 8026111, 5002202)],
        [10101001] = [new(254, 8026112, 5002202)],
        [20101001] = [new(102, 8026115, 5002202)],
        [10301001] = [new(584, 8026117, 5002202), new(585, 8026118, 5002202)]
    };

    private const int NewsFloor = 20503001;
    private const int NewsGroup = 77;
    private const int NewsMain = 1054000;
    private const int NewsOpener = 105400017;

    /// <summary>
    ///     Derives only the entry switches for a map or scene snapshot. No defaults are written to the save.
    ///     An explicit saved zero wins over a finished opener. A closed module cannot expose its NPC through
    ///     an unrelated content package's floor-wide defaults.
    /// </summary>
    internal void ApplyActivityEntranceValues(FloorInfo floor, Dictionary<string, int> values)
    {
        var floorId = floor.FloorID;
        var saved = Player.SceneData?.FloorSavedData.GetValueOrDefault(floorId);
        if (floorId == 10000004 && floor.Groups.ContainsKey(10))
        {
            // The warp chart is separate from the activity table. Group 10 reads both values during
            // initialization, before the player can interact with its chart.
            foreach (var (key, subId) in TrainChartSwitches)
                if (!Enabled || GetSubMissionStatus(subId) == MissionPhaseEnum.Finish)
                    values[key] = saved?.GetValueOrDefault(key, 1) ?? 1;
        }
        // Flower displays belong to town dialogue. Activity defaults on the train cannot replace
        // the individual values set by the player's two choices.
        if (Enabled && floorId == 10000004)
            foreach (var flower in TrainFlowers)
                if (floor.Groups.ContainsKey(flower.Group))
                    values[flower.Value] = saved?.GetValueOrDefault(flower.Value) ?? 0;
        if (Enabled && floorId == 10202001 && floor.Groups.ContainsKey(217) && floor.Groups.ContainsKey(218))
        {
            // The guide, its permanent conversation and the original challenge prop occupy the
            // same coordinates. Only the scheduled guide can replace the legacy entrance.
            var active = IsMainMissionScheduled(8050101) &&
                         GetMainMissionStatus(8050101) is MissionPhaseEnum.Accept or MissionPhaseEnum.Finish;
            values["ChallengeStoryAfter"] = active && GetSubMissionStatus(805010101) == MissionPhaseEnum.Finish
                ? saved?.GetValueOrDefault("ChallengeStoryAfter", 1) ?? 1
                : 0;
            if (active) values["ChallengeStoryEntrance"] = 0;
        }
        if (floorId == NewsFloor && floor.Groups.ContainsKey(NewsGroup))
        {
            const string office = "FSV_OfficeOpen";
            var unlocked = GetSubMissionStatus(NewsOpener) == MissionPhaseEnum.Finish ||
                           GetMainMissionStatus(NewsMain) == MissionPhaseEnum.Finish;
            values[office] = unlocked ? saved?.GetValueOrDefault(office, 1) ?? 1 : 0;
        }

        if (!ActivityEntrances.TryGetValue(floorId, out var entrances)) return;
        foreach (var entrance in entrances)
        {
            if (!floor.Groups.TryGetValue(entrance.Group, out var group) ||
                group.SavedValueCondition.Conditions is not [{ SavedValueName: { Length: > 0 } name, Value: 1 }])
                continue;

            var open = IsActivityModuleScheduled(entrance.Module) &&
                       (!Enabled || HasCompletedOpener(entrance.Guide, floorId, name));
            if (entrance.Module == 5001202 && entrance.Group is 290 or 291 or 292)
            {
                // Activity_Raid3 opens before Activity_Raid2. The map group order differs from the raid IDs.
                var raid = entrance.Group switch { 290 => 44305001, 292 => 44305002, _ => 44305003 };
                open &= Player.GetComponentOrDefault<ClockParkManager>()?.CanStartChallenge(raid) == true;
            }
            values[name] = open ? saved?.GetValueOrDefault(name, 1) ?? 1 : 0;
        }
    }

    private bool HasCompletedOpener(int mainId, int floorId, string name)
    {
        if (!GameData.MainMissionData.TryGetValue(mainId, out var main)) return false;
        foreach (var sub in main.MissionInfo.SubMissionList)
        {
            if (GetSubMissionStatus(sub.ID) != MissionPhaseEnum.Finish) continue;
            foreach (var action in sub.FinishActionList ?? [])
                if (action.FinishActionType == FinishActionTypeEnum.SetFloorSavedValue &&
                    action.FinishActionParaString is [_, var target, var key, "1", ..] && key == name &&
                    int.TryParse(target, out var targetFloor) && targetFloor == floorId)
                    return true;
        }
        return false;
    }

    private static bool IsTreasureHuntGroup(int floorId, GroupInfo group) =>
        floorId == 20121001 && group is { Id: 118, OwnerMainMissionID: 8012106 };

    internal bool UseStandingTreasureEntrance(int floorId, GroupInfo group) =>
        !Enabled && IsTreasureHuntGroup(floorId, group) && Player.Data.Level >= 21 &&
        IsActivityModuleScheduled(5000408);

    private bool IsNewsInteractionAvailable() =>
        GetSubMissionStatus(NewsOpener) is MissionPhaseEnum.Accept or MissionPhaseEnum.Finish ||
        GetMainMissionStatus(NewsMain) == MissionPhaseEnum.Finish;

    // G77 has no load-condition entry. Its activation comes from the sub-mission's own GroupIDList,
    // so the ordinary load-condition scan otherwise omits the only interaction that opens the office.
    private void IncludeActivityEntranceObjectives(FloorInfo? floor, int floorId, HashSet<int> targetSubIds)
    {
        // These activity guides attach client-owned groups through SubMission.GroupIDList. Their
        // group exports have no mission load condition, so the normal condition scan misses them.
        if (floor != null && floorId is 10000000 or 10001001 or 20322001 or 20581001)
            foreach (var step in GetRunningSubMissionList())
                if (step.LevelFloorID == floorId && step.ID / 100 is 8037100 or 8047206 or 8032301 or 8050100 &&
                    step.GroupIDList?.Any(id => floor.Groups.GetValueOrDefault(id)?.LoadSide ==
                        March7thHoney.Enums.Scene.GroupLoadSideEnum.Client) == true)
                    targetSubIds.Add(step.ID);

        // World 701 attaches story actors and the early raid entrance to running objectives. These
        // client groups have no load predicate. Include the owner step when restoring an in-progress map.
        if (floor != null && floorId is 10000000 or 10000002 or 10000003 or 10000004 or 10601001 or
            20601001 or 20602001 or 20603001 or 20609001 or 20609002 or 20609003 or 20609005 or
            40601001 or 40601002 or 40603001 or 40604001 or 40604002 or 40604003 or 40606001)
            foreach (var step in GetRunningSubMissionList())
                if (step.LevelFloorID == floorId &&
                    (step.ID / 100 is >= 1065000 and <= 1065009 || step.ID == 1805020001 ||
                     step.MainMissionID is 2065003 or 2065004 ||
                     GameData.MazePlaneData.GetValueOrDefault(step.LevelPlaneID)?.WorldID == 701) &&
                    step.GroupIDList?.Any(id => floor.Groups.GetValueOrDefault(id) is
                        { LoadSide: March7thHoney.Enums.Scene.GroupLoadSideEnum.Client } group &&
                        group.OwnerMainMissionID == step.MainMissionID) == true)
                    targetSubIds.Add(step.ID);

        // The fleet board reads both sub-missions on scene load, even when the current objective is
        // elsewhere. Its CollectDataConditions are in the group graph, outside the load predicate.
        if (floorId == 20602001 && floor?.Groups.ContainsKey(14) == true &&
            GetMainMissionStatus(4010268) is MissionPhaseEnum.Accept or MissionPhaseEnum.Finish)
        {
            targetSubIds.Add(401026802);
            targetSubIds.Add(401026806);
        }

        if (floorId == 10202001 && floor?.Groups.ContainsKey(217) == true && IsMainMissionScheduled(8050101) &&
            GetSubMissionStatus(805010101) == MissionPhaseEnum.Accept)
            targetSubIds.Add(805010101);
        if (floorId == NewsFloor && floor?.Groups.ContainsKey(NewsGroup) == true && IsNewsInteractionAvailable())
            targetSubIds.Add(NewsOpener);
        if (floor != null && floorId is 20321001 or 20332001 or 10304001 or >= 44305001 and <= 44305005 &&
            IsActivityModuleScheduled(5001202))
            foreach (var step in GetRunningSubMissionList())
                if (step.LevelFloorID == floorId && step.MainMissionID is >= 8022101 and <= 8022127 &&
                    step.GroupIDList?.Any(id => floor.Groups.GetValueOrDefault(id) is
                        { LoadSide: March7thHoney.Enums.Scene.GroupLoadSideEnum.Client } group &&
                        group.OwnerMainMissionID == step.MainMissionID) == true)
                    targetSubIds.Add(step.ID);
    }
}
