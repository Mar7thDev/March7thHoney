using MemoryPack;

namespace March7thHoney.Database.ChallengeChief;

/// <summary>
///     Ember Hunt (余烬讨伐) progress, one record per cleared challenge.
///     New table: an existing database gets it created empty on first start, so old players start with no records.
/// </summary>
[DbTable("PlayerChallengeChief")]
public class PlayerChallengeChiefData : BaseDatabaseDataHelper
{
    public Dictionary<int, ChallengeChiefRecord> Challenges { get; set; } = [];

    /// <summary>MonsterGroupID of every boss beaten, shown as discovered in the boss book.</summary>
    public List<int> DiscoveredMonsterGroups { get; set; } = [];
}

[MemoryPackable]
public partial class ChallengeChiefRecord
{
    public int ChallengeId { get; set; }

    /// <summary>BattleTargetConfig ids reached in any won battle.</summary>
    public List<int> AchievedTargets { get; set; } = [];

    /// <summary>Targets whose reward was paid.</summary>
    public List<int> RewardedTargets { get; set; } = [];

    /// <summary>The team of the recorded clear.</summary>
    public List<ChallengeChiefTeamMember> Team { get; set; } = [];

    public double ConsumedActionValue { get; set; }
    public int ConsumedRoundCount { get; set; }
}

[MemoryPackable]
public partial class ChallengeChiefTeamMember
{
    /// <summary>Proto AvatarType: own avatars are formal, a support character is an assist.</summary>
    public int AvatarType { get; set; }

    public int Id { get; set; }
    public int AssistUid { get; set; }
}
