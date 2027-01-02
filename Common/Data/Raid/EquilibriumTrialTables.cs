using Newtonsoft.Json;

namespace March7thHoney.Data.Raid;

/// <summary>
///     Maps each Equilibrium Trial raid to the Equilibrium (World) Level it unlocks.
///     <c>RaidConfig.Type</c> and <c>WorldLevelConfig.LevelUpMission</c> are not on the MemoryPack excel rows
///     (appending them would invalidate Resource.bin), so they are read from the raw tables after either boot path.
///     When the raw tables are absent, no trial target is known and world-level progression stays unchanged.
/// </summary>
public static class EquilibriumTrialTables
{
    private static readonly Dictionary<int, int> TargetWorldLevel = [];

    public static bool HasTrials { get; private set; }

    public static void Load()
    {
        TargetWorldLevel.Clear();
        HasTrials = false;

        // WorldLevelConfig row Level L has MaxPlayerLevel for the current Equilibrium Level and the main mission
        // required to raise it to L+1. RaidConfig.MainMissionIDBefore names that same mission for a trial.
        var levelUpMissions = new Dictionary<int, int>();
        foreach (var row in ReadObjects("WorldLevelConfig.json"))
        {
            var level = row.GetValueOrDefault("Level") as int? ?? 0;
            var mission = row.GetValueOrDefault("LevelUpMission") as int? ?? 0;
            if (mission > 0 && level is >= 0 and < 6) levelUpMissions[mission] = level + 1;
        }

        if (levelUpMissions.Count == 0) return;

        foreach (var row in ReadObjects("RaidConfig.json"))
        {
            if (row.GetValueOrDefault("Type") is not "EquilibriumTrial") continue;
            var missionBefore = row.GetValueOrDefault("MainMissionIDBefore") as int? ?? 0;
            if (!levelUpMissions.TryGetValue(missionBefore, out var target)) continue;
            var raidId = row.GetValueOrDefault("RaidID") as int? ?? 0;
            var hardLevel = row.GetValueOrDefault("HardLevel") as int? ?? 0;
            if (raidId <= 0) continue;

            TargetWorldLevel[raidId * 100 + hardLevel] = target;
            HasTrials = true;
        }
    }

    /// <summary>The Equilibrium Level granted by clearing this raid, or null when it is not a known trial.</summary>
    public static int? GetTargetWorldLevel(int raidId, int hardLevel = 0) =>
        TargetWorldLevel.TryGetValue(raidId * 100 + hardLevel, out var target) ? target : null;

    /// <summary>Streams integer and string fields of the top-level objects of a raw excel JSON array.</summary>
    private static IEnumerable<Dictionary<string, object?>> ReadObjects(string fileName)
    {
        var file = ResourcePaths.FindExcel(fileName);
        if (file == null) yield break;

        using var reader = new JsonTextReader(file.OpenText());
        var depth = 0;
        string? property = null;
        Dictionary<string, object?>? row = null;
        while (reader.Read())
        {
            switch (reader.TokenType)
            {
                case JsonToken.StartObject:
                    depth++;
                    if (depth == 1) row = [];
                    break;
                case JsonToken.EndObject:
                    if (depth == 1 && row != null) yield return row;
                    depth--;
                    property = null;
                    break;
                case JsonToken.PropertyName when depth == 1:
                    property = reader.Value as string;
                    break;
                case JsonToken.Integer when depth == 1 && property != null && row != null:
                    row[property] = Convert.ToInt32(reader.Value);
                    break;
                case JsonToken.Boolean when depth == 1 && property != null && row != null:
                    row[property] = reader.Value is true ? 1 : 0;
                    break;
                case JsonToken.String when depth == 1 && property != null && row != null:
                    row[property] = reader.Value as string;
                    break;
            }
        }
    }
}
