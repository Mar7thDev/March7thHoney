namespace March7thHoney.Data.Custom;

/// <summary>Training rules and references to the client's scenes, skills and stories. No presentation data.</summary>
public sealed class SwordTrainingConfig
{
    public Dictionary<int, SwordLine> Lines { get; set; } = [];
    public Dictionary<int, SwordTurn> Turns { get; set; } = [];
    public Dictionary<int, int> Exams { get; set; } = [];
    public Dictionary<int, int> EndingMissions { get; set; } = [];
    public Dictionary<int, int> Endings { get; set; } = [];
    public Dictionary<int, SwordSkill> Skills { get; set; } = [];
    public Dictionary<int, SwordRule> Conditions { get; set; } = [];
    public Dictionary<int, SwordRule> Effects { get; set; } = [];
    public Dictionary<int, int[]> Actions { get; set; } = [];
    public Dictionary<int, int[]> Options { get; set; } = [];
    public Dictionary<int, int[]> Abilities { get; set; } = [];
    public Dictionary<int, int[]> Groups { get; set; } = [];
    public Dictionary<int, int> GroupWeights { get; set; } = [];
    public Dictionary<int, int[]> Stories { get; set; } = [];
    public int[] Initial { get; set; } = [];
    public int[] RankThresholds { get; set; } = [];
    public int[] Events { get; set; } = [];
}

public sealed class SwordLine
{
    public int[] Turns { get; set; } = [];
    public int[] Endings { get; set; } = [];
    public int Reward { get; set; }
    public int Unlock { get; set; }
}

public sealed class SwordTurn
{
    public int Exam { get; set; }
    public int[] Actions { get; set; } = [];
    public int Group { get; set; }
    public int Picks { get; set; }
}

public sealed class SwordSkill
{
    public int Check { get; set; }
    public int[] Parents { get; set; } = [];
    public int Power { get; set; }
    public int Buff { get; set; }
}

public sealed class SwordRule
{
    public string Type { get; set; } = "";
    public int[] Args { get; set; } = [];
    public int[] Actions { get; set; } = [];
    public int Check { get; set; }
}
