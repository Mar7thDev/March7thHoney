namespace March7thHoney.Database.Alley;

[DbTable("PlayerAlley")]
public sealed class PlayerAlleyData : BaseDatabaseDataHelper
{
    // Aurum Alley funds: the balance of virtual item 281001.
    public int Funds { get; set; }
    public int PrestigeLevel { get; set; }
    public List<int> TakenPrestige { get; set; } = [];
    public List<int> ClaimedEvents { get; set; } = [];

    public int CurrentOrder { get; set; }
    public int LastOrder { get; set; }
    public int ShippedOrders { get; set; }
    public List<int> DoneOrders { get; set; } = [];
    public List<int> DoneSpecialOrders { get; set; } = [];
    public List<int> DoneRaidOrders { get; set; } = [];

    // Saved logistics maps (map id -> base64 of the message the client sent) and their scores.
    public Dictionary<int, string> Maps { get; set; } = [];
    public Dictionary<int, int> MaxScores { get; set; } = [];
    public Dictionary<int, int> PaidTiers { get; set; } = [];
}
