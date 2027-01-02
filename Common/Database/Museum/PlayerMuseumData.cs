namespace March7thHoney.Database.Museum;

/// <summary>Everwinter City Museum progress. Accounts receive an empty row on first access.</summary>
[DbTable("PlayerMuseum")]
public class PlayerMuseumData : BaseDatabaseDataHelper
{
    public int Phase { get; set; } = 1;
    public long Funds { get; set; }
    public long RenewPoints { get; set; }
    public int FinishedTurns { get; set; }

    /// <summary>Area id to area level. A missing area is at level 1.</summary>
    public Dictionary<int, int> AreaLevels { get; set; } = [];

    /// <summary>Area id * 10 + stat (1-3) to stat level. A missing entry is at level 1.</summary>
    public Dictionary<int, int> StatLevels { get; set; } = [];

    /// <summary>Hired staff id to area id * 10 + position, or 0 when not assigned.</summary>
    public Dictionary<int, int> Staff { get; set; } = [];

    /// <summary>Running target id, or 0.</summary>
    public int Target { get; set; }

    public int TargetStartTurn { get; set; }
    public int LastTargetEndTurn { get; set; }
    public List<int> FinishedTargets { get; set; } = [];
    public List<int> FinishedMissions { get; set; } = [];

    /// <summary>Area id to turns that met every requirement since the running target started.</summary>
    public Dictionary<int, int> PerfectTurns { get; set; } = [];

    public int AllPerfectTurns { get; set; }

    /// <summary>Staff and exhibit ids whose collection reward was taken.</summary>
    public List<int> ClaimedRewards { get; set; } = [];
}
