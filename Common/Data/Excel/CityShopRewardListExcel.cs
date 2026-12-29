namespace March7thHoney.Data.Excel;

[ResourceEntity("CityShopRewardList.json", OptionalFileNames = "CityShopRewardList.json")]
public sealed class CityShopRewardListExcel : ExcelResource
{
    public int GroupID { get; set; }
    public int Level { get; set; }
    public int RewardID { get; set; }
    public int TotalItem { get; set; }

    public override int GetId()
    {
        return GroupID * 100 + Level;
    }

    public override void Loaded()
    {
        GameData.CityShopRewardListData[GetId()] = this;
    }
}
