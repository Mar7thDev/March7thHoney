using March7thHoney.Data;
using Newtonsoft.Json;

namespace March7thHoney.GameServer.Game.Raid;

/// <summary>
///     The raw <c>RaidConfig.json</c> DisplayEventID per RaidID. The resource cache predates that column on
///     <see cref="March7thHoney.Data.Excel.RaidConfigExcel" />, so the value is read straight from the raw table, like
///     the other cache-miss columns restored in <see cref="ResourceCache" />.
/// </summary>
public static class RaidDisplayEventTable
{
    private static Dictionary<int, int>? _events;

    public static int Lookup(int raidId)
    {
        if (raidId <= 0) return 0;
        if (_events == null)
        {
            var map = new Dictionary<int, int>();
            try
            {
                if (ResourcePaths.FindExcel("RaidConfig.json") is { } file)
                    foreach (var row in JsonConvert.DeserializeObject<List<Row>>(File.ReadAllText(file.FullName)) ?? [])
                        if (row.RaidID > 0 && row.DisplayEventID > 0) map[row.RaidID] = row.DisplayEventID;
            }
            catch (Exception ex) when (ex is IOException or JsonException)
            {
                // fall back to an empty table: raid monsters keep their authored event
            }

            _events = map;
        }

        return _events.GetValueOrDefault(raidId);
    }

    private sealed class Row
    {
        [JsonProperty("RaidID")] public int RaidID { get; set; }
        [JsonProperty("DisplayEventID")] public int DisplayEventID { get; set; }
    }
}
