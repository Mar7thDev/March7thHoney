namespace March7thHoney.Data.Custom;

/// <summary>Aurum Alley rules, generated from the 4.8.0 Alley tables and logistics maps (gen_alley.py).</summary>
public sealed class AlleyConfig
{
    public List<AlleyGoodsRule> Goods { get; set; } = [];
    public List<AlleyOrderRule> Orders { get; set; } = [];
    public List<AlleyOrderRule> RaidOrders { get; set; } = [];
    public List<AlleySpecialOrderRule> SpecialOrders { get; set; } = [];

    // Alley main mission -> what finishing it unlocks.
    public Dictionary<int, List<AlleyEffectRule>> Missions { get; set; } = [];
    public List<AlleyEventRule> Events { get; set; } = [];
    public List<AlleyPrestigeRule> Prestige { get; set; } = [];
    public List<AlleyScoreRule> MapRewards { get; set; } = [];
    public Dictionary<int, int> ShopEnergy { get; set; } = [];
    public Dictionary<int, AlleyBuffRule> Buffs { get; set; } = [];
    public List<AlleyGridRule> Grids { get; set; } = [];
}

public sealed class AlleyGoodsRule
{
    public int Id { get; set; }
    public int Profit { get; set; }
    public int Type { get; set; }
}

public sealed class AlleyContentRule
{
    public int Goods { get; set; }
    public int Count { get; set; }
}

public sealed class AlleyOrderRule
{
    public int Id { get; set; }
    public int Ship { get; set; }
    public int Unlock { get; set; }
    public int Profit { get; set; }
    public List<AlleyContentRule> Content { get; set; } = [];
}

public sealed class AlleySpecialOrderRule
{
    public int Id { get; set; }
    public int Unlock { get; set; }
    public int Reward { get; set; }
    public List<AlleyEffectRule> Conditions { get; set; } = [];
}

public sealed class AlleyEffectRule
{
    public string Type { get; set; } = "";
    public int Param1 { get; set; }
    public int Param2 { get; set; }
}

public sealed class AlleyEventRule
{
    public int Id { get; set; }
    public bool Main { get; set; }
    public int Start { get; set; }
    public int End { get; set; }
    public int Reward { get; set; }
    public int TriggerOrder { get; set; }
}

public sealed class AlleyPrestigeRule
{
    public int Level { get; set; }
    public int Cost { get; set; }
    public int Reward { get; set; }
}

public sealed class AlleyScoreRule
{
    public int Layer { get; set; }
    public int Score { get; set; }
    public int Reward { get; set; }
}

public sealed class AlleyBuffRule
{
    public string Type { get; set; } = "";
    public double Param1 { get; set; }
    public double Param2 { get; set; }
}

public sealed class AlleyConditionRule
{
    public string Type { get; set; } = "";
    public int Param { get; set; }
}

public sealed class AlleyCellRule
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Grid { get; set; }
    public List<AlleyConditionRule> Unlock { get; set; } = [];
    public List<AlleyConditionRule> Remove { get; set; } = [];
}

public sealed class AlleyGridRule
{
    public int Map { get; set; }
    public List<AlleyConditionRule> Conditions { get; set; } = [];
    public List<AlleyCellRule> Docks { get; set; } = [];
    public List<AlleyCellRule> Buffs { get; set; } = [];
}
