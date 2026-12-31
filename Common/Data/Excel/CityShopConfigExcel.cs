namespace March7thHoney.Data.Excel;

[ResourceEntity("CityShopConfig.json", OptionalFileNames = "CityShopConfig.json")]
public sealed class CityShopConfigExcel : ExcelResource
{
    public int ShopID { get; set; }
    public int RewardListGroupID { get; set; }
    public int ItemID { get; set; }
    public int MaxLevel { get; set; }

    public override int GetId()
    {
        return ShopID;
    }

    public override void Loaded()
    {
        GameData.CityShopConfigData[GetId()] = this;
    }
}
