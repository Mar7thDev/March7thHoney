using MemoryPack;

namespace March7thHoney.Database.StarFight;

[DbTable("PlayerStarFight")]
public sealed class PlayerStarFightData : BaseDatabaseDataHelper
{
    public Dictionary<int, StarFightGroupRecord> Groups { get; set; } = [];
}

[MemoryPackable]
public partial class StarFightGroupRecord
{
    public uint MaxPassDifficulty { get; set; }
    public bool HardChallenged { get; set; }
    public uint HardMaxWave { get; set; }
    public uint HardMaxLeftTurn { get; set; }
}
