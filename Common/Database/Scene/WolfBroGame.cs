using March7thHoney.Util;
using MemoryPack;

namespace March7thHoney.Database.Scene;

/// <summary>Each Hanu board has its own ammunition and return point, even on a shared floor.</summary>
[MemoryPackable]
public partial class WolfBroGame
{
    public int Floor { get; set; }
    public string Transaction { get; set; } = "";
    public bool Playing { get; set; }
    public WolfBroAmmo Current { get; set; } = new();
    public WolfBroAmmo Archive { get; set; } = new();
    public Position Pos { get; set; } = new();
    public Position Rot { get; set; } = new();
    public Dictionary<int, List<int>> Defeated { get; set; } = [];
}

[MemoryPackable]
public partial class WolfBroAmmo
{
    public bool Activated { get; set; }
    public uint Count { get; set; }
    public List<Position> Drops { get; set; } = [];

    public WolfBroAmmo Copy() => new()
    {
        Activated = Activated, Count = Count, Drops = Drops.Select(pos => new Position(pos)).ToList()
    };
}
