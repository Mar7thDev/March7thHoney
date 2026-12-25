using Newtonsoft.Json;

namespace March7thHoney.Data.Custom;

/// <summary>
///     Cosmos in a Box (匣中银河): client namespace RPG.Client.StarRoads, activity 50171. The star maps are JSON assets the
///     resource export does not name, so Config/Custom/StarRoads.json carries what the server needs from them.
///     Loaded from Config/Custom on every boot and not stored in Resource.bin.
/// </summary>
public class StarRoadsConfig
{
    [JsonProperty("galaxies")] public List<StarRoadsGalaxyConfig> Galaxies { get; set; } = [];

    public StarRoadsGalaxyConfig? GetGalaxy(uint id) => Galaxies.FirstOrDefault(x => x.Id == id);
}

public class StarRoadsGalaxyConfig
{
    [JsonProperty("id")] public uint Id { get; set; }
    [JsonProperty("instances")] public List<StarRoadsInstanceConfig> Instances { get; set; } = [];
}

/// <summary>A body placed on the star map when a galaxy is entered.</summary>
public class StarRoadsInstanceConfig
{
    [JsonProperty("id")] public uint Id { get; set; }

    /// <summary>StarRoadStarType id.</summary>
    [JsonProperty("starType")] public uint StarType { get; set; }

    [JsonProperty("function")] public StarRoadsFunction Function { get; set; }
    [JsonProperty("x")] public int X { get; set; }
    [JsonProperty("y")] public int Y { get; set; }
    [JsonProperty("level")] public uint Level { get; set; }
    [JsonProperty("baseId")] public uint BaseId { get; set; }
}

/// <summary>The client's RPG.GameCore.StarRoadStarFunctionType.</summary>
public enum StarRoadsFunction
{
    Colonial = 0,
    Satellite = 1,
    Project = 2,
    BigColonial = 3
}
