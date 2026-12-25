namespace March7thHoney.Database.VersionReward;

/// <summary>
///     Version reward progress of one term; everything restarts when <see cref="TermId" /> changes.
///     New table: an existing database gets it created empty on first start.
/// </summary>
[DbTable("PlayerVersionReward")]
public class PlayerVersionRewardData : BaseDatabaseDataHelper
{
    public int TermId { get; set; }

    /// <summary>Last daily window (yyyyMMdd) counted as active.</summary>
    public int LastActiveDay { get; set; }

    /// <summary>Monday (yyyyMMdd) of the week <see cref="WeekActiveDays" /> belongs to.</summary>
    public int WeekKey { get; set; }

    public int WeekActiveDays { get; set; }
    public int FinishedWeeks { get; set; }

    /// <summary>Reward indexes already claimed, starting at 1.</summary>
    public List<int> TakenIndexes { get; set; } = [];
}
