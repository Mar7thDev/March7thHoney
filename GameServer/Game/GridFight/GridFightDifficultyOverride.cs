using March7thHoney.Data;

namespace March7thHoney.GameServer.Game.GridFight;

public enum GridFightDifficultyOverrideResult
{
    Armed,
    UnfinishedRun,
    InvalidLevel,
    MissingDifficultyData,
}

public sealed partial class GridFightManager
{
    public const int MinimumInitialDifficultyOverride = 70;
    public const int MaximumInitialDifficultyOverride = 200;

    private readonly object _startGate = new();
    private uint _nextInitialDifficulty;

    public GridFightDifficultyOverrideResult ArmNextInitialDifficulty(int level)
    {
        lock (_startGate)
        {
            if (Session != null) return GridFightDifficultyOverrideResult.UnfinishedRun;
            if (level is < MinimumInitialDifficultyOverride or > MaximumInitialDifficultyOverride)
                return GridFightDifficultyOverrideResult.InvalidLevel;
            if (Catalog.StandardRoute.Count == 0 || !Catalog.StandardRoute.All(node =>
                    GameData.GridFightEnemyDifficultyLvData.TryGetValue(node.ChapterId, out var levels) &&
                    levels.ContainsKey((uint)level)))
                return GridFightDifficultyOverrideResult.MissingDifficultyData;

            _nextInitialDifficulty = (uint)level;
            return GridFightDifficultyOverrideResult.Armed;
        }
    }
}
