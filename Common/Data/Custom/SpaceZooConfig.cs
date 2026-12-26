namespace March7thHoney.Data.Custom;

/// <summary>Numeric Critter Pick rules from the client tables, kept separate from the shared cache.</summary>
public sealed class SpaceZooConfig
{
    public int Capacity { get; set; }
    public int MutationLimit { get; set; }
    public int[] Levels { get; set; } = [];
    public int[] SlotMissions { get; set; } = [];
    public uint[][] Tutorial { get; set; } = [];
    public Dictionary<uint, SpaceZooTemplate> Templates { get; set; } = [];
    public Dictionary<uint, int> Features { get; set; } = [];
    public Dictionary<uint, SpaceZooMaterial> Materials { get; set; } = [];
    public Dictionary<uint, SpaceZooRare> Specials { get; set; } = [];
}

public sealed class SpaceZooTemplate
{
    public int Mission { get; set; }
    public uint[] Features { get; set; } = [];
}

public sealed class SpaceZooMaterial
{
    public int Cost { get; set; }
    public int Mission { get; set; }
    public uint Feature { get; set; }
    public uint[] Hats { get; set; } = [];
}

public sealed class SpaceZooRare
{
    public int Mission { get; set; }
    public uint[] Pattern { get; set; } = [];
    public uint Item { get; set; }
    public int Points { get; set; }
    public bool Hidden { get; set; }
}
