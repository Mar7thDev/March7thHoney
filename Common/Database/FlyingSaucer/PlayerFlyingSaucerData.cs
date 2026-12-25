using March7thHoney.Util;
using MemoryPack;

namespace March7thHoney.Database.FlyingSaucer;

/// <summary>
///     Flying saucer and Raiden progress, and the sessions that a relogin on the same floor restores.
///     New table: an existing database gets it created empty on first start, so old players start with nothing.
/// </summary>
[DbTable("PlayerFlyingSaucer")]
public class PlayerFlyingSaucerData : BaseDatabaseDataHelper
{
    /// <summary>The client's RaidenDifficulty: 0 Normal, 1 Easy.</summary>
    public int Difficulty { get; set; }

    /// <summary>The saucer skin in use; 1 is the default one.</summary>
    public int SkinId { get; set; } = 1;

    /// <summary>Talent points not spent yet.</summary>
    public int TalentPoints { get; set; }

    public int HeartFragments { get; set; }

    /// <summary>Skills picked up and talents bought.</summary>
    public List<int> SkillIds { get; set; } = [];

    /// <summary>Pickup rows already granted, so that a level that is reset does not grant them again.</summary>
    public List<int> CollectedPickupIds { get; set; } = [];

    public List<int> OpenedChestIds { get; set; } = [];

    /// <summary>Revival coins already granted, as "floor:group:property".</summary>
    public List<string> CollectedRevivalCoins { get; set; } = [];

    public FlyingSaucerSession Saucer { get; set; } = new();
    public RaidenLevelSession Level { get; set; } = new();

    /// <summary>Last session id given out. It only increases: the client rejects a level session with the previous id.</summary>
    public uint LastSessionId { get; set; }
}

/// <summary>The saucer the player sits in. <see cref="SessionId" /> 0 means none.</summary>
[MemoryPackable]
public partial class FlyingSaucerSession
{
    public uint SessionId { get; set; }
    public int FloorId { get; set; }
    public uint GroupId { get; set; }
    public uint EnterPropId { get; set; }
    public uint GroundId { get; set; }
    public uint RevivePointId { get; set; }
    public Position Pos { get; set; } = new();
    public Position Rot { get; set; } = new();
}

/// <summary>The Raiden level being played. <see cref="SessionId" /> 0 means none.</summary>
[MemoryPackable]
public partial class RaidenLevelSession
{
    public uint SessionId { get; set; }
    public int FloorId { get; set; }
    public uint GroupId { get; set; }
    public uint InstanceId { get; set; }
    public uint EntranceEntityId { get; set; }
    public uint RevivePointId { get; set; }
}
