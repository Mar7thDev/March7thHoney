namespace March7thHoney.Database.LimaoNews;

/// <summary>Persistent newspaper progress. Existing accounts receive an empty row on first access.</summary>
[DbTable("PlayerLimaoNews")]
public class PlayerLimaoNewsData : BaseDatabaseDataHelper
{
    public bool EnteredMainPage { get; set; }
    public uint TrackedSurvey { get; set; }
    public List<uint> PublishedPosts { get; set; } = [];
    public List<uint> PublishedIssues { get; set; } = [];
    public List<uint> UpvotedPosts { get; set; } = [];
    public List<uint> UpvotedInterviews { get; set; } = [];
    public List<uint> RepliedPosts { get; set; } = [];
    public Dictionary<uint, uint> CompletedEvents { get; set; } = [];
    public Dictionary<uint, List<uint>> FinishedMessages { get; set; } = [];
}
