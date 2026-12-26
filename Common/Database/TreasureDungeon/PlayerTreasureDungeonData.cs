using MemoryPack;

namespace March7thHoney.Database.TreasureDungeon;

[DbTable("PlayerTreasureDungeon")]
public sealed class PlayerTreasureDungeonData : BaseDatabaseDataHelper
{
    public TreasureProgress Progress { get; set; } = new();
}

[MemoryPackable]
public partial class TreasureProgress
{
    public Dictionary<uint, uint> Floors { get; set; } = [];
    public Dictionary<uint, TreasureStats> Groups { get; set; } = [];
    public Dictionary<uint, TreasureRun> Runs { get; set; } = [];
    public uint Active { get; set; }
}

[MemoryPackable]
public partial class TreasureStats
{
    public int Attack { get; set; }
    public int Defence { get; set; }
}

[MemoryPackable]
public partial class TreasureRun
{
    public uint Id { get; set; }
    public uint Floor { get; set; }
    public uint Map { get; set; }
    public int World { get; set; }
    public int Explore { get; set; }
    public uint Spent { get; set; }
    public uint Kills { get; set; }
    public uint Actions { get; set; }
    public bool Key { get; set; }
    public List<TreasureTile> Tiles { get; set; } = [];
    public List<TreasureMember> Members { get; set; } = [];
    public List<uint> Selected { get; set; } = [];
    public Dictionary<uint, int> Items { get; set; } = [];
    public Dictionary<uint, int> Buffs { get; set; } = [];
    public Dictionary<uint, uint> FoundItems { get; set; } = [];
    public Dictionary<uint, uint> FoundTrials { get; set; } = [];
}

[MemoryPackable]
public partial class TreasureMember
{
    public uint Id { get; set; }
    public int BaseId { get; set; }
    public bool Trial { get; set; }
    public int Hp { get; set; } = 10000;
    public int Sp { get; set; } = 5000;
}

[MemoryPackable]
public partial class TreasureTile
{
    public uint Rule { get; set; }
    public uint Param { get; set; }
    public int Event { get; set; }
    public bool Open { get; set; }
    public bool Empty { get; set; }
    public uint Timer { get; set; }
    public uint Stacks { get; set; }
}
