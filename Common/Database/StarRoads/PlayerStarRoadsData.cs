using MemoryPack;

namespace March7thHoney.Database.StarRoads;

/// <summary>
///     Cosmos in a Box (StarRoads) progress: one record per galaxy ever entered, plus what is shared by all galaxies.
///     New table: an existing database gets it created empty on first start, so old players start with no records.
/// </summary>
[DbTable("PlayerStarRoads")]
public class PlayerStarRoadsData : BaseDatabaseDataHelper
{
    public Dictionary<uint, StarRoadsGalaxyRecord> Galaxies { get; set; } = [];
    public uint LastPlayedGalaxyId { get; set; }

    /// <summary>Unspent inspiration (灵感), the currency of the tech tree.</summary>
    public uint SkillPoints { get; set; }

    public List<uint> Techs { get; set; } = [];

    /// <summary>Fiction chapter to the dialogue sequence last reached in it.</summary>
    public Dictionary<uint, uint> FictionCheckpoints { get; set; } = [];

    /// <summary>Totals over all galaxies that the activity's quests count, by StarRoadStarType and StarRoadFacility id.</summary>
    public Dictionary<uint, uint> BuiltSatellites { get; set; } = [];

    public Dictionary<uint, uint> BuiltFacilities { get; set; } = [];
    public long CoinsEarned { get; set; }

    /// <summary>A reread can move the bookmark back while the ending remains completed.</summary>
    public Dictionary<uint, uint> FictionEndings { get; set; } = [];
}

[MemoryPackable]
public partial class StarRoadsGalaxyRecord
{
    public uint GalaxyId { get; set; }

    /// <summary>The map as last uploaded by the client, merged with what the server owns: a serialised KECBBHAAKPE.</summary>
    public byte[] State { get; set; } = [];

    public int Coins { get; set; }

    /// <summary>Days played (StarRoadResource 104).</summary>
    public int Steps { get; set; }

    public uint NextFacilityId { get; set; }
    public uint NextEffectId { get; set; }

    /// <summary>Index of the last finished stage, 0 before the first.</summary>
    public uint FinishedStage { get; set; }

    public bool IsFinished { get; set; }
    public Dictionary<uint, StarRoadsQuestRecord> Quests { get; set; } = [];

    /// <summary>Triggered stories; true once the player has seen it.</summary>
    public Dictionary<uint, bool> Stories { get; set; } = [];

    public List<uint> FinishedGuides { get; set; } = [];

    /// <summary>Officer id to the index of the commission it is on.</summary>
    public Dictionary<uint, uint> Officers { get; set; } = [];

    /// <summary>Areas opened by effects.</summary>
    public List<uint> OpenedRegions { get; set; } = [];

    /// <summary>Inspiration earned in this galaxy.</summary>
    public uint SkillPoints { get; set; }

    public int HighestIncome { get; set; }

    /// <summary>Satellites bought from the map, by star type.</summary>
    public Dictionary<uint, uint> BoughtSatellites { get; set; } = [];

    /// <summary>Enemy broadcasters taken over, by instance id.</summary>
    public List<uint> ConvertedBroadcasters { get; set; } = [];

    /// <summary>Beast theme: planes held and planes ever built.</summary>
    public int Fleet { get; set; }

    public int FleetBuilt { get; set; }

    /// <summary>Beast theme: stars whose beast is defeated.</summary>
    public List<uint> DefeatedBosses { get; set; } = [];

    // Appended to keep existing MemoryPack galaxy records readable. Their Stories dictionary is
    // authoritative for old completions because the choices of those stories cannot be reconstructed.
    public Dictionary<uint, StarRoadsStoryReport> StoryReports { get; set; } = [];

    [MemoryPackOnDeserialized]
    private void RestoreMissingReports() => StoryReports ??= [];
}

[MemoryPackable]
public sealed partial class StarRoadsStoryReport
{
    public uint ResultId { get; set; }
    public List<uint> SequenceIds { get; set; } = [];
    public List<uint> Choices { get; set; } = [];
}

[MemoryPackable]
public partial class StarRoadsQuestRecord
{
    public uint Progress { get; set; }
    public bool IsFinished { get; set; }
}
