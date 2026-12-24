using March7thHoney.Util;
using Newtonsoft.Json.Linq;

namespace March7thHoney.Data.Rogue;

/// <summary>
///     Which Simulated Universe Occurrence handbook entries a RogueNPC unlocks, from RogueHandBookEvent.json's
///     UnlockNPCProgressIDList (its NPC field is obfuscated as FDOELDMEBPE). Read from the raw table on first use so
///     Resource.bin rows stay unchanged; without the table no Occurrence entry unlocks.
/// </summary>
public static class RogueHandbookEventUnlocks
{
    private static readonly object Gate = new();
    private static Dictionary<int, List<int>>? _byNpc;

    /// <summary>The handbook event ids the given RogueNPC unlocks; empty when none.</summary>
    public static IReadOnlyList<int> ForNpc(int npcId)
    {
        return Load().GetValueOrDefault(npcId) ?? [];
    }

    private static Dictionary<int, List<int>> Load()
    {
        if (Volatile.Read(ref _byNpc) is { } loaded) return loaded;
        lock (Gate)
        {
            _byNpc ??= Read();
            return _byNpc;
        }
    }

    private static Dictionary<int, List<int>> Read()
    {
        var map = new Dictionary<int, List<int>>();
        var file = ResourcePaths.FindExcel("RogueHandBookEvent.json");
        if (file == null) return map;

        try
        {
            foreach (var row in JArray.Parse(File.ReadAllText(file.FullName)).OfType<JObject>())
            {
                var eventId = row["EventHandbookID"]?.Value<int>() ?? 0;
                if (eventId == 0 || row["UnlockNPCProgressIDList"] is not JArray unlocks) continue;
                foreach (var npcId in unlocks.OfType<JObject>().Select(u => u["FDOELDMEBPE"]?.Value<int>() ?? 0)
                             .Where(id => id != 0))
                {
                    if (!map.TryGetValue(npcId, out var ids)) map[npcId] = ids = [];
                    if (!ids.Contains(eventId)) ids.Add(eventId);
                }
            }
        }
        catch (Exception ex)
        {
            new Logger("RogueHandbook").Warn("RogueHandBookEvent.json could not be read.", ex);
        }

        return map;
    }
}
