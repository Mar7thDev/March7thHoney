namespace March7thHoney.Data.Custom;

/// <summary>Numeric Aetherium Wars rules shared by the gyms, Hyperlink Matches and the tournament.</summary>
public sealed class AetherDivideConfig
{
    public int CommonExp { get; set; }
    public Dictionary<int, AetherSpiritRule> Spirits { get; set; } = [];
    public Dictionary<int, AetherTrialRule> Trials { get; set; } = [];
    public Dictionary<int, AetherDuelRule> Duels { get; set; } = [];
    public Dictionary<int, AetherGymRule> Gyms { get; set; } = [];
    public int[] Chips { get; set; } = [];
    public int[] UnlockLevels { get; set; } = [];
    public int[] Badges { get; set; } = [];
    public int[] BadgeItems { get; set; } = [];
}

public sealed class AetherSpiritRule
{
    public int Item { get; set; }
    public int Energy { get; set; }
    public bool Elite { get; set; }
    public int[] Costs { get; set; } = [];
    public int[] SlotLevels { get; set; } = [];
}

public sealed class AetherTrialRule
{
    public int Spirit { get; set; }
    public int Promotion { get; set; }
}

public sealed class AetherDuelRule
{
    public int Event { get; set; }
    public int Rank { get; set; }
    public int Mission { get; set; }
    public int Reward { get; set; }
    public int Objective { get; set; }
    public int Floor { get; set; }
}

public sealed class AetherGymRule
{
    public int Module { get; set; }
    public int RequiredMain { get; set; }
    public Dictionary<int, int> Captures { get; set; } = [];
    public Dictionary<int, int> Trainers { get; set; } = [];
}
