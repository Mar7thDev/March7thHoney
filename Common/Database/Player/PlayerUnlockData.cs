using MemoryPack;

namespace March7thHoney.Database.Player;

[DbTable("UnlockData")]
public class PlayerUnlockData : BaseDatabaseDataHelper
{
    public List<int> HeadIcons { get; set; } = [];
    public List<int> ChatBubbles { get; set; } = [];
    public List<int> PhoneThemes { get; set; } = [];
    public List<int> PersonalCards { get; set; } = [];
    public List<int> PhoneCases { get; set; } = [];
    public Dictionary<int, List<int>> Skins { get; set; } = [];

    // Data Bank "Enemy Creatures": MonsterIDs of every won battle's stage waves. With missions on only these are
    // reported as killed; with missions off the Data Bank keeps listing every monster, as before.
    public List<int> ArchiveMonsters { get; set; } = [];

    // World shop (ShopID) -> claimed reputation level rewards, bit N = level N.
    public Dictionary<int, long> CityShopTaken { get; set; } = [];

    // Purchases of goods with a limit (GoodsID -> count in one refresh period). A new column; existing rows load it empty.
    public Dictionary<int, ShopPurchaseCount> ShopGoodsBought { get; set; } = [];

    // World shop (ShopID) -> cumulative reputation currency spent in that shop.
    public Dictionary<int, long> CityShopSpent { get; set; } = [];
}

[MemoryPackable]
public partial class ShopPurchaseCount
{
    /// <summary>
    ///     First day (yyyyMMdd) of the refresh period the purchases were made in; 0 when the limit never refreshes.
    /// </summary>
    public int Period { get; set; }

    public int Count { get; set; }
}
