using MemoryPack;

namespace March7thHoney.Database.GridFight;

[DbTable("GridFight")]
public class GridFightData : BaseDatabaseDataHelper
{
    // Base64 MemoryPack GridFightRunSnapshot of the live run (GameServer side); null when no run is open.
    public string? RunInstance { get; set; }

    // Session unique ids keep increasing across runs and restarts.
    public uint NextSessionUniqueId { get; set; } = 1;

    // Kept outside the disposable run. The column is NULL on accounts saved before discovery tracking.
    public Dictionary<uint, GridFightSeasonProgress>? ProgressBySeason { get; set; }
}

[MemoryPackable]
public partial class GridFightSeasonProgress
{
    public List<uint> Investments { get; set; } = [];
    public List<uint> Portals { get; set; } = [];
    public List<uint> SpotLights { get; set; } = [];
    public List<uint> PetPalGroups { get; set; } = [];
    public uint ClearedDivisionId { get; set; }
    public List<uint> TrackedRoles { get; set; } = [];
    public List<uint> MergedRoles { get; set; } = [];
    public List<uint> DressedEmblems { get; set; } = [];
    public List<uint> FullyEquippedRoles { get; set; } = [];
}
