namespace March7thHoney.Data.Custom;

/// <summary>Numeric Underground Treasure Hunt rules from the supplied 4.8.51 tables.</summary>
public sealed class TreasureDungeonConfig
{
    public int Module { get; set; }
    public int Level { get; set; }
    public int Guide { get; set; }
    public int Opener { get; set; }
    public Dictionary<uint, TreasureGroupRule> Groups { get; set; } = [];
    public Dictionary<uint, TreasureRunRule> Dungeons { get; set; } = [];
    public Dictionary<uint, uint[]> Maps { get; set; } = [];
    public Dictionary<uint, TreasureGridRule> Grids { get; set; } = [];
    public Dictionary<uint, TreasureItemRule> Items { get; set; } = [];
    public Dictionary<uint, uint> Trials { get; set; } = [];
    public Dictionary<uint, TreasureEnemyRule> Enemies { get; set; } = [];
    public Dictionary<uint, TreasureGridBuffRule> GridBuffs { get; set; } = [];
    public Dictionary<uint, TreasureBuffRule> Buffs { get; set; } = [];
}

public sealed class TreasureGroupRule
{
    public int AttackBuff { get; set; }
    public int DefenceBuff { get; set; }
    public int MaxAttack { get; set; }
    public int MaxDefence { get; set; }
    public int AttackRatio { get; set; }
    public int HpConversion { get; set; }
    public int MaxHpConversion { get; set; }
}

public sealed class TreasureRunRule
{
    public uint Group { get; set; }
    public uint Previous { get; set; }
    public int Mission { get; set; }
    public int InitialExplore { get; set; }
    public int MaxExplore { get; set; }
    public int Cost { get; set; }
    public int Damage { get; set; }
    public uint[] Trials { get; set; } = [];
    public Dictionary<uint, TreasureFloorRule> Floors { get; set; } = [];
}

public sealed class TreasureFloorRule
{
    public uint[] Maps { get; set; } = [];
    public uint[] Buffs { get; set; } = [];
    public int Recovery { get; set; }
    public int[] HardLevels { get; set; } = [];
    public int HardGroup { get; set; }
    public int EliteGroup { get; set; }
}

public sealed class TreasureGridRule
{
    public string Type { get; set; } = "";
    public string Effect { get; set; } = "";
    public uint Param { get; set; }
    public uint[] Choices { get; set; } = [];
    public uint OnOpen { get; set; }
    public uint Replace { get; set; }
    public int SubType { get; set; }
}

public sealed class TreasureItemRule
{
    public string Type { get; set; } = "";
    public int Value { get; set; }
    public uint[] Params { get; set; } = [];
}

public sealed class TreasureEnemyRule
{
    public int Level { get; set; }
    public int[] Events { get; set; } = [];
    public int SpecialMonster { get; set; }
}

public sealed class TreasureGridBuffRule
{
    public string Type { get; set; } = "";
    public uint[] Params { get; set; } = [];
    public int MazeBuff { get; set; }
    public int MaxLevel { get; set; }
}

public sealed class TreasureBuffRule
{
    public string Type { get; set; } = "";
    public int MazeBuff { get; set; }
    public uint[] Show { get; set; } = [];
    public uint Group { get; set; }
    public int Uses { get; set; }
    public bool Carry { get; set; }
    public int Target { get; set; }
    public int Bonus { get; set; }
}
