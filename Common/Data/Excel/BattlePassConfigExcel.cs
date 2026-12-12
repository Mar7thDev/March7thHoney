namespace March7thHoney.Data.Excel;

[ResourceEntity("BattlePassConfig.json", OptionalFileNames = "BattlePassConfig.json")]
public sealed class BattlePassConfigExcel : ExcelResource
{
    public int ID { get; set; }
    public int GroupID { get; set; }
    public int ScheduleDataID { get; set; }
    public int BattlePassWeekID { get; set; }
    public int Purchase68 { get; set; }
    public int Purchase128 { get; set; }

    public override int GetId()
    {
        return ID;
    }

    public override void Loaded()
    {
        GameData.BattlePassConfigData[ID] = this;
    }
}
