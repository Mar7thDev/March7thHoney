using MemoryPack;

namespace March7thHoney.Database.TarotBook;

[DbTable("PlayerTarotBook")]
public sealed class PlayerTarotBookData : BaseDatabaseDataHelper
{
    // Replace a complete book on each action so a concurrent database flush cannot see half an unlock.
    public TarotBookRecord Book { get; set; } = new();
}

[MemoryPackable]
public partial record TarotBookRecord
{
    public uint[] Opened { get; init; } = [];
    public uint[] Unlocked { get; init; } = [];
    public uint[] Read { get; init; } = [];
    public uint[] Interactions { get; init; } = [];
    public uint[] FinishedInteractions { get; init; } = [];
}
