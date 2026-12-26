namespace March7thHoney.Database.TrackPhoto;

[DbTable("PlayerTrackPhoto")]
public sealed class PlayerTrackPhotoData : BaseDatabaseDataHelper
{
    /// <summary>A zero score still records a completed attempt. Unplayed stages have no entry.</summary>
    public Dictionary<uint, uint> BestScores { get; set; } = [];
}
