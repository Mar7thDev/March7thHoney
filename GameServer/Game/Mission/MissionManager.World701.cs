using March7thHoney.Data;
using March7thHoney.Data.Config.Scene;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Scene;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Mission;

public partial class MissionManager
{
    // The manual town mission owns the departure and the return. The nested main belongs to raid
    // 40606, which accepts it after reserving the run. A saved or abandoned trip can re-enter at
    // the return step (its GotoID 6900 names the same raid).
    internal bool CanEnterExpedition() => !Enabled ||
        GetMainMissionStatus(2065008) == MissionPhaseEnum.Accept &&
        (GetSubMissionStatus(206500805) == MissionPhaseEnum.Accept ||
         GetSubMissionStatus(206500813) == MissionPhaseEnum.Accept);

    internal bool CanManuallyAcceptWorldMission(int missionId)
    {
        if (!Enabled) return true;
        if (missionId == 2065009) return Player.RaidManager?.Data.CurRaidId == 40606;
        if (missionId is not (3060000 or 3060010 or 4010150 or >= 4010223 and <= 4010227 or 4010229 or
            >= 4010266 and <= 4010269 or >= 4340601 and <= 4340605 or 8050101)) return true;
        // The automatic investigations use MultiSequence. A direct client request has to respect
        // the same chapter prerequisite as the normal acceptance pass.
        return GameData.MainMissionData.TryGetValue(missionId, out var main) && main.IsEqual(Data) &&
               main.IsBeginSatisfied(Data);
    }

    // EnterEntryIfNotThere on 206500331/333/336 transfers directly to a plane typed Raid. There is
    // no StartRaid or raid record. Restrict the exception to the exact currently running objective.
    internal bool IsFleetStoryLocation(int planeId, int floorId, int entryId)
    {
        if (!Enabled || floorId is not (40603001 or 40604001 or 40604002 or 40604003) ||
            Data.GetMainMissionStatus(2065003) != MissionPhaseEnum.Accept ||
            !GameData.MapEntranceData.TryGetValue(entryId, out var entry) ||
            entry.PlaneID != planeId || entry.FloorID != floorId) return false;

        foreach (var id in Data.RunningSubMissionIds)
            if (id is >= 206500332 and <= 206500339 && GetSubMissionInfo(id) is { MainMissionID: 2065003 } objective &&
                objective.LevelPlaneID == planeId && objective.LevelFloorID == floorId)
                return true;
        return false;
    }

    // A named choice opens one of several alternative talks. Reports can be repeated, but switching
    // the route requires an actual rewind that clears the former route's accepted and finished steps.
    private bool ConflictsWithStoryChoice(MainMissionExcel main, string key, uint value)
    {
        if (main.MainMissionID is not (2065000 or 2065003 or 2065004 or 2065008 or 2065009)) return false;
        foreach (var step in main.MissionInfo.SubMissionList)
            if (step.TakeType == SubMissionTakeTypeEnum.CustomValue &&
                step.TakeParamStrList is [var name, var selected, _] && name == key &&
                Data.GetSubMissionStatus(step.ID) is MissionPhaseEnum.Accept or MissionPhaseEnum.Finish &&
                uint.TryParse(selected, out var expected) && value != expected)
                return true;
        return false;
    }

    // Six boards allow either a puzzle or a battle. The victory and board outcomes are alternatives
    // and converge on a single talk. The standalone fight and the no-battle board have no counterpart.
    private static int AlternateMascotObjective(int id)
    {
        if (id / 100 is not (4010223 or 4010224 or 4010226 or 4010227 or 4010229 or 4010266)) return 0;
        return (id % 100) switch
        {
            3 => id + 2,
            5 => id - 2,
            _ => 0
        };
    }

    // The NPC in G179 reports exactly one PerformanceEndSeq case, followed by the departure talk.
    // Its four listeners share a saved value. A stale case must never overwrite the selected voice.
    private static bool IsBroadcastChoice(int id) => id is >= 500060006 and <= 500060009;

    private bool CanSelectBroadcastVoice()
    {
        if (Player.Data.FloorId != 10601001 || Data.GetSubMissionStatus(500060001) != MissionPhaseEnum.Accept)
            return false;
        for (var id = 500060006; id <= 500060009; id++)
            if (Data.GetSubMissionStatus(id) == MissionPhaseEnum.Finish) return false;
        return true;
    }

    // These permanent NPC menus check only that their outcome is unfinished. Their graphs can
    // submit the first dialogue or selected item without sending an explicit acceptance beforehand.
    private bool CanStartTownInteraction(int id)
    {
        const int town = 10601001;
        if (id is not (434060001 or 434060008 or 434060009 or 434060013 or 434060015 or 434060016 or
            434060017 or 434060020 or 434060021) || !Enabled ||
            Player.SceneInstance is not { FloorId: town, FloorInfo: { } floor } ||
            Data.GetMainMissionStatus(4340600) != MissionPhaseEnum.None ||
            GetSubMissionInfo(id) is not { MainMissionID: 4340600, LevelFloorID: town } ||
            !GameData.MainMissionData.TryGetValue(4340600, out var main) ||
            main.TakeParam is not [{ Type: MissionTakeTypeEnum.Manual }] || !IsMainMissionScheduled(4340600) ||
            id == 434060013 && GetMainMissionStatus(1065002) != MissionPhaseEnum.Finish) return false;

        foreach (var source in WorldInvestigations[town])
            if (source.Objectives.Contains(id) && IsInvestigationAvailable(town, source.Group) &&
                floor.Groups.GetValueOrDefault(source.Group) is { OwnerMainMissionID: 0, LoadOnInitial: true } group &&
                group.NPCList.Any(npc => npc.ID == 400001 && !npc.IsDelete))
                return true;
        return false;
    }

    private async ValueTask StartTownDialogue(string talk, uint reportedId)
    {
        const string prefix = "Mission_";
        if (!talk.StartsWith("Mission_4340600", StringComparison.Ordinal) ||
            !int.TryParse(talk.AsSpan(prefix.Length), out var id) || reportedId != 0 && reportedId != id ||
            GetSubMissionInfo(id) is not { FinishType: MissionFinishTypeEnum.Talk } objective ||
            objective.ParamStr1 != talk || !CanStartTownInteraction(id)) return;
        await AcceptMainMission(4340600);
        MarkDirty();
    }

    private static bool IsWorldAlternative(int id) => IsBroadcastChoice(id) || AlternateMascotObjective(id) != 0 ||
        id is 434060002 or 434060003 or 434060006 or 434060007 or 434060010 or 434060011 or
            >= 434060501 and <= 434060504;

    // Group 278 sends the selected item first and then one gift_jiahao event. Group 279 offers
    // either a fixed-cost handover or a free reply. Each pair has a shared one-of-two counter.
    private bool CanCompleteTownInteraction(int id)
    {
        if (id is < 434060001 or > 434060022) return true;
        if (Player.Data.FloorId != 10601001) return false;
        return id switch
        {
            434060002 or 434060003 =>
                Data.GetSubMissionStatus(434060017) == MissionPhaseEnum.Finish &&
                Data.GetSubMissionStatus(434060004) == MissionPhaseEnum.Accept &&
                Data.GetSubMissionStatus(id == 434060002 ? 434060003 : 434060002) != MissionPhaseEnum.Finish,
            434060006 or 434060007 =>
                Data.GetSubMissionStatus(434060005) == MissionPhaseEnum.Accept &&
                Data.GetSubMissionStatus(id == 434060006 ? 434060007 : 434060006) != MissionPhaseEnum.Finish,
            _ => true
        };
    }

    // The paid alternative can yield while it removes an item. Share its lock until the free reply
    // has updated the same counter so concurrent reports cannot select both outcomes.
    private async ValueTask<bool> TryFinishFreeTownReply()
    {
        await _itemSubmissionLock.WaitAsync();
        try
        {
            if (Data.GetSubMissionStatus(434060007) != MissionPhaseEnum.Accept ||
                !CanCompleteTownInteraction(434060007)) return false;
            await FinishSubMission(434060007);
            return true;
        }
        finally
        {
            _itemSubmissionLock.Release();
        }
    }

    private static readonly (int Group, string Value)[] TrainFlowers =
    [
        (69, "FSV_FlowerHunters"), (81, "FSV_FlowerTrain")
    ];

    // The dialogue and group graphs read these objectives in CollectDataConditions, or report
    // them through ClientFinishMission. Most are atmosphere groups with no mission owner.
    private sealed record ExplorationGroup(int Group, int[] Objectives, int RequiresMain = 0);

    private static readonly Dictionary<int, ExplorationGroup[]> WorldInvestigations = new()
    {
        [10000004] =
        [
            new(71, [434060101], 1065009), new(72, [434060103], 1065009), new(73, [434060102], 1065009)
        ],
        [10601001] =
        [
            new(156, [434060501, 434060502, 434060503, 434060504]),
            new(274, [434060001]), new(278, [434060002, 434060003, 434060004, 434060017]),
            new(279, [434060005, 434060006, 434060007]), new(280, [434060008]), new(333, [434060013]),
            new(336, [434060015, 434060016]), new(341, [434060014]), new(353, [434060020], 1065002),
            new(355, [434060020]), new(356, [434060009]), new(368, [434060021]),
            new(343, [434060201, 434060202], 1065009), new(344, [434060201, 434060203], 1065009),
            new(345, [434060201, 434060204], 1065009), new(386, [434060301]),
            new(427, [434060108, 434060109, 434060110, 434060111, 434060112, 434060113])
        ],
        [20601001] =
        [
            new(161, [434060201, 434060205], 1065009),
            new(162, [434060303], 1065009), new(163, [434060304], 1065009)
        ],
        [20602001] = [new(273, [434060302], 1065009)],
        [20609001] = [new(51, [434060306], 1065009)],
        [20609003] = [new(26, [434060305], 1065009)],
        [20609005] = [new(63, [434060307], 1065009)]
    };

    private bool IsInvestigationAvailable(int floorId, int groupId)
    {
        if (!Enabled || !WorldInvestigations.TryGetValue(floorId, out var locations)) return true;
        var mascot = SceneInstance.SoundCatObjective(floorId, groupId);
        if (mascot != 0)
            return GetMainMissionStatus(mascot / 100) is MissionPhaseEnum.Accept or MissionPhaseEnum.Finish;
        if (floorId == 10000004)
            foreach (var flower in TrainFlowers)
                if (groupId == flower.Group) return Player.SceneData?.GetFloorSavedValue(floorId, flower.Value) == 1;
        foreach (var location in locations)
        {
            if (location.Group != groupId) continue;
            if (location.RequiresMain != 0 && GetMainMissionStatus(location.RequiresMain) != MissionPhaseEnum.Finish)
                return false;
            if (floorId == 10601001 && groupId is 353 or 355)
            {
                var secondEnding = GetMainMissionCustomValues(2065000)
                    .Any(value => value.Key == "EndingChoice" && value.CustomValue == 2);
                return groupId == 355 ? secondEnding : !secondEnding;
            }
            if (floorId == 10601001 && groupId == 427)
                return Player.SceneData?.GetFloorSavedValue(floorId, "FSV_Translate") == 1;
            return true;
        }
        return true;
    }

    private static readonly (int Floor, int Group, int Menu)[] GuguguMenus =
    [
        (10601001, 231, 306000002), (10601001, 288, 306000005), (10601001, 289, 306000006),
        (20601001, 143, 306000003), (20601001, 145, 306000004), (20602001, 216, 306000008)
    ];

    private void IncludeWorldExplorationObjectives(FloorInfo? floor, int floorId, HashSet<int> subIds,
        HashSet<int> mainIds)
    {
        if (floor == null) return;
        // These two NPC variants still read EndingChoice after the owner main has left the running
        // list. The map and the scene must ship the completed main's custom value as well.
        if (floorId == 10601001 && (floor.Groups.ContainsKey(353) || floor.Groups.ContainsKey(355)))
            mainIds.Add(2065000);
        if (WorldInvestigations.TryGetValue(floorId, out var locations))
            foreach (var location in locations)
            {
                if (!floor.Groups.ContainsKey(location.Group)) continue;
                if (location.RequiresMain != 0) mainIds.Add(location.RequiresMain);
                if (IsInvestigationAvailable(floorId, location.Group) &&
                    GetMainMissionStatus(location.Objectives[0] / 100) is MissionPhaseEnum.Accept or MissionPhaseEnum.Finish)
                    subIds.UnionWith(location.Objectives);
            }

        // CollectDataConditions in G19 reads the objective on opening the vehicle. Its waypoint
        // instead names G28 and GroupIDList is empty, so neither field identifies the live trigger.
        if (floorId == 20609003 && floor.Groups.GetValueOrDefault(19)?.PropList.Any(x => x.PropID == 106084) == true &&
            GetMainMissionStatus(5000600) is MissionPhaseEnum.Accept or MissionPhaseEnum.Finish)
            subIds.Add(500060005);

        if (floorId is not (10601001 or 20601001 or 20602001) ||
            GetMainMissionStatus(3060000) is not (MissionPhaseEnum.Accept or MissionPhaseEnum.Finish)) return;
        // All six terminals share one introduction. The menu runs a remote performance, so its
        // sub-mission's LevelFloorID describes the cutscene instead of the prop's actual floor.
        foreach (var (location, group, menu) in GuguguMenus)
            if (floorId == location && floor.Groups.GetValueOrDefault(group)?.PropList.Any(x => x.PropID == 106077) == true)
            {
                subIds.Add(306000001);
                subIds.Add(menu);
            }
    }

    // This manual branch starts with a hidden ItemNum step. Check the inventory after the real chest
    // grant and on login, so an account holding the item before the mission was available can resume.
    internal async ValueTask EnsureGravityBallMission(bool sendPacket, MissionSync? sync = null)
    {
        const int missionId = 4010149;
        const int objectiveId = 401014901;
        if (!Enabled || Data.GetMainMissionStatus(missionId) == MissionPhaseEnum.Finish ||
            Player.InventoryManager?.GetRemovableCount(150105) is not > 0 ||
            GetSubMissionInfo(objectiveId) is not
                { MainMissionID: missionId, FinishType: MissionFinishTypeEnum.ItemNum, ParamInt1: 150105 } objective ||
            !IsMainMissionScheduled(missionId)) return;

        if (Data.GetMainMissionStatus(missionId) == MissionPhaseEnum.None)
        {
            foreach (var accepted in await AcceptMainMission(missionId, sendPacket))
                if (sync != null) MissionSyncBuilder.Merge(sync, accepted);
            MarkDirty();
        }
        else if (Data.GetSubMissionStatus(objectiveId) == MissionPhaseEnum.Accept &&
                 FinishTypeHandlers.TryGetValue(objective.FinishType, out var handler))
            await handler.HandleMissionFinishType(Player, objective, null);
    }
}
