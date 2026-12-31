using MemoryPack;

namespace March7thHoney.Data.Excel;

/// <summary>
///     Raid Collection groups: the ordered collections of a group and the group that has to be finished first.
/// </summary>
[ResourceEntity("ActivityRaidCollectionGroup.json")]
[MemoryPackable]
public partial class ActivityRaidCollectionGroupExcel : ExcelResource
{
    public int RaidCollectionGroupID { get; set; }
    public List<int> RaidCollectionList { get; set; } = [];

    /// <summary>The group that must be finished first; 0 for a starting group.</summary>
    public int UnlockGroupID { get; set; }

    public override int GetId()
    {
        return RaidCollectionGroupID;
    }

    public override void Loaded()
    {
        GameData.ActivityRaidCollectionGroupData.Add(GetId(), this);
    }
}
