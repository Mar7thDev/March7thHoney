namespace March7thHoney.Data.Custom;

/// <summary>RogueTournCocoonConfig rows and the selected Divergent Universe boss arena.</summary>
public sealed class PlanarOrnamentConfig
{
    public int Entry { get; set; }
    public int MonsterGroup { get; set; }
    public int MonsterSlot { get; set; }
    public int Stamina { get; set; }
    public int KeyCost { get; set; }
    public int MaximumRuns { get; set; }
    public Dictionary<int, PlanarDifficulty> Difficulties { get; set; } = [];
    public Dictionary<int, PlanarEncounter> Encounters { get; set; } = [];

    public bool TryResolve(int id, int difficulty, out PlanarStage stage)
    {
        stage = default;
        if (difficulty < 1 || !Difficulties.TryGetValue(difficulty, out var level) ||
            !Encounters.TryGetValue(id, out var fight) || difficulty > fight.Events.Length ||
            Stamina <= 0 || KeyCost <= 0 || MaximumRuns <= 0) return false;
        stage = new PlanarStage(id, difficulty, fight.Events[difficulty - 1], level, fight);
        return true;
    }
}

public sealed class PlanarEncounter
{
    public int Monster { get; set; }
    public int[] Sets { get; set; } = [];
    public int[] Events { get; set; } = [];
}

public sealed class PlanarDifficulty
{
    public int WorldLevel { get; set; }
    public int Experience { get; set; }
    public int[] Rarities { get; set; } = [];
}

public readonly record struct PlanarStage(int Id, int Difficulty, int Event, PlanarDifficulty Level, PlanarEncounter Fight);
