using MemoryPack;

namespace March7thHoney.Data.Excel;

// Expedition harvest rows: an active expedition pays its RewardID (RewardData.json) once per accumulated hour,
// up to ConstValueCommon.Expedition_Harvest_Store_Max_Hours hours.
[ResourceEntity("ExpeditionHarvestData.json")]
[MemoryPackable]
public partial class ExpeditionHarvestDataExcel : ExcelResource
{
    public int ExpeditionID { get; set; }
    public int RewardID { get; set; }
    public int Group { get; set; }
    public int Order { get; set; }

    public override int GetId()
    {
        return ExpeditionID;
    }

    public override void Loaded()
    {
        GameData.ExpeditionHarvestDataData[ExpeditionID] = this;
    }
}
