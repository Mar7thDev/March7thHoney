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

    // Shop purchase counts (GoodsID -> times bought) for goods with LimitTimes > 0.
    public Dictionary<int, int> ShopGoodsBought { get; set; } = [];
}
