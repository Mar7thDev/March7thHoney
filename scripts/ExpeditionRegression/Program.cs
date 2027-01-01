using March7thHoney.Data;
using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Database;
using March7thHoney.Database.Inventory;
using March7thHoney.Database.Player;
using March7thHoney.GameServer.Game.Expedition;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Internationalization;
using March7thHoney.Proto;
using March7thHoney.Util;

// Expedition harvest regression (resource-free): an active expedition pays its hourly reward for every accumulated
// hour (capped by Expedition_Harvest_Store_Max_Hours), the hour base is truncated to the hour like the client, and
// changing the team pays the old team first and restarts the clock.
var repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
var scratch = Path.Combine(Path.GetTempPath(), "m7h-expedition-regression-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(scratch);
Environment.CurrentDirectory = scratch;
var config = ConfigManager.Config;
config.Path.ConfigPath = scratch;
config.Path.LanguagePath = Path.Combine(repository, "Config/Languages");
config.Path.ResourcePath = Path.Combine(scratch, "no-raw-resource-json");
config.Path.DatabasePath = scratch;
config.Path.LogPath = Path.Combine(scratch, "Logs");
config.Database.DatabaseType = "sqlite";
config.Database.DatabaseName = "regression.db";
config.ServerOption.Language = "EN";
config.ServerOption.WelcomeMail.Enabled = false;
I18NManager.LoadLanguage();
new DatabaseHelper().Initialize(startSaveThread: false);

var failures = new List<string>();
var checks = 0;
void Check(string name, bool pass, string detail = "")
{
    checks++;
    Console.WriteLine($"{(pass ? "PASS" : "FAIL")} {name}{(pass || detail == "" ? "" : "  [" + detail + "]")}");
    if (!pass) failures.Add(name);
}

const int MaterialA = 114001, MaterialB = 114011, HcoinItem = 1;
GameData.ExpeditionDataData[1007] = new ExpeditionDataExcel { ExpeditionID = 1007 };
GameData.ExpeditionDataData[1008] = new ExpeditionDataExcel { ExpeditionID = 1008 };
GameData.ExpeditionHarvestDataData[1007] = new ExpeditionHarvestDataExcel { ExpeditionID = 1007, RewardID = 9001 };
GameData.ExpeditionHarvestDataData[1008] = new ExpeditionHarvestDataExcel { ExpeditionID = 1008, RewardID = 9002 };
GameData.RewardDataData[9001] = new RewardDataExcel { RewardID = 9001, ItemID_1 = MaterialA, Count_1 = 2 };
GameData.RewardDataData[9002] = new RewardDataExcel
{ RewardID = 9002, ItemID_1 = MaterialB, Count_1 = 2, Hcoin = 10 };
GameData.ConstValueCommonData["Expedition_Harvest_Store_Max_Hours"] = new GridFightDynamicValue { IntValue = 30 };

var player = new PlayerInstance(DatabaseHelper.Instance!.GetInstanceOrCreateNew<PlayerData>(72201)) { Uid = 72201 };
var manager = new ExpeditionManager(player);
long CountOf(List<ItemData> items, int itemId) => items.Where(x => x.ItemId == itemId).Sum(x => (long)x.Count);
long NowHour() => ExpeditionManager.FloorToHour(Extensions.GetUnixSec());

var (accepted, firstRewards) = manager.AcceptMultipleExpedition(
    [new ExpeditionInfo { Id = 1007 }, new ExpeditionInfo { Id = 1008 }]);
Check("accepting a team starts the harvest clock without paying",
    accepted.Select(x => x.Id).SequenceEqual([1007u, 1008u]) && firstRewards.Count == 0 &&
    manager.GetHarvestHours() == 0 && !manager.CanTakeRewardNow());

// An odd start offset still counts from the start of that hour, the same base the client uses.
manager.Data.RefreshTime = NowHour() - 3 * 3600 + 1234;
Check("harvest hours count from the start of the hour the clock began", manager.GetHarvestHours() == 3);

var threeHours = manager.BuildTakeRewardItems();
Check("taking pays every hourly reward times the accumulated hours",
    CountOf(threeHours, MaterialA) == 3 * 2 && CountOf(threeHours, MaterialB) == 3 * 2 &&
    CountOf(threeHours, HcoinItem) == 3 * 10);

manager.Data.RefreshTime = NowHour() - 40 * 3600;
Check("harvest hours are capped by Expedition_Harvest_Store_Max_Hours", manager.GetHarvestHours() == 30);
var capped = manager.BuildTakeRewardItems();
Check("the capped payout uses the cap, not the elapsed time",
    CountOf(capped, MaterialA) == 30 * 2 && CountOf(capped, MaterialB) == 30 * 2 &&
    CountOf(capped, HcoinItem) == 30 * 10);

manager.MarkRewardTaken();
Check("taking a reward resets the clock to now",
    !manager.CanTakeRewardNow() && manager.GetHarvestHours() == 0 &&
    Math.Abs(manager.GetRefreshTime() - Extensions.GetUnixSec()) <= 2);

manager.Data.RefreshTime = NowHour() - 5 * 3600;
var (changed, changeRewards) = manager.AcceptMultipleExpedition([new ExpeditionInfo { Id = 1008 }]);
Check("changing the team pays the old team first",
    changed.Select(x => x.Id).SequenceEqual([1008u]) && CountOf(changeRewards, MaterialA) == 5 * 2 &&
    CountOf(changeRewards, MaterialB) == 5 * 2 && CountOf(changeRewards, HcoinItem) == 5 * 10);
Check("changing the team restarts the clock", manager.GetHarvestHours() == 0);

manager.Data.RefreshTime = NowHour() - 2 * 3600;
var newTeam = manager.BuildTakeRewardItems();
Check("the new team pays only its own hourly reward",
    CountOf(newTeam, MaterialA) == 0 && CountOf(newTeam, MaterialB) == 2 * 2 &&
    CountOf(newTeam, HcoinItem) == 2 * 10);

Console.WriteLine($"Expedition regression checks: {checks}, failures: {failures.Count}");
return failures.Count == 0 ? 0 : 1;
