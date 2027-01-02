namespace March7thHoney.Database.Marble;

[DbTable("PlayerMarble")]
public sealed class PlayerMarbleData : BaseDatabaseDataHelper
{
    public List<int> FinishedMatches { get; set; } = [];
    public List<int> BoughtSeals { get; set; } = [];
    public List<int> ShownSeals { get; set; } = [];
}
