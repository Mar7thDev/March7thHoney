using MemoryPack;
namespace March7thHoney.Data.Excel;

[ResourceEntity("FarmElementConfig.json")]
[MemoryPackable]
public partial class FarmElementConfigExcel : ExcelResource
{
    public int ID { get; set; }
    public int WorldLevel { get; set; }
    public int MappingInfoID { get; set; }
    public int StaminaCost { get; set; }
    public int MaxChallengeCnt { get; set; }
    public int StageID { get; set; }
    public List<int> DropList { get; set; } = [];

    public override int GetId()
    {
        return StageID;
    }

    public override void Loaded()
    {
        GameData.FarmElementConfigData[StageID] = this;
        GameData.FarmElementByIdData[ByIdKey] = this;
    }

    internal int ByIdKey => ID * 10 + WorldLevel;

    /// <summary>
    ///     The row of a Stagnant Shadow at a world level. The client names a shadow by ID, and its stage does not
    ///     identify it: in the 4.8.0 table shadows 1129 and 1903 share their seven stages, so the table keyed by
    ///     StageID holds only the later one.
    /// </summary>
    public static FarmElementConfigExcel? Find(int id, int worldLevel) =>
        GameData.FarmElementByIdData.GetValueOrDefault(unchecked(id * 10 + worldLevel)) is { } row &&
        row.ID == id && row.WorldLevel == worldLevel
            ? row
            : null;
}
