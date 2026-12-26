using MemoryPack;

namespace March7thHoney.Database.AetherDivide;

[DbTable("PlayerAetherDivide")]
public sealed class PlayerAetherDivideData : BaseDatabaseDataHelper
{
    public AetherRecord Roster { get; set; } = new();
}

[MemoryPackable]
public partial record AetherRecord
{
    public Dictionary<int, AetherSpirit> Spirits { get; init; } = [];
    public Dictionary<int, int[]> Teams { get; init; } = [];
    public int CurrentSlot { get; init; } = 1;
    public int LastChallengeSlot { get; init; } = 1;
    public int EndlessMission { get; init; }
    public int[] Completed { get; init; } = [];
    public int[] Claimed { get; init; } = [];
    public int[] Stages { get; init; } = [];
    public long[] ClearedActors { get; init; } = [];
    public int[] Badges { get; init; } = [];
    public int[] KnownChips { get; init; } = [];
    public int ReturnEntry { get; init; }
}

[MemoryPackable]
public partial record AetherSpirit
{
    public int Id { get; init; }
    public int Level { get; init; } = 1;
    public int Exp { get; init; }
    public int Energy { get; init; }
    public Dictionary<int, int> Chips { get; init; } = [];
}
