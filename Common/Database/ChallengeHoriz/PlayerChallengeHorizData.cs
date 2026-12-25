using March7thHoney.Database.Inventory;
using MemoryPack;

namespace March7thHoney.Database.ChallengeHoriz;

/// <summary>
///     Our Wondrous Journey (我见奇旅) progress. New table: an existing database gets it created empty on first start, so
///     old players start with no season history and no run.
/// </summary>
[DbTable("PlayerChallengeHoriz")]
public class PlayerChallengeHorizData : BaseDatabaseDataHelper
{
    /// <summary>By season group id.</summary>
    public Dictionary<int, ChallengeHorizSeasonData> Seasons { get; set; } = [];

    /// <summary>Loans of this player's support avatars, written by the borrowers' sessions.</summary>
    public List<ChallengeHorizSupportRecord> SupportRecords { get; set; } = [];
}

[MemoryPackable]
public partial class ChallengeHorizSeasonData
{
    public int GroupId { get; set; }
    public int BestRegularStars { get; set; }
    public int BestColorStars { get; set; }

    /// <summary>Star counts whose reward was paid.</summary>
    public List<int> ClaimedRegularStars { get; set; } = [];

    public List<int> ClaimedColorStars { get; set; } = [];
    public bool HasLimitedBadge { get; set; }
    public bool HasPermanentBadge { get; set; }

    /// <summary>Finished runs by map id.</summary>
    public Dictionary<int, ChallengeHorizMapHistory> Maps { get; set; } = [];

    /// <summary>The run in progress, or null.</summary>
    public ChallengeHorizRunData? Run { get; set; }
}

[MemoryPackable]
public partial class ChallengeHorizMapHistory
{
    public int MapId { get; set; }
    public int ChallengeTimes { get; set; }

    /// <summary>The node records of the best run.</summary>
    public List<ChallengeHorizNodeRecord> Records { get; set; } = [];
}

[MemoryPackable]
public partial class ChallengeHorizRunData
{
    public int MapId { get; set; }
    public List<ChallengeHorizMember> Squad { get; set; } = [];

    /// <summary>Avatars given the starting blessings. The others are on the node records that earned them.</summary>
    public List<ChallengeHorizMember> InitialBuffs { get; set; } = [];

    /// <summary>The avatars offered for the next blessing; empty when none is due.</summary>
    public List<ChallengeHorizMember> BuffCandidates { get; set; } = [];

    public int RemainingRerolls { get; set; }

    /// <summary>Planned teams by node id.</summary>
    public Dictionary<int, List<ChallengeHorizMember>> Plans { get; set; } = [];

    /// <summary>Results by node id.</summary>
    public Dictionary<int, ChallengeHorizNodeRecord> Records { get; set; } = [];

    /// <summary>The season's best stars when the run began.</summary>
    public int StartRegularStars { get; set; }

    public int StartColorStars { get; set; }

    /// <summary>The node entered and not left yet; 0 = none.</summary>
    public int CurrentNodeId { get; set; }

    public List<ChallengeHorizMember> CurrentTeam { get; set; } = [];

    /// <summary>A new result of the current node that the player has yet to keep or drop.</summary>
    public ChallengeHorizNodeRecord? PendingRecord { get; set; }
}

[MemoryPackable]
public partial class ChallengeHorizMember
{
    /// <summary>Proto AvatarType.</summary>
    public int AvatarType { get; set; }

    /// <summary>SpecialAvatar id of a trial avatar, otherwise the base avatar id.</summary>
    public int Id { get; set; }

    /// <summary>Owner of a borrowed avatar; 0 = own or trial.</summary>
    public int AssistUid { get; set; }

    public bool IsSame(ChallengeHorizMember other) =>
        AvatarType == other.AvatarType && Id == other.Id && AssistUid == other.AssistUid;
}

[MemoryPackable]
public partial class ChallengeHorizNodeRecord
{
    public int NodeId { get; set; }

    /// <summary>Proto BattleEndStatus.</summary>
    public int EndStatus { get; set; }

    public bool IsRegularTargetFinished { get; set; }
    public bool IsColorTargetFinished { get; set; }
    public uint RegularProgress { get; set; }
    public uint ColorProgress { get; set; }
    public List<ChallengeHorizLineupAvatar> Lineup { get; set; } = [];

    /// <summary>The avatar given the blessing this node earned; null while it is still to be chosen.</summary>
    public ChallengeHorizMember? BuffedAvatar { get; set; }
}

/// <summary>An avatar as it fought, with the gear it wore: a later team must not reuse that gear.</summary>
[MemoryPackable]
public partial class ChallengeHorizLineupAvatar
{
    public ChallengeHorizMember Member { get; set; } = new();

    /// <summary>The path fought on.</summary>
    public int AvatarId { get; set; }

    public int Level { get; set; }
    public int SkinId { get; set; }
    public ItemData? Equipment { get; set; }

    /// <summary>By relic slot.</summary>
    public Dictionary<int, ItemData> Relics { get; set; } = [];

    public int BuffLevel { get; set; }
}

[MemoryPackable]
public partial class ChallengeHorizSupportRecord
{
    public int GroupId { get; set; }
    public int BorrowerUid { get; set; }
    public int BaseAvatarId { get; set; }
    public int MapId { get; set; }
    public long Time { get; set; }
    public int RegularStars { get; set; }
    public int ColorStars { get; set; }
    public List<int> ClearedNodes { get; set; } = [];
}
