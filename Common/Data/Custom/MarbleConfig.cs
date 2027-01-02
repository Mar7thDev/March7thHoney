namespace March7thHoney.Data.Custom;

public sealed class MarbleConfig
{
    public int ShopItemId { get; set; }
    public int MaxShownSeals { get; set; }
    public Dictionary<int, List<MarbleItem>> Matches { get; set; } = [];
    public List<MarbleSealRule> Seals { get; set; } = [];
}

public sealed class MarbleItem
{
    public int Item { get; set; }
    public int Count { get; set; }
}

public sealed class MarbleSealRule
{
    public int Id { get; set; }

    // The seal is given when this sub-mission finishes.
    public int UnlockSubMissionId { get; set; }

    // The seal can be bought once this sub-mission has finished.
    public int BuySubMissionId { get; set; }
    public int Price { get; set; }
}
