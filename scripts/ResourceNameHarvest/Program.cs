using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using March7thHoney.Data;

// Builds the path list for `demiurge res --namemap`. The client's resource index stores only path hashes and
// the dumper names an asset only when it is given its path, so every asset of a new version is skipped until
// its path is known. This collects candidate paths from what an export already contains; the dumper hashes
// each one and keeps those the index really has, so a wrong guess costs nothing. Read-only apart from the
// output file.
if (args.Length != 3)
{
    Console.Error.WriteLine("Usage: ResourceNameHarvest <keys listing from `demiurge res keys`> <exported resource directory> <new path list>");
    return 2;
}
var keysPath = Path.GetFullPath(args[0]);
var resourceRoot = Path.GetFullPath(args[1]);
var outputPath = Path.GetFullPath(args[2]);
if (File.Exists(outputPath)) throw new InvalidOperationException("Output must be a new file.");

// Names the listing already resolves. --namemap replaces the dumper's built-in list, so they are written back.
var known = new SortedSet<string>(StringComparer.Ordinal);
var unnamed = 0;
foreach (var line in File.ReadLines(keysPath))
{
    var parts = line.Split('\t');
    if (parts.Length < 2) continue;
    if (parts[1].Length > 0) known.Add(parts[1].Trim());
    else unnamed++;
}
Console.WriteLine($"Listing: {known.Count} named, {unnamed} unnamed.");

var candidates = new HashSet<string>(StringComparer.Ordinal);

// 1. Every resource path quoted inside an exported file.
var quoted = new Regex("\"((?:Config|Story|Stages|ExcelOutput|ExcelOutputGameCore)/[^\"\\\\\\r\\n]{1,220}?\\.json)\"", RegexOptions.Compiled);
var scanned = 0;
foreach (var file in Directory.EnumerateFiles(resourceRoot, "*.json", SearchOption.AllDirectories))
{
    if (Path.GetRelativePath(resourceRoot, file).StartsWith("TextMap", StringComparison.Ordinal)) continue;
    scanned++;
    var text = File.ReadAllText(file);
    if (!text.Contains(".json\"", StringComparison.Ordinal)) continue;
    foreach (Match match in quoted.Matches(text)) candidates.Add(match.Groups[1].Value);
}
Console.WriteLine($"Scanned {scanned} exported files: {candidates.Count} quoted paths.");

// 2. Every table the server loads, in both table directories.
var tables = typeof(GameData).Assembly.GetTypes()
    .Select(type => type.GetCustomAttribute<ResourceEntity>())
    .Where(attribute => attribute != null)
    .SelectMany(attribute => attribute!.FileName.SelectMany(name => name.Split(',', StringSplitOptions.TrimEntries)))
    .Where(name => name.EndsWith(".json", StringComparison.Ordinal))
    .ToHashSet(StringComparer.Ordinal);
foreach (var table in tables)
{
    candidates.Add("ExcelOutput/" + table);
    candidates.Add("ExcelOutputGameCore/" + table);
}
Console.WriteLine($"Server tables: {tables.Count}.");

// 3. The files of every main mission the mission tables mention. The sub-mission list is in the .partial file, which
// nothing quotes: without it no step of the mission can be accepted. Mission_<sub> is the level graph of a sub-mission.
var missions = new HashSet<long>();
var subMissions = new HashSet<long>();
foreach (var table in new[] { "MainMission.json", "SubMission.json", "MissionChapterConfig.json" })
{
    var path = Path.Combine(resourceRoot, "ExcelOutput", table);
    if (!File.Exists(path)) continue;
    using var document = JsonDocument.Parse(File.ReadAllText(path));
    var rows = document.RootElement.ValueKind == JsonValueKind.Array
        ? document.RootElement.EnumerateArray()
        : document.RootElement.EnumerateObject().Select(property => property.Value);
    foreach (var row in rows)
    {
        if (row.ValueKind != JsonValueKind.Object) continue;
        if (row.TryGetProperty("MainMissionID", out var id) && id.ValueKind == JsonValueKind.Number &&
            id.TryGetInt64(out var value))
            missions.Add(value);
        if (row.TryGetProperty("SubMissionID", out var subId) && subId.ValueKind == JsonValueKind.Number &&
            subId.TryGetInt64(out var subValue))
            subMissions.Add(subValue);
    }
}
foreach (var id in missions)
{
    candidates.Add($"Config/Level/Mission/{id}/MissionInfo_{id}.json");
    candidates.Add($"Config/Level/Mission/{id}/MissionInfo_{id}.partial.json");
}
foreach (var id in subMissions)
    if (missions.Contains(id / 100))
        candidates.Add($"Config/Level/Mission/{id / 100}/Mission_{id}.json");
Console.WriteLine($"Main mission ids: {missions.Count}, sub-mission ids: {subMissions.Count}.");

// 4. The floor file of every floor a plane lists. Nothing quotes these paths; a floor file in turn quotes its groups.
var floors = 0;
var planes = Path.Combine(resourceRoot, "ExcelOutput", "MazePlane.json");
if (File.Exists(planes))
{
    using var document = JsonDocument.Parse(File.ReadAllText(planes));
    var rows = document.RootElement.ValueKind == JsonValueKind.Array
        ? document.RootElement.EnumerateArray()
        : document.RootElement.EnumerateObject().Select(property => property.Value);
    foreach (var row in rows)
    {
        if (row.ValueKind != JsonValueKind.Object || !row.TryGetProperty("PlaneID", out var plane) ||
            !plane.TryGetInt64(out var planeId)) continue;
        var floorIds = new HashSet<long>();
        if (row.TryGetProperty("StartFloorID", out var start) && start.TryGetInt64(out var startId)) floorIds.Add(startId);
        if (row.TryGetProperty("FloorIDList", out var list) && list.ValueKind == JsonValueKind.Array)
            foreach (var floor in list.EnumerateArray())
                if (floor.TryGetInt64(out var floorId)) floorIds.Add(floorId);
        foreach (var floorId in floorIds.Where(id => id != 0))
        {
            candidates.Add($"Config/LevelOutput/RuntimeFloor/P{planeId}_F{floorId}.json");
            floors++;
        }
    }
}
Console.WriteLine($"Plane floors: {floors}.");

// 5. The overworld ability file of every player avatar and monster. Nothing quotes these paths either; the server
// derives them from the character config and entity paths (ResourceManager's adventure ability loader).
var abilities = new HashSet<string>(StringComparer.Ordinal);
foreach (var path in candidates.Concat(known))
{
    if (path.StartsWith("Config/ConfigCharacter/LocalPlayer/", StringComparison.Ordinal) &&
        path.EndsWith("_Config.json", StringComparison.Ordinal))
        abilities.Add(path.Replace("_Config.json", "_Ability.json").Replace("ConfigCharacter", "ConfigAdventureAbility"));
    else if (path.StartsWith("Config/ConfigEntity/NpcMonster/", StringComparison.OrdinalIgnoreCase) &&
             path.EndsWith("_Entity.json", StringComparison.Ordinal))
        // The index hashes the exact spelling: entities sit in NPCMonster, their abilities in NpcMonster.
        abilities.Add("Config/ConfigAdventureAbility/NpcMonster/" +
                      path["Config/ConfigEntity/NpcMonster/".Length..].Replace("_Entity.json", "_Ability.json"));
}
candidates.UnionWith(abilities);
Console.WriteLine($"Overworld ability files: {abilities.Count}.");

var fresh = candidates.Where(candidate => !known.Contains(candidate)).Order(StringComparer.Ordinal).ToList();
static string Resource(string relative) => "BakedConfig/" + relative[..^".json".Length] + ".bytes";
var output = new StringBuilder();
foreach (var relative in known) output.Append(Resource(relative)).Append('\n');
foreach (var relative in fresh) output.Append(Resource(relative)).Append('\n');
Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
File.WriteAllText(outputPath, output.ToString(), new UTF8Encoding(false));
Console.WriteLine($"Candidates not yet named: {fresh.Count}. Wrote {known.Count + fresh.Count} paths -> {outputPath}");
return 0;
