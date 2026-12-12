namespace March7thHoney.Data.Excel;

[ResourceEntity("BattlePassWeekConfig.json", OptionalFileNames = "BattlePassWeekConfig.json")]
public sealed class BattlePassWeekConfigExcel : ExcelResource
{
    public int ID { get; set; }
    public int BPLevelExp { get; set; }
    public int BPWeekMaxExp { get; set; }

    public override int GetId()
    {
        return ID;
    }

    public override void Loaded()
    {
        GameData.BattlePassWeekConfigData[ID] = this;
    }
}
