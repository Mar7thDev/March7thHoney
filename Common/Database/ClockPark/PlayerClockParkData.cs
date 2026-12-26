using March7thHoney.Enums.Activity;
using MemoryPack;

namespace March7thHoney.Database.ClockPark;

/// <summary>Account progress and the suspended script of Clockie: Dreamjoy Memoir.</summary>
[DbTable("PlayerClockPark")]
public sealed class PlayerClockParkData : BaseDatabaseDataHelper
{
    public ClockParkProgress Progress { get; set; } = new();
}

[MemoryPackable]
public sealed partial class ClockParkProgress
{
    public Dictionary<uint, List<uint>> Chapters { get; set; } = [];
    public List<uint> Endings { get; set; } = [];
    public uint HighestScore { get; set; }
    public int BestBalancedAttribute { get; set; }
    public int MostSixes { get; set; }
    public bool ExactCheck { get; set; }
    public ClockParkRun? Run { get; set; }
    public Dictionary<uint, ClockParkStart> Starts { get; set; } = [];
}

[MemoryPackable]
public sealed partial class ClockParkStart
{
    public uint Script { get; set; }
    public List<uint> Path { get; set; } = [];
    public int[] Attributes { get; set; } = [];
}

[MemoryPackable]
public sealed partial class ClockParkRun
{
    public uint Script { get; set; }
    public string Transaction { get; set; } = "";
    public uint Chapter { get; set; }
    public List<uint> Path { get; set; } = [];
    public int[] Attributes { get; set; } = [];
    public ClockParkPhaseEnum Phase { get; set; }
    public uint Round { get; set; }
    public int CompletedRounds { get; set; }
    public uint Score { get; set; }
    public List<uint> Cards { get; set; } = [];
    public List<uint> Dice { get; set; } = [];
    public List<uint> Chain { get; set; } = [];
    public bool Passed { get; set; }
    public uint LotteryToken { get; set; }
    public uint LotteryUses { get; set; }
    public List<uint> Buffs { get; set; } = [];
}
