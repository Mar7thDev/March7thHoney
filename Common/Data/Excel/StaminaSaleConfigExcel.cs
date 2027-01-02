using MemoryPack;

namespace March7thHoney.Data.Excel;

/// <summary>
///     Trailblaze Power purchase steps for the refill dialog (StaminaSaleConfig.json). Times is the 1-based
///     ordinal of the purchase in the daily window, Price maps item id → amount (item 1 is Stellar Jade) and
///     ToStamina is the Trailblaze Power granted. The client asks for the step after the used count it read from
///     GetBasicInfoScRsp.exchange_times; the shipped table has 8 steps (50/75/75/100/100/150/150/200 jade for 60).
/// </summary>
[ResourceEntity("StaminaSaleConfig.json")]
[MemoryPackable]
public partial class StaminaSaleConfigExcel : ExcelResource
{
    public int Times { get; set; }
    public Dictionary<int, int> Price { get; set; } = [];
    public int ToStamina { get; set; }

    public override int GetId()
    {
        return Times;
    }

    public override void Loaded()
    {
        GameData.StaminaSaleConfigData.Add(GetId(), this);
    }
}
