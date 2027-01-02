namespace March7thHoney.Database.MatchThree;

[DbTable("PlayerMatchThree")]
public sealed class PlayerMatchThreeData : BaseDatabaseDataHelper
{
    // Origami Bird Clash, first version: won levels as level id * 10 + mode, and bird id -> perch.
    public List<int> FinishedLevels { get; set; } = [];
    public Dictionary<int, int> Birds { get; set; } = [];

    // "Official Edition".
    public List<int> FinishedV2Levels { get; set; } = [];
    public Dictionary<int, int> V2Birds { get; set; } = [];
}
