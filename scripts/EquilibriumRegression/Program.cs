using March7thHoney.Configuration;
using March7thHoney.Data;
using March7thHoney.Data.Excel;
using March7thHoney.Data.Raid;
using March7thHoney.Database;
using March7thHoney.Database.Avatar;
using March7thHoney.Database.Generated;
using March7thHoney.Database.Inventory;
using March7thHoney.Database.Player;
using March7thHoney.Database.Scene;
using March7thHoney.Enums.Item;
using March7thHoney.GameServer.Game.Avatar;
using March7thHoney.GameServer.Game.Inventory;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Raid;
using March7thHoney.Internationalization;
using March7thHoney.Proto;
using March7thHoney.Util;
using Microsoft.Data.Sqlite;

// Resource-free regression for the 4.8 Equilibrium Trial world-level upgrade.

var repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
var scratch = Path.Combine(Path.GetTempPath(), "m7h-progression-regression-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(scratch);
Environment.CurrentDirectory = scratch;
var config = ConfigManager.Config;
config.Path.ConfigPath = scratch;
config.Path.LanguagePath = Path.Combine(repository, "Config/Languages");
config.Path.ResourcePath = Path.Combine(scratch, "resources");
config.Path.DatabasePath = scratch;
config.Path.LogPath = Path.Combine(scratch, "Logs");
config.Database.DatabaseType = "sqlite";
config.Database.DatabaseName = "regression.db";
config.ServerOption.Language = "EN";
config.ServerOption.WelcomeMail.Enabled = false;
I18NManager.LoadLanguage();
new DatabaseHelper().Initialize(startSaveThread: false);
var dbPath = Path.Combine(scratch, "regression.db");

var failures = new List<string>();
var checks = 0;
void Check(string name, bool pass, string detail = "")
{
    checks++;
    Console.WriteLine($"{(pass ? "PASS" : "FAIL")} {name}{(pass || detail == "" ? "" : "  [" + detail + "]")}");
    if (!pass) failures.Add(name);
}

// --- Equilibrium Trial raw table mapping --------------------------------------------------------------------------
var excelDir = Path.Combine(config.Path.ResourcePath, "ExcelOutput");
Directory.CreateDirectory(excelDir);
// WorldLevelConfig rows: Level L names the breakthrough mission raising Equilibrium Level from L to L+1.
File.WriteAllText(Path.Combine(excelDir, "WorldLevelConfig.json"), """
[
  {"Level": 0, "MaxPlayerLevel": 20, "LevelUpMission": 4020101},
  {"Level": 1, "MaxPlayerLevel": 30, "LevelUpMission": 4020102},
  {"Level": 2, "MaxPlayerLevel": 40, "LevelUpMission": 4020103},
  {"Level": 3, "MaxPlayerLevel": 50, "LevelUpMission": 4020104},
  {"Level": 4, "MaxPlayerLevel": 60, "LevelUpMission": 4020105},
  {"Level": 5, "MaxPlayerLevel": 65, "LevelUpMission": 4020106},
  {"Level": 6, "MaxPlayerLevel": 70, "LevelUpMission": 4020106}
]
""");
// Raid IDs are not in Equilibrium Level order: 41002 is Part Four (World Level 4), 41004 is Part Two (World Level 2).
File.WriteAllText(Path.Combine(excelDir, "RaidConfig.json"), """
[
  {"RaidID": 41001, "Type": "EquilibriumTrial", "MainMissionIDBefore": 4020101},
  {"RaidID": 41002, "Type": "EquilibriumTrial", "MainMissionIDBefore": 4020104},
  {"RaidID": 41003, "Type": "EquilibriumTrial", "MainMissionIDBefore": 4020103},
  {"RaidID": 41004, "Type": "EquilibriumTrial", "MainMissionIDBefore": 4020102},
  {"RaidID": 41005, "Type": "EquilibriumTrial", "MainMissionIDBefore": 4020105},
  {"RaidID": 41006, "Type": "EquilibriumTrial", "MainMissionIDBefore": 4020106},
  {"RaidID": 40001, "Type": "Mission", "MainMissionIDBefore": 4020101}
]
""");
EquilibriumTrialTables.Load();
Check("trial table has all six Equilibrium Trials", EquilibriumTrialTables.HasTrials);
Check("trial 41001 maps to World Level 1", EquilibriumTrialTables.GetTargetWorldLevel(41001) == 1);
Check("trial 41002 maps to World Level 4 (not raid-order 2)",
    EquilibriumTrialTables.GetTargetWorldLevel(41002) == 4);
Check("trial 41003 maps to World Level 3", EquilibriumTrialTables.GetTargetWorldLevel(41003) == 3);
Check("trial 41004 maps to World Level 2 (not raid-order 4)",
    EquilibriumTrialTables.GetTargetWorldLevel(41004) == 2);
Check("trial 41005 maps to World Level 5", EquilibriumTrialTables.GetTargetWorldLevel(41005) == 5);
Check("trial 41006 maps to World Level 6", EquilibriumTrialTables.GetTargetWorldLevel(41006) == 6);
Check("a non-trial raid has no target World Level", EquilibriumTrialTables.GetTargetWorldLevel(40001) == null);
Check("a different hard level has no target World Level", EquilibriumTrialTables.GetTargetWorldLevel(41001, 1) == null);

// Synthetic raid configs for RaidManager.FinishRaid.
foreach (var raidId in new[] { 41001, 41002, 41003, 41004, 41005, 41006, 40001 })
    GameData.RaidConfigData[raidId * 100] = new RaidConfigExcel { RaidID = raidId, HardLevel = 0, RewardList = [] };
GameData.ItemConfigData[101] = new ItemConfigExcel
{ ID = 101, ItemMainType = ItemMainTypeEnum.Material, PileLimit = 99999 };

var nextUid = 910100;
(PlayerInstance Player, RaidManager Raid, AvatarManager Avatar) MakePlayer(bool autoUpgrade, int level = 20,
    int worldLevel = 0, int promotion = 1)
{
    config.ServerOption.AutoUpgradeWorldLevel = autoUpgrade;
    var uid = nextUid++;
    var player = new PlayerInstance(uid) { Uid = uid };
    player.Data.Level = level;
    player.Data.WorldLevel = worldLevel;
    typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.InventoryManager))!
        .SetValue(player, new InventoryManager(player));
    var raid = new RaidManager(player);
    typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.RaidManager))!.SetValue(player, raid);
    var avatar = new AvatarManager(player);
    typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.AvatarManager))!.SetValue(player, avatar);
    avatar.Data.FormalAvatars.Add(new FormalAvatarInfo(1001, 1001, false) { Promotion = promotion });
    return (player, raid, avatar);
}

async ValueTask<RaidRecord> Finish(PlayerInstance player, RaidManager raid, int raidId)
{
    var record = new RaidRecord { RaidId = raidId, WorldLevel = 0, Status = RaidStatus.Doing };
    raid.Data.CurRaidId = raidId;
    raid.Data.CurRaidWorldLevel = 0;
    raid.Data.RaidRecordDatas[raidId] = new Dictionary<int, RaidRecord> { [0] = record };
    await raid.FinishRaid();
    return record;
}

int PersistedWorldLevel(int uid)
{
    using var db = new SqliteConnection($"Data Source={dbPath}");
    db.Open();
    var row = EntityStores.Map[typeof(PlayerData)].LoadAll(db).OfType<PlayerData>()
        .SingleOrDefault(x => x.Uid == uid);
    return row?.WorldLevel ?? -1;
}

// --- Equilibrium Trial world-level progression --------------------------------------------------------------------
{
    var (player, raid, _) = MakePlayer(true, level: 20, worldLevel: 0);
    var record = await Finish(player, raid, 41001);
    Check("clearing trial 41001 sets World Level 1 with AutoUpgradeWorldLevel on",
        player.Data.WorldLevel == 1 && record.Status == RaidStatus.Finish);
    DatabaseHelper.Instance!.SaveDatabase();
    Check("the new World Level is persisted", PersistedWorldLevel(player.Uid) == 1);
    await Finish(player, raid, 41001);
    Check("a repeated trial clear does not change World Level", player.Data.WorldLevel == 1);
}
{
    var (player, raid, _) = MakePlayer(false, level: 20, worldLevel: 0);
    await Finish(player, raid, 41001);
    Check("clearing trial 41001 sets World Level 1 with AutoUpgradeWorldLevel off", player.Data.WorldLevel == 1);
    await Finish(player, raid, 41002);
    Check("clearing trial 41002 then sets World Level 4", player.Data.WorldLevel == 4);
}
{
    var (player, raid, _) = MakePlayer(true, level: 65, worldLevel: 6);
    await Finish(player, raid, 41001);
    Check("an already higher World Level is not lowered by an earlier trial", player.Data.WorldLevel == 6);
}
{
    var (player, raid, _) = MakePlayer(false, level: 20, worldLevel: 0);
    await Finish(player, raid, 40001);
    Check("clearing a non-trial raid leaves World Level unchanged", player.Data.WorldLevel == 0);
}

// --- Missing raw tables fallback ----------------------------------------------------------------------------------
{
    var emptyDir = Path.Combine(scratch, "no-raw-tables");
    Directory.CreateDirectory(emptyDir);
    config.Path.ResourcePath = emptyDir;
    EquilibriumTrialTables.Load();
    Check("a cache-only boot has no trial targets", !EquilibriumTrialTables.HasTrials &&
        EquilibriumTrialTables.GetTargetWorldLevel(41001) == null);
    var (player, raid, _) = MakePlayer(false, level: 20, worldLevel: 0);
    await Finish(player, raid, 41001);
    Check("a cache-only boot keeps the previous World Level on trial clear", player.Data.WorldLevel == 0);
}

Console.WriteLine($"Equilibrium regression checks: {checks}, failures: {failures.Count}");
try { Directory.Delete(scratch, true); } catch (IOException) { }
return failures.Count == 0 ? 0 : 1;
