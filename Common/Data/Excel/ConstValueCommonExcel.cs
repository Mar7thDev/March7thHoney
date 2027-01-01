using MemoryPack;

namespace March7thHoney.Data.Excel;

// ConstValueCommon.json: shared server constants. The harvest model reads Expedition_Harvest_Store_Max_Hours from it.
[ResourceEntity("ConstValueCommon.json")]
[MemoryPackable]
public partial class ConstValueCommonExcel : ExcelResource
{
    public string ConstValueName { get; set; } = string.Empty;
    public GridFightDynamicValue Value { get; set; } = new();

    public override int GetId()
    {
        return StringComparer.Ordinal.GetHashCode(ConstValueName);
    }

    public override void Loaded()
    {
        if (!string.IsNullOrEmpty(ConstValueName))
            GameData.ConstValueCommonData[ConstValueName] = Value;
    }
}
