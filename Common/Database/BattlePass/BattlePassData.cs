namespace March7thHoney.Database.BattlePass;

[DbTable("BattlePass")]
public class BattlePassData : BaseDatabaseDataHelper
{
    public int ConfigId { get; set; }
    public int Exp { get; set; }
    public int Tier { get; set; } = 1;
    public List<int> ClaimedFree { get; set; } = [];
    public List<int> ClaimedPremium1 { get; set; } = [];
}
