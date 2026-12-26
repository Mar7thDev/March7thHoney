using MemoryPack;

namespace March7thHoney.Database.SpaceZoo;

[DbTable("PlayerSpaceZoo")]
public sealed class PlayerSpaceZooData : BaseDatabaseDataHelper
{
    public SpaceZooRecord Collection { get; set; } = new();
}

[MemoryPackable]
public partial record SpaceZooRecord
{
    public uint NextId { get; init; } = 1001;
    public Critter[] Cats { get; init; } = [];
    public uint[] Cattery { get; init; } = [];
    public uint[] Features { get; init; } = [];
    public uint[] Specials { get; init; } = [];
    public Dictionary<uint, uint> Chances { get; init; } = [];
    public int Born { get; init; }
    public int Placed { get; init; }
    public int Points { get; init; }
}

[MemoryPackable]
public partial record Critter
{
    public uint Id { get; init; }
    public uint Template { get; init; }
    public uint Special { get; init; }
    public uint[] Features { get; init; } = [];
    public uint[] Options { get; init; } = [];
    public uint PotentialSpecial { get; init; }
}
