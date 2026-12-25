using March7thHoney.Util;
using Newtonsoft.Json.Linq;

namespace March7thHoney.Data.Rogue;

/// <summary>
///     The official unlock condition of each Simulated Universe world: RogueAreaConfig.UnlockID -> RogueUnlockConfig
///     -> FinishWayRogue. The 4.8 worlds use four kinds: RogueFinishUnlock (a list of further unlock ids, Progress of
///     them must hold), FinishMission (Progress of the listed main missions finished), RoguePassAreaProgress (the world
///     with that AreaProgress cleared) and WorldLevel (at least Progress). Read from the raw tables on first use so
///     Resource.bin rows stay unchanged; without them no world has a condition.
/// </summary>
public static class RogueAreaUnlocks
{
    private static readonly object Gate = new();
    private static Tables? _tables;

    /// <summary>The world's unlock id, or 0 when it has none.</summary>
    public static int UnlockIdOf(int areaId)
    {
        return Load().AreaUnlock.GetValueOrDefault(areaId);
    }

    /// <summary>The condition behind an unlock id, or null when the tables do not name one.</summary>
    public static Condition? ConditionOf(int unlockId)
    {
        var tables = Load();
        return tables.UnlockFinishWay.TryGetValue(unlockId, out var finishWay)
            ? tables.FinishWays.GetValueOrDefault(finishWay)
            : null;
    }

    private static Tables Load()
    {
        if (Volatile.Read(ref _tables) is { } loaded) return loaded;
        lock (Gate)
        {
            _tables ??= Read();
            return _tables;
        }
    }

    private static Tables Read()
    {
        var tables = new Tables();
        try
        {
            foreach (var row in Rows("RogueAreaConfig.json"))
                if ((row["UnlockID"]?.Value<int>() ?? 0) is var unlock and > 0)
                    tables.AreaUnlock[row["RogueAreaID"]?.Value<int>() ?? 0] = unlock;
            foreach (var row in Rows("RogueUnlockConfig.json"))
                tables.UnlockFinishWay[row["RogueUnlockID"]?.Value<int>() ?? 0] = row["UnlockFinishWay"]?.Value<int>() ?? 0;
            foreach (var row in Rows("FinishWayRogue.json"))
                tables.FinishWays[row["ID"]?.Value<int>() ?? 0] = new Condition(
                    row["FinishType"]?.Value<string>() ?? "",
                    row["ParamInt1"]?.Value<int>() ?? 0,
                    row["ParamIntList"]?.Values<int>().ToList() ?? [],
                    row["Progress"]?.Value<int>() ?? 0);
        }
        catch (Exception ex)
        {
            new Logger("RogueAreaUnlocks").Warn("The Simulated Universe unlock tables could not be read.", ex);
            return new Tables();
        }

        return tables;
    }

    private static IEnumerable<JObject> Rows(string name)
    {
        var file = ResourcePaths.FindExcel(name);
        return file == null ? [] : JArray.Parse(File.ReadAllText(file.FullName)).OfType<JObject>();
    }

    public sealed record Condition(string FinishType, int ParamInt1, List<int> ParamIntList, int Progress);

    private sealed class Tables
    {
        public Dictionary<int, int> AreaUnlock { get; } = [];
        public Dictionary<int, int> UnlockFinishWay { get; } = [];
        public Dictionary<int, Condition> FinishWays { get; } = [];
    }
}
