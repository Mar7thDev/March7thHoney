namespace March7thHoney.Data.Excel;

[ResourceEntity("BattlePassLevel.json", OptionalFileNames = "BattlePassLevel.json")]
public sealed class BattlePassLevelExcel : ExcelResource
{
    public int GroupID { get; set; }
    public int Level { get; set; }
    public int FreeReward { get; set; }
    public int PremiumFixedReward1 { get; set; }

    public override int GetId()
    {
        return GroupID * 1000 + Level;
    }

    public override void Loaded()
    {
        GameData.BattlePassLevelData[GetId()] = this;
    }
}
