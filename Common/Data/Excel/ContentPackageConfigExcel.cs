using MemoryPack;
namespace March7thHoney.Data.Excel;

[ResourceEntity("ContentPackageConfig.json")]
[MemoryPackable]
public partial class ContentPackageConfigExcel : ExcelResource
{
    public int ContentID { get; set; }
    public List<int> MainMissionIDList { get; set; } = [];
    public int ActivityModuleID { get; set; }
    public int InitEntranceID { get; set; }
    public int AfterGuideEntranceID { get; set; }

    public override int GetId()
    {
        return ContentID;
    }

    public override void Loaded()
    {
        GameData.ContentPackageConfigData.Add(ContentID, this);
    }

    public bool TouchesFloor(int floorId)
    {
        foreach (var entranceId in new[] { InitEntranceID, AfterGuideEntranceID })
        {
            if (entranceId == 0) continue;
            if (!GameData.MapEntranceData.TryGetValue(entranceId, out var entrance)) continue;
            if (entrance.FloorID == floorId) return true;
        }

        return false;
    }

    /// <summary>
    ///     Finds the group that holds this activity's standing entrance: the start group of the after-guide
    ///     entrance, when one of the package's own missions owns it. An activity with a guide moves its entrance
    ///     from InitEntranceID to AfterGuideEntranceID and parks the entrance NPC, together with its map icon, in
    ///     a group owned by a hidden main mission that stays in progress for as long as the activity runs
    ///     (150137: entrance 2058105 is floor 20581001 group 159, owned by 8048209, whose NPC carries the
    ///     ACTIVITY_ENTRANCE icon 2589). A shared entrance normally names the guide. Track Photo keeps both
    ///     destinations at the public landing point and identifies the photographer through the hub's final sub.
    /// </summary>
    public bool TryGetStandingEntrance(out int floorId, out int groupId, out int ownerMainMissionId)
    {
        floorId = groupId = ownerMainMissionId = 0;
        if (ActivityModuleID == 0 || AfterGuideEntranceID == 0) return false;
        if (!GameData.MapEntranceData.TryGetValue(AfterGuideEntranceID, out var entrance)) return false;

        GameData.GetFloorInfo(entrance.PlaneID, entrance.FloorID, out var floorInfo);
        if (floorInfo == null) return false;
        if (AfterGuideEntranceID == InitEntranceID)
        {
            // The 4.8.51 camera guide and the standing NPC share an entrance id. The actual marker
            // (2436) belongs to NPC 12191 in the group of sub 802430702, not to landing group 1.
            if (ContentID != 150017 || ActivityModuleID != 5001701 || entrance.FloorID != 10201001 ||
                !MainMissionIDList.Contains(8024307) ||
                !floorInfo.Groups.TryGetValue(253, out var hub) || hub.OwnerMainMissionID != 8024307 ||
                !hub.NPCList.Any(npc => npc.ID == 400001 && npc.NPCID == 12191 && !npc.IsDelete)) return false;
            floorId = entrance.FloorID;
            groupId = hub.Id;
            ownerMainMissionId = hub.OwnerMainMissionID;
            return true;
        }

        if (!floorInfo.Groups.TryGetValue(entrance.StartGroupID, out var group)) return false;
        if (group.OwnerMainMissionID == 0 || !MainMissionIDList.Contains(group.OwnerMainMissionID)) return false;

        floorId = entrance.FloorID;
        groupId = group.Id;
        ownerMainMissionId = group.OwnerMainMissionID;
        return true;
    }
}
