namespace March7thHoney.Data.Custom;

/// <summary>
///     Scoring and entry columns from TrackPhotoStage and TrackPhotoTrashCanConfig. The raid's runtime groups
///     provide the NPCs. Keeping the small numerical tables here also supports cache-only deployments.
/// </summary>
public sealed class TrackPhotoConfig
{
    public List<TrackPhotoStageConfig> Stages { get; set; } = [];
    public List<TrackPhotoTargetConfig> Targets { get; set; } = [];
}

public sealed class TrackPhotoStageConfig
{
    public uint StageID { get; set; }
    public int ActivityModuleID { get; set; }
    public int RaidID { get; set; }
    public List<uint> StarList { get; set; } = [];
    public uint MaxScore { get; set; }
    public int TotalTrashCanNum { get; set; }
    public int UnlockSubMissionID { get; set; }

    public int Stars(uint score) => StarList.Count(threshold => score >= threshold);
}

public sealed class TrackPhotoTargetConfig
{
    public int NpcTemplateID { get; set; }
    public uint Score { get; set; }
    public uint ExtraScore { get; set; }
}
