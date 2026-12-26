using MemoryPack;

namespace March7thHoney.Database.BoxingClub;

[DbTable("PlayerBoxingClub")]
public sealed class PlayerBoxingClubData : BaseDatabaseDataHelper
{
    public Dictionary<int, BoxingClubRecord> Challenges { get; set; } = [];
}

[MemoryPackable]
public partial class BoxingClubRecord
{
    public int BestRounds { get; set; }
    public bool FirstClearTaken { get; set; }
    public BoxingClubRun? Current { get; set; }
}

// A positive ID in TrialIds identifies a config-owned avatar, independent of the player's roster.
[MemoryPackable]
public partial class BoxingClubRun
{
    public int StageGroup { get; set; }
    public int StageIndex { get; set; }
    public int Rounds { get; set; }
    public int Resonance { get; set; }
    public List<int> OptionalBuffs { get; set; } = [];
    public List<int> Team { get; set; } = [];
    public List<int> TrialIds { get; set; } = [];
    public bool RosterLocked { get; set; }
}
