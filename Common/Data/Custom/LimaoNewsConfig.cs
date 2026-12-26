namespace March7thHoney.Data.Custom;

/// <summary>
///     The server-side references from the LimaoNews tables. Stored separately from Resource.bin so an
///     existing cache can read the same office, survey and publication rules as a raw-resource boot.
/// </summary>
public sealed class LimaoNewsConfig
{
    public Dictionary<uint, LimaoNewsCondition> Conditions { get; set; } = [];
    public Dictionary<uint, List<uint>> Staff { get; set; } = [];
    public Dictionary<uint, LimaoNewsSurvey> Surveys { get; set; } = [];
    public Dictionary<int, List<int>> EntityMissions { get; set; } = [];
    public Dictionary<uint, LimaoNewsEvent> Events { get; set; } = [];
    public Dictionary<uint, LimaoNewsPost> Posts { get; set; } = [];
    public Dictionary<uint, LimaoNewsIssue> Issues { get; set; } = [];
    public Dictionary<uint, List<uint>> MessageChoices { get; set; } = [];
    public Dictionary<uint, uint> Sponsors { get; set; } = [];
}

public sealed class LimaoNewsCondition
{
    public string Type { get; set; } = "";
    public int Param { get; set; }
    public int Value { get; set; }
    public string Key { get; set; } = "";
    public List<int> Targets { get; set; } = [];
    public int Progress { get; set; } = 1;
}

public sealed class LimaoNewsSurvey
{
    public uint Type { get; set; }
    public uint Location { get; set; }
    public List<uint> Staff { get; set; } = [];
    public uint Show { get; set; }
    public uint Start { get; set; }
    public uint Finish { get; set; }
}

public sealed class LimaoNewsEvent
{
    public uint Staff { get; set; }
    public List<uint> Choices { get; set; } = [];
    public uint Message { get; set; }
    public int Level { get; set; }
}

public sealed class LimaoNewsPost
{
    public List<uint> Authors { get; set; } = [];
    public bool Automatic { get; set; }
    public uint Submit { get; set; }
    public int Reward { get; set; }
    public uint Reply { get; set; }
    public List<uint> ReplyEnds { get; set; } = [];
}

public sealed class LimaoNewsIssue
{
    public uint Show { get; set; }
    public uint Submit { get; set; }
    public List<uint> Interviews { get; set; } = [];
    public int Reward { get; set; }
}
