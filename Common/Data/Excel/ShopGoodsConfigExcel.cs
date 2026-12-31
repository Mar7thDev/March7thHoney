using MemoryPack;
using March7thHoney.Proto;
using Newtonsoft.Json;

namespace March7thHoney.Data.Excel;

[ResourceEntity("ShopGoodsConfig.json")]
[MemoryPackable]
public partial class ShopGoodsConfigExcel : ExcelResource
{
    public int GoodsID { get; set; }
    public int ShopID { get; set; }
    public int ItemID { get; set; }
    public int ItemCount { get; set; }
    public List<int> CurrencyList { get; set; } = [];
    public List<int> CurrencyCostList { get; set; } = [];

    [JsonIgnore] public Dictionary<int, int> CostList { get; set; } = [];

    // Appended members (MemoryPack: add at the end only). Old caches deserialize them as default. CostList is not in
    // the JSON but is part of the cache format, so new members go after it.
    public int LimitTimes { get; set; }

    /// <summary>
    ///     How often LimitTimes refreshes: DAILY, WEEK, MONTH, CYCLE, or empty for a limit that never does. Kept as text
    ///     so that a type this server does not know cannot be mistaken for a permanent limit.
    /// </summary>
    public string? RefreshType { get; set; }

    public override int GetId()
    {
        return GoodsID;
    }

    public override void Loaded()
    {
        for (var i = 0; i < CurrencyList.Count; i++) CostList.Add(CurrencyList[i], CurrencyCostList[i]);
    }

    public override void AfterAllDone()
    {
        var shopConfig = GameData.ShopConfigData[ShopID];
        shopConfig.Goods.Add(this);
    }

    public Goods ToProto(int buyTimes = 0)
    {
        return new Goods
        {
            EndTime = uint.MaxValue,
            GoodsId = (uint)GoodsID,
            ItemId = (uint)ItemID,
            BuyTimes = (uint)buyTimes
        };
    }
}
