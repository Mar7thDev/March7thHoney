using MemoryPack;

namespace March7thHoney.Data.Excel;

/// <summary>
///     Raid Collection entries (the Penacony, Luofu and Amphoreus raid replay pages). The client builds one entry per
///     row from its own tables; the server only reports which entries the player has finished.
/// </summary>
[ResourceEntity("ActivityRaidCollection.json")]
[MemoryPackable]
public partial class ActivityRaidCollectionExcel : ExcelResource
{
    public int RaidCollectionID { get; set; }
    public int RaidID { get; set; }

    public override int GetId()
    {
        return RaidCollectionID;
    }

    public override void Loaded()
    {
        GameData.ActivityRaidCollectionData.Add(GetId(), this);
    }
}
