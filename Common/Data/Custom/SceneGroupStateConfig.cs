namespace March7thHoney.Data.Custom;

/// <summary>
///     Permitted transitions in SharedRuntimeGroup.GroupStateList. Keyed by floor, then by group
///     instance. Compiled caches from before these transitions were retained can use the same file.
/// </summary>
public sealed class SceneGroupStateConfig
{
    public Dictionary<int, Dictionary<int, SceneGroupTransitions>> Floors { get; set; } = [];
    public uint AmmoLimit { get; set; }
    public Dictionary<uint, WolfBroRule> WolfBro { get; set; } = [];

    public SceneGroupTransitions? Find(int floorId, int groupId) =>
        Floors.GetValueOrDefault(floorId)?.GetValueOrDefault(groupId);
}

public sealed class SceneGroupTransitions
{
    public uint Initial { get; set; }
    public Dictionary<uint, List<uint>> To { get; set; } = [];
}

public sealed class WolfBroRule
{
    public int Floor { get; set; }
    public int Control { get; set; }
    public List<int> Groups { get; set; } = [];
    public List<int> MonsterGroups { get; set; } = [];
}
