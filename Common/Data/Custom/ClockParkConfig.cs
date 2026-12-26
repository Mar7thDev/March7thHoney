namespace March7thHoney.Data.Custom;

/// <summary>
///     Gameplay fields of the ClockPark tables. The client export has no round-to-hand table.
///     Hands and the initial attribute values are server policy, separately configurable from card effects.
/// </summary>
public sealed class ClockParkConfig
{
    public int Activity { get; set; }
    public int UnlockLevel { get; set; }
    public int EndlessRoundLimit { get; set; }
    public uint EndlessRoundScore { get; set; }
    public uint LotteryLimit { get; set; }
    public Dictionary<uint, int> SpecialMissionItems { get; set; } = [];
    public Dictionary<int, uint> RaidUnlockProgress { get; set; } = [];
    public Dictionary<uint, ClockParkScript> Scripts { get; set; } = [];
    public Dictionary<uint, ClockParkChapter> Chapters { get; set; } = [];
    public Dictionary<uint, List<List<uint>>> Hands { get; set; } = [];
    public Dictionary<uint, ClockParkCheck> Checks { get; set; } = [];
    public Dictionary<uint, ClockParkCard> Cards { get; set; } = [];
    public Dictionary<uint, ClockParkEffect> Effects { get; set; } = [];
    public Dictionary<uint, ClockParkBuff> Buffs { get; set; } = [];
    public Dictionary<uint, ClockParkLottery> Lottery { get; set; } = [];
}

public sealed class ClockParkScript
{
    public uint Start { get; set; }
    public int UnlockMain { get; set; }
    public int UnlockSub { get; set; }
    public uint Alternate { get; set; }
    public int Max { get; set; }
    public int[] Initial { get; set; } = [];
    public bool Endless { get; set; }
}

public sealed class ClockParkChapter
{
    public List<uint> Rounds { get; set; } = [];
    public uint Story { get; set; }
    public List<uint> Next { get; set; } = [];
    public uint Check { get; set; }
    public uint BranchRound { get; set; }
    public uint BranchCard { get; set; }
    public uint SpecialRound { get; set; }
    public uint SpecialCard { get; set; }
    public string SpecialType { get; set; } = "";
    public string Ending { get; set; } = "";
    public int Reward { get; set; }
    public uint Progress { get; set; }
    public uint ChainRoot { get; set; }
}

public sealed class ClockParkCheck
{
    public bool Sum { get; set; }
    public int[] Targets { get; set; } = [];
}

public sealed class ClockParkCard
{
    public string Type { get; set; } = "";
    public int Slots { get; set; }
    public int Priority { get; set; }
    public List<ClockParkAction> Actions { get; set; } = [];
}

public sealed class ClockParkAction
{
    public List<uint> Faces { get; set; } = [];
    public List<uint> Effects { get; set; } = [];
    public List<uint> Success { get; set; } = [];
}

public sealed class ClockParkEffect
{
    public string Type { get; set; } = "";
    public int A { get; set; }
    public int B { get; set; }
    public int C { get; set; }
    public List<int> Values { get; set; } = [];
}

public sealed class ClockParkBuff
{
    public int Attribute { get; set; }
    public int Rate { get; set; }
    public int Uses { get; set; }
}

public sealed class ClockParkLottery
{
    public int Weight { get; set; }
    public int[] Gains { get; set; } = [];
}
