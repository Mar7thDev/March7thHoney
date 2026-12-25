using Newtonsoft.Json;

namespace March7thHoney.Data.Custom;

/// <summary>
///     Our Wondrous Journey (我见奇旅, client namespace RPG.Client.ChallengeHoriz). The rows of
///     Config/Custom/ChallengeHoriz.json are decoded from the 4.8.51 client: ChallengeHorizGroupConfig,
///     ChallengeHorizMapData, ChallengeHorizMazeConfig, ChallengeHorizHardGroup, ChallengeHorizRewardLine, and four
///     tables whose file names are unknown (node layout, avatar duty, blessing buffs, lucky companion buffs). Column
///     names follow the getters of the client's own wrappers. The resource cache has none of these tables, so the file
///     is loaded from Config/Custom on every boot and not stored in Resource.bin.
/// </summary>
public class ChallengeHorizConfig
{
    [JsonProperty("Constants")] public ChallengeHorizConstants Constants { get; set; } = new();
    [JsonProperty("Groups")] public List<ChallengeHorizGroupRow> Groups { get; set; } = [];
    [JsonProperty("Maps")] public List<ChallengeHorizMapRow> Maps { get; set; } = [];
    [JsonProperty("HardGroups")] public List<ChallengeHorizHardGroupRow> HardGroups { get; set; } = [];
    [JsonProperty("Layouts")] public List<ChallengeHorizLayoutRow> Layouts { get; set; } = [];
    [JsonProperty("Challenges")] public List<ChallengeHorizChallengeRow> Challenges { get; set; } = [];
    [JsonProperty("RewardLines")] public List<ChallengeHorizRewardLineRow> RewardLines { get; set; } = [];
    [JsonProperty("AvatarDuties")] public List<ChallengeHorizAvatarDutyRow> AvatarDuties { get; set; } = [];

    /// <summary>Blessing (赐福) level to maze buff, by the avatar's duty.</summary>
    [JsonProperty("BuffData")] public List<ChallengeHorizBuffRow> BuffData { get; set; } = [];

    /// <summary>Lucky companion (吉运旅伴) level to maze buff, by the avatar's duty.</summary>
    [JsonProperty("EnhanceData")] public List<ChallengeHorizBuffRow> EnhanceData { get; set; } = [];

    /// <summary>The BattleTargetConfig rows of the stages; the cached table does not keep the comparison.</summary>
    [JsonProperty("BattleTargets")] public List<ChallengeHorizTargetRow> BattleTargets { get; set; } = [];

    /// <summary>The season's schedule table is not exported, so the newest season is the running one.</summary>
    public ChallengeHorizGroupRow? CurrentGroup => Groups.MaxBy(x => x.GroupId);

    public ChallengeHorizGroupRow? GetGroup(int id) => Groups.FirstOrDefault(x => x.GroupId == id);
    public ChallengeHorizMapRow? GetMap(int id) => Maps.FirstOrDefault(x => x.MapId == id);

    public ChallengeHorizHardGroupRow? GetHardGroup(int mapId) =>
        GetMap(mapId) is { } map ? HardGroups.FirstOrDefault(x => x.HardGroupId == map.HardGroupId) : null;

    /// <summary>The nodes of a map in node order.</summary>
    public List<ChallengeHorizLayoutRow> GetNodes(int mapId) =>
        GetMap(mapId) is { } map
            ? Layouts.Where(x => x.LayoutId == map.LayoutId).OrderBy(x => x.NodeId).ToList()
            : [];

    /// <summary>The map lists one challenge per node, in node order; node ids start at 1.</summary>
    public ChallengeHorizChallengeRow? GetChallenge(int mapId, int nodeId)
    {
        var challengeId = GetMap(mapId)?.ChallengeIdList.ElementAtOrDefault(nodeId - 1) ?? 0;
        return challengeId == 0 ? null : Challenges.FirstOrDefault(x => x.Id == challengeId);
    }

    /// <summary>A node and every node that can only be reached after it.</summary>
    public HashSet<int> GetNodeAndFollowing(int mapId, int nodeId)
    {
        var result = new HashSet<int> { nodeId };
        // Node ids ascend along the route, so one pass reaches every follower.
        foreach (var node in GetNodes(mapId))
            if (node.PreNodeIdList.Any(result.Contains))
                result.Add(node.NodeId);
        return result;
    }

    public int GetBuffId(List<ChallengeHorizBuffRow> table, int avatarId, int level)
    {
        if (level <= 0) return 0;
        var duty = AvatarDuties.FirstOrDefault(x => x.AvatarId == avatarId)?.AvatarType ?? 0;
        return table.Where(x => x.AvatarTag == duty && x.Level <= level).MaxBy(x => x.Level)?.MazeBuffId ?? 0;
    }

    public ChallengeHorizTargetRow? GetTarget(int id) => BattleTargets.FirstOrDefault(x => x.Id == id);
}

/// <summary>ConstValueClient rows ChallengeHoriz_*, except where a member says otherwise.</summary>
public class ChallengeHorizConstants
{
    /// <summary>Nodes one avatar can fight in per run.</summary>
    [JsonProperty("AvatarEnergy")] public int AvatarEnergy { get; set; } = 2;

    /// <summary>Blessings a run starts with.</summary>
    [JsonProperty("InitBuffNum")] public int InitBuffNum { get; set; } = 1;

    /// <summary>Avatars above the map's minimum that add one starting blessing.</summary>
    [JsonProperty("CharacterVariableBuffNum")] public int CharacterVariableBuffNum { get; set; } = 4;

    /// <summary>Rerolls of the blessing candidates per run.</summary>
    [JsonProperty("AvatarBuildResetTime")] public int AvatarBuildResetTime { get; set; } = 3;

    /// <summary>Avatars offered for one blessing. Assumed: no table or client constant with it was found.</summary>
    [JsonProperty("BuffCandidateNum")] public int BuffCandidateNum { get; set; } = 3;

    [JsonProperty("LimitedTimeBadgeGoldNum")] public int LimitedTimeBadgeGoldNum { get; set; } = 12;
    [JsonProperty("PermanentBadgeColorNum")] public int PermanentBadgeColorNum { get; set; } = 12;

    /// <summary>Loans of support avatars one player can give per season.</summary>
    [JsonProperty("FriendHelpMax")] public int FriendHelpMax { get; set; } = 20;

    [JsonProperty("ReturnEntranceID")] public int ReturnEntranceId { get; set; }
}

/// <summary>One season.</summary>
public class ChallengeHorizGroupRow
{
    [JsonProperty("GroupID")] public int GroupId { get; set; }
    [JsonProperty("MapIDList")] public List<int> MapIdList { get; set; } = [];

    /// <summary>Reward line group of the regular stars.</summary>
    [JsonProperty("RewardLineGroupLow")] public int RewardLineGroupLow { get; set; }

    /// <summary>Reward line group of the color stars.</summary>
    [JsonProperty("RewardLineGroupHigh")] public int RewardLineGroupHigh { get; set; }

    /// <summary>SpecialAvatar ids.</summary>
    [JsonProperty("TrialAvatarList")] public List<int> TrialAvatarList { get; set; } = [];

    /// <summary>Lucky companions: avatar id to level 1-3.</summary>
    [JsonProperty("AvatarEnhanceLevels")] public Dictionary<int, int> AvatarEnhanceLevels { get; set; } = [];
}

/// <summary>One difficulty.</summary>
public class ChallengeHorizMapRow
{
    [JsonProperty("MapID")] public int MapId { get; set; }
    [JsonProperty("LayoutID")] public int LayoutId { get; set; }
    [JsonProperty("HardGroupID")] public int HardGroupId { get; set; }
    [JsonProperty("ChallengeIDList")] public List<int> ChallengeIdList { get; set; } = [];
}

public class ChallengeHorizHardGroupRow
{
    [JsonProperty("HardGroupID")] public int HardGroupId { get; set; }
    [JsonProperty("CharacterMin")] public int CharacterMin { get; set; }
    [JsonProperty("CharacterMax")] public int CharacterMax { get; set; }
}

public class ChallengeHorizLayoutRow
{
    private const int KingTier = 3;

    [JsonProperty("LayoutID")] public int LayoutId { get; set; }
    [JsonProperty("NodeID")] public int NodeId { get; set; }

    /// <summary>1 small, 2 middle, 3 king (最终试炼).</summary>
    [JsonProperty("Tier")] public int Tier { get; set; }

    [JsonProperty("PreNodeIDList")] public List<int> PreNodeIdList { get; set; } = [];

    [JsonIgnore] public bool IsKing => Tier == KingTier;
}

/// <summary>The battle of a node. It is spawned like a Memory of Chaos stage: monster config in a maze group.</summary>
public class ChallengeHorizChallengeRow
{
    [JsonProperty("ID")] public int Id { get; set; }
    [JsonProperty("MapEntranceID")] public int MapEntranceId { get; set; }
    [JsonProperty("MazeGroupID")] public int MazeGroupId { get; set; }
    [JsonProperty("ConfigList")] public List<int> ConfigList { get; set; } = [];
    [JsonProperty("NpcMonsterIDList")] public List<int> NpcMonsterIdList { get; set; } = [];
    [JsonProperty("EventIDList")] public List<int> EventIdList { get; set; } = [];
    [JsonProperty("DebuffIDList")] public List<int> DebuffIdList { get; set; } = [];
    [JsonProperty("BuffIDList")] public List<int> BuffIdList { get; set; } = [];
    [JsonProperty("ChallengeTargetID")] public int ChallengeTargetId { get; set; }
    [JsonProperty("ChallengeColorTargetID")] public int ChallengeColorTargetId { get; set; }
}

public class ChallengeHorizRewardLineRow
{
    [JsonProperty("GroupID")] public int GroupId { get; set; }
    [JsonProperty("StarCount")] public int StarCount { get; set; }
    [JsonProperty("RewardID")] public int RewardId { get; set; }
}

public class ChallengeHorizAvatarDutyRow
{
    [JsonProperty("AvatarID")] public int AvatarId { get; set; }

    /// <summary>The client's ChallengeHorizAvatarDutyType: 1 DPS, 2 assist, 3 healer.</summary>
    [JsonProperty("AvatarType")] public int AvatarType { get; set; }
}

public class ChallengeHorizBuffRow
{
    [JsonProperty("AvatarTag")] public int AvatarTag { get; set; }
    [JsonProperty("Level")] public int Level { get; set; }
    [JsonProperty("MazeBuffID")] public int MazeBuffId { get; set; }
}

public class ChallengeHorizTargetRow
{
    [JsonProperty("ID")] public int Id { get; set; }

    /// <summary>LessEqual or GreaterEqual.</summary>
    [JsonProperty("ParamType")] public string ParamType { get; set; } = "";

    [JsonProperty("TargetParam")] public int TargetParam { get; set; }

    /// <summary>
    ///     An upper bound (rounds used, rage level) holds from the first moment of the battle, so it counts only for a
    ///     won one. A lower bound (waves, score) stays reached whatever happens afterwards.
    /// </summary>
    public bool IsReached(uint progress, bool won) =>
        ParamType == "LessEqual" ? won && progress <= TargetParam : progress >= TargetParam;
}
