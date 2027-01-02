using System.Net;
using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Avatar;
using March7thHoney.Data.Config;
using March7thHoney.Data.Custom;
using March7thHoney.Data.Excel;
using March7thHoney.Database;
using March7thHoney.Database.Avatar;
using March7thHoney.Database.BattlePass;
using March7thHoney.Database.Challenge;
using March7thHoney.Database.Generated;
using March7thHoney.Database.Inventory;
using March7thHoney.Database.Lineup;
using March7thHoney.Database.Player;
using March7thHoney.Enums.Avatar;
using March7thHoney.Enums.Item;
using March7thHoney.Enums.Mission;
using March7thHoney.Enums.Quest;
using March7thHoney.GameServer.Game.Avatar;
using March7thHoney.GameServer.Game.BattlePass;
using March7thHoney.GameServer.Game.Challenge;
using March7thHoney.GameServer.Game.GridFight;
using March7thHoney.GameServer.Game.Inventory;
using March7thHoney.GameServer.Game.Lineup;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Quest;
using March7thHoney.GameServer.Game.Shop;
using March7thHoney.GameServer.Server;
using March7thHoney.GameServer.Server.Packet.Recv.Mission;
using March7thHoney.GameServer.Server.Packet.Send.Shop;
using March7thHoney.Internationalization;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using March7thHoney.Util;
using MemoryPack;
using Microsoft.Data.Sqlite;

// Inventory cost regression: removal, shop purchases, synthesis and item use must validate counts and balances
// before granting anything. Resource-free: synthetic item tables, isolated configuration, temporary SQLite.
var repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
var scratch = Path.Combine(Path.GetTempPath(), "m7h-inventory-regression-" + Guid.NewGuid().ToString("N"));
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
config.ServerOption.EnableMission = false;
I18NManager.LoadLanguage();
new DatabaseHelper().Initialize(startSaveThread: false);

var failures = new List<string>();
var checks = 0;
void Check(string name, bool pass)
{
    checks++;
    Console.WriteLine($"{(pass ? "PASS" : "FAIL")} {name}");
    if (!pass) failures.Add(name);
}

// --- Synthetic tables ------------------------------------------------------------------------------------------
const int Hcoin = 1, Scoin = 2, Material = 900001, OtherMaterial = 900002, Output = 900003, Resin = 236,
    WishfulResin = 237, GiftPack = 900004, RewardMaterial = 900005, Relic = 61011, OtherRelic = 61012,
    NormalCompose = 1, SpecialCompose = 2, EmptyCompose = 3, RelicCompose = 4, Shop = 1, MaterialGoods = 1;
void Item(int id, ItemMainTypeEnum type, ItemSubTypeEnum subType = ItemSubTypeEnum.Unknown) =>
    GameData.ItemConfigData[id] = new ItemConfigExcel
    {
        ID = id, ItemMainType = type, ItemSubType = subType, PileLimit = type == ItemMainTypeEnum.Virtual ? 0 : 99999
    };
Item(Hcoin, ItemMainTypeEnum.Virtual);
Item(Scoin, ItemMainTypeEnum.Virtual);
foreach (var id in new[] { Material, OtherMaterial, Output, Resin, WishfulResin, RewardMaterial })
    Item(id, ItemMainTypeEnum.Material);
Item(GiftPack, ItemMainTypeEnum.Usable, ItemSubTypeEnum.Gift);
Item(Relic, ItemMainTypeEnum.Relic);
Item(OtherRelic, ItemMainTypeEnum.Relic);
GameData.RewardDataData[1] = new RewardDataExcel { RewardID = 1, ItemID_1 = RewardMaterial, Count_1 = 5 };
GameData.ItemUseDataData[GiftPack] = new ItemUseDataExcel { UseDataID = GiftPack, UseParam = [1] };
foreach (var relicId in new[] { Relic, OtherRelic })
    GameData.RelicConfigData[relicId] = new RelicConfigExcel { ID = relicId, MainAffixGroup = 1, SubAffixGroup = 1 };
GameData.RelicMainAffixData[1] = new()
{
    [1] = new RelicMainAffixConfigExcel { GroupID = 1, AffixID = 1, Property = AvatarPropertyTypeEnum.AttackAddedRatio }
};
GameData.RelicSubAffixData[1] = new()
{
    [1] = new RelicSubAffixConfigExcel { GroupID = 1, AffixID = 1, Property = AvatarPropertyTypeEnum.AttackAddedRatio },
    [2] = new RelicSubAffixConfigExcel { GroupID = 1, AffixID = 2, Property = AvatarPropertyTypeEnum.DefenceAddedRatio },
    [3] = new RelicSubAffixConfigExcel { GroupID = 1, AffixID = 3, Property = AvatarPropertyTypeEnum.SpeedDelta },
    [4] = new RelicSubAffixConfigExcel { GroupID = 1, AffixID = 4, Property = AvatarPropertyTypeEnum.HPAddedRatio },
    [5] = new RelicSubAffixConfigExcel { GroupID = 1, AffixID = 5, Property = AvatarPropertyTypeEnum.HPDelta }
};
GameData.ItemComposeConfigData[NormalCompose] = new ItemComposeConfigExcel
{
    ID = NormalCompose, FormulaType = "Normal", ItemID = Output, CoinCost = 10, MaxCount = 9999,
    MaterialCost = [new MaterialItem { ItemID = Material, ItemNum = 3 }]
};
GameData.ItemComposeConfigData[SpecialCompose] = new ItemComposeConfigExcel
{
    ID = SpecialCompose, FormulaType = "Sepcial", ItemID = Output, MaxCount = 9999,
    SpecialMaterialCost = [Material, OtherMaterial], SpecialMaterialCostNumber = 2
};
// A cache from before the formula columns: the special-cost recipe restores without any cost.
GameData.ItemComposeConfigData[EmptyCompose] = new ItemComposeConfigExcel { ID = EmptyCompose, ItemID = Output };
GameData.ItemComposeConfigData[RelicCompose] = new ItemComposeConfigExcel
{
    ID = RelicCompose, FormulaType = "SelectedRelic", ItemID = 81014, CoinCost = 1000, MaxCount = 20,
    RelicList = [Relic], SpecialMaterialCost = [Resin], SpecialMaterialCostNumber = 1,
    MaterialCost = [new MaterialItem { ItemID = Material, ItemNum = 100 }]
};
var goods = new ShopGoodsConfigExcel { GoodsID = MaterialGoods, ShopID = Shop, ItemID = Output, CostList = { [Hcoin] = 160 } };
GameData.ShopConfigData[Shop] = new ShopConfigExcel { ShopID = Shop, Goods = [goods] };

// Only the managers under test are wired: PlayerInstance.InitializeAsync needs the full resource tables.
var player = new PlayerInstance(DatabaseHelper.Instance!.GetInstanceOrCreateNew<PlayerData>(70001)) { Uid = 70001 };
var inventory = new InventoryManager(player);
typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.InventoryManager))!.SetValue(player, inventory);
typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.ShopManager))!.SetValue(player, new ShopManager(player));
int Owned(int id) => (int)inventory.GetRemovableCount(id);
void SetBalance(int hcoin, int scoin, params (int id, int count)[] materials)
{
    player.Data.Hcoin = hcoin;
    player.Data.Scoin = scoin;
    inventory.Data.MaterialItems.Clear();
    inventory.Data.RelicItems.Clear();
    foreach (var (id, count) in materials) inventory.Data.MaterialItems.Add(new() { ItemId = id, Count = count });
}
ItemCost Pile(int id, uint num) => new() { PileItem = new PileItem { ItemId = (uint)id, ItemNum = num } };

// Equipment and relic settings must survive unrelated settings and must never relock existing items.
Item(910001, ItemMainTypeEnum.Equipment);
GameData.ItemConfigData[910001].Rarity = ItemRarityEnum.VeryRare;
GameData.ItemConfigData[Relic].Rarity = ItemRarityEnum.SuperRare;
var firstCone = await inventory.AddItem(910001, 1, notify: false);
Check("new high rarity light cones default to locked", firstCone?.Locked == true);
Check("basic info reports default auto lock", player.Data.PrivacySettings.ToSettingProto().AACOEHCFNDB);
inventory.UpdateAutoLockSetting(new UpdatePlayerSetting { AACOEHCFNDB = false });
inventory.UpdateAutoLockSetting(new UpdatePlayerSetting { BOMGNMDOGLM = true });
Check("an unrelated oneof does not reset auto lock", !player.Data.PrivacySettings.ToSettingProto().AACOEHCFNDB);
var unlocked = await inventory.AddItem(Relic, 1, false, sync: false);
Check("auto lock off leaves existing locks alone", unlocked?.Locked == false && inventory.Data.EquipmentItems[0].Locked);
inventory.UpdateAutoLockSetting(new UpdatePlayerSetting { AACOEHCFNDB = true });
foreach (var row in GameData.RelicSubAffixData[1].Values) row.StepNum = 2;
var (_, maxRelic) = await inventory.HandleRelic(Relic, ++inventory.Data.NextUniqueId, 15, 1,
    [(2, 1), (3, 1), (4, 1), (5, 1)], sync: false, maxSubAffixes: true);
Check("four explicit substats stay at four with maximum per-roll steps", maxRelic is { Locked: true } &&
    maxRelic.SubAffixes.Count == 4 && maxRelic.SubAffixes.All(a => a.Step == a.Count * 2));
Check("invalid explicit substats are rejected", (await inventory.HandleRelic(Relic, 1, 15, 1,
    [(2, 1), (2, 1)], sync: false)).Item2 == null);
SetBalance(100, 0, (Material, 5), (Material, 3));
Check("clear removes duplicate stacks once", await inventory.ClearItemById(Material) == (true, 8L) &&
    await inventory.ClearItemById(Material) == (true, 0L) && Owned(Material) == 0);
Check("clear rejects equipment, relics and unknown items", !(await inventory.ClearItemById(910001)).Supported &&
    !(await inventory.ClearItemById(Relic)).Supported && !(await inventory.ClearItemById(999999)).Supported);
Check("clear only removes the selected currency", await inventory.ClearItemById(Hcoin) == (true, 100L) &&
    player.Data.Hcoin == 0 && inventory.Data.EquipmentItems.Count == 1);
inventory.Data.EquipmentItems.Clear();

var energy = new AvatarEnergyConfig { MaxEnergy = { [1001] = 120, [1408] = 80 }, SpecialEnergyAvatarIds = [1408] };
Check("ordinary energy bars use thousandths and preserve the save ratio",
    energy.ToSpBar(1001, 7500) is { CurSp: 90000, MaxSp: 120000 } &&
    energy.FromBattleResult(1001, 90, 0) == 7500 && energy.FromBattleResult(1001, 45, 90) == 5000);
Check("special, unknown and GridFight energy bars stay normalized",
    energy.ToSpBar(1408, 7500).MaxSp == 10000 && energy.ToSpBar(0, 18000).CurSp == 10000 &&
    energy.ToSpBar(1001, 7500, true).CurSp == 7500 && energy.FromBattleResult(1001, double.NaN, 120) == 0);
GameData.GridFightRoleBasicInfoData[110702] = new GridFightRoleBasicInfoExcel { ID = 110702, Rarity = 4 };
config.Path.ResourceVersion = "4.7.51";
Check("original GridFight resources retain the old Phainon table", GridFightSession.GetPhainonKindlingGain(110702, 3) == 720);
config.Path.ResourceVersion = "4.7.55";
Check("4.7.55 three-star four-cost kindling", GridFightSession.GetPhainonKindlingGain(110702, 3) == 200);
config.Path.ResourceVersion = null;
var runtime = new GridFightRuntimeConfig { BossStarsByChapter = [2, 3, 3] };
Check("boss stars follow the chapter with a safe fallback", runtime.BossStar(2) == 3 && runtime.BossStar(4) == 2);
runtime.BossStarsByChapter = [2, 9, 3];
Check("invalid boss stars fall back to the default", runtime.BossStar(2) == 2);

var challenge = new ChallengeManager(player);
var pending = challenge.NextPreparationEnergy;
pending.Arm(6000);
var firstStart = pending.Peek();
pending.Arm(6000);
pending.Commit(firstStart);
Check("a new identical energy command survives an earlier start", pending.Peek().Energy == 6000);
await challenge.StartChallenge(-1, null, null);
Check("invalid stage does not spend one-shot energy", pending.Peek().Energy == 6000);
pending.Commit(pending.Peek());
Check("one-shot energy falls back to half after use", pending.Peek().Energy == 5000);
GameData.ChallengeConfigData[91] = new ChallengeConfigExcel { ID = 91 };
GameData.ChallengeConfigData[92] = new ChallengeConfigExcel { ID = 92, BossExcel = new() };
GameData.ChallengeMazeTierceConfigData[93] = new ChallengeMazeTierceConfigExcel { ID = 93, PreChallengeMazeID = 91 };
var records = challenge.ChallengeData;
challenge.AddHistory(91, 1, 100, 40, 60);
challenge.AddHistory(91, 3, 80, 30, 50);
Check("a lower challenge replay keeps the best split and can still improve stars",
    records.History[91] is { Stars: 3, Score: 100, ScoreOne: 40, ScoreTwo: 60 });
records.History[92] = new ChallengeHistoryData(player.Uid, 92);
records.TierceHistory[93] = new ChallengeTierceHistoryData { ChallengeId = 93 };
records.PeakTakenRewardIds[1] = [123];
records.TakenRewards[1] = new ChallengeGroupReward(player.Uid, 1);
records.TakenRewards[1].SetTakenReward(3);
Check("reset only the selected mode and its tierce records", challenge.ResetProgress(ChallengeResetMode.Memory) == 2 &&
    records.History.Keys.SequenceEqual([92]) && records.TierceHistory.Count == 0);
Check("reset is idempotent and never reopens taken rewards", challenge.ResetProgress(ChallengeResetMode.Memory) == 0 &&
    challenge.ResetProgress(ChallengeResetMode.All) == 1 && records.TakenRewards[1].HasTakenReward(3) &&
    records.PeakTakenRewardIds[1].SequenceEqual([123]));

// Before the auto-lock setting was appended, PrivacySettingsPb had six Boolean members.
var oldSettings = MemoryPackSerializer.Deserialize<PrivacySettingsPb>(new byte[] { 6, 1, 1, 1, 1, 1, 1 });
Check("older saves retain head-frame settings and default to auto lock",
    oldSettings is { HideHeadFrame: true } && oldSettings.ToSettingProto().AACOEHCFNDB);
Check("auto lock off persists", MemoryPackSerializer.Deserialize<PrivacySettingsPb>(
    MemoryPackSerializer.Serialize(new PrivacySettingsPb { AutoLockHighRarityItems = false }))?.AutoLockHighRarityItems == false);

SetBalance(0, 0);
Item(52, ItemMainTypeEnum.Virtual);
var pass = new BattlePassManager(player);
player.Components.Add(pass);
const BpRewardType free = BpRewardType.BpRewaradTypeFree;
Check("no fabricated pass when tables are missing", !pass.Available &&
    (await pass.TakeReward(1, free)).Code != Retcode.RetSucc);
new BattlePassConfigExcel { ID = 32, GroupID = 5, BattlePassWeekID = 1 }.Loaded();
new BattlePassWeekConfigExcel { ID = 1, BPLevelExp = 800 }.Loaded();
new BattlePassLevelExcel { GroupID = 5, Level = 1, FreeReward = 1, PremiumFixedReward1 = 1 }.Loaded();
new BattlePassLevelExcel { GroupID = 5, Level = 2, FreeReward = 2 }.Loaded();
Check("locked levels and premium rewards cannot be claimed",
    (await pass.TakeReward(2, free)).Code != Retcode.RetSucc &&
    (await pass.TakeReward(1, BpRewardType.BpRewaradTypePremium1)).Code != Retcode.RetSucc);
var claims = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ =>
    Task.Run(async () => await pass.TakeReward(1, free))));
Check("one claim per level under concurrent requests", claims.Count(r => r.Code == Retcode.RetSucc) == 1 &&
    Owned(RewardMaterial) == 5 && pass.ToProto().OKPOHIHPOKI == 1);
await inventory.AddItem(52, 800, false);
Check("virtual pass EXP levels up without an inventory stack", pass.ToProto().Level == 2 &&
    pass.ToProto().Exp == 800 && inventory.Data.MaterialItems.All(item => item.ItemId != 52));
GameData.RewardDataData[2] = new RewardDataExcel
    { RewardID = 2, ItemID_1 = Material, Count_1 = 2, ItemID_2 = 999999, Count_2 = 1, Hcoin = 3 };
Check("invalid mixed reward pays nothing and leaves level claimable",
    (await pass.TakeAllRewards()).Code != Retcode.RetSucc && Owned(Material) == 0 &&
    player.Data.Hcoin == 0 && pass.ToProto().OKPOHIHPOKI == 1);
GameData.RewardDataData[2].ItemID_2 = 0;
using (var db = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}"))
{
    db.Open();
    using var sql = db.CreateCommand();
    sql.CommandText = """
        CREATE TRIGGER fail_pass_update BEFORE UPDATE ON InventoryData
        BEGIN SELECT RAISE(ABORT, 'intentional inventory failure'); END;
        """;
    sql.ExecuteNonQuery();
    var failed = await pass.TakeAllRewards();
    sql.CommandText = "DROP TRIGGER fail_pass_update";
    sql.ExecuteNonQuery();
    var persisted = EntityStores.Map[typeof(BattlePassData)].LoadAll(db).OfType<BattlePassData>().Single();
    Check("a failed inventory write rolls back the pass receipt and balances on disk and in memory",
        failed is { Code: Retcode.RetSystemBusy, Items.Count: 0 } && persisted.ClaimedFree.SequenceEqual([1]) &&
        pass.ToProto().OKPOHIHPOKI == 1 && Owned(Material) == 0 && player.Data.Hcoin == 0);
}
Check("claim all pays only outstanding rewards once", (await pass.TakeAllRewards()).Code == Retcode.RetSucc &&
    (await pass.TakeAllRewards()).Code != Retcode.RetSucc && Owned(Material) == 2 &&
    player.Data.Hcoin == 3 && Owned(RewardMaterial) == 5 && new BattlePassManager(player).ToProto().OKPOHIHPOKI == 3);

using (var db = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}"))
{
    db.Open();
    var saved = EntityStores.Map[typeof(BattlePassData)].LoadAll(db).OfType<BattlePassData>().Single();
    var bag = EntityStores.Map[typeof(InventoryData)].LoadAll(db).OfType<InventoryData>().Single();
    var profile = EntityStores.Map[typeof(PlayerData)].LoadAll(db).OfType<PlayerData>().Single();
    Check("a fresh connection sees the committed rewards and claim receipt",
        saved.Exp == 800 && saved.ClaimedFree.SequenceEqual([1, 2]) && profile.Hcoin == 3 &&
        bag.MaterialItems.Single(i => i.ItemId == Material).Count == 2);
}
new BattlePassLevelExcel { GroupID = 5, Level = 65, FreeReward = 1 }.Loaded();
await pass.AddExp(64 * 800);
Check("claims above the verified mask width cannot wrap or pay twice",
    (await pass.TakeReward(65, free)).Code == Retcode.RetSucc &&
    (await pass.TakeReward(65, free)).Code != Retcode.RetSucc && pass.ToProto().OKPOHIHPOKI == 3);
new BattlePassConfigExcel { ID = 33, GroupID = 5, BattlePassWeekID = 1 }.Loaded();
Check("a new period starts at level one with no old claims", pass.ToProto() is { Level: 1, Exp: 0, OKPOHIHPOKI: 0 });
GameData.BattlePassConfigData.Remove(33);
Check("an older config cannot reopen a past period", !pass.Available);

var avatars = new AvatarManager(player);
typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.AvatarManager))!.SetValue(player, avatars);
typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.PlayerUnlockData))!.SetValue(player,
    DatabaseHelper.Instance.GetInstanceOrCreateNew<PlayerUnlockData>(player.Uid));
AvatarExRankMaterials.ApplyDocument(Newtonsoft.Json.Linq.JObject.Parse(
    File.ReadAllText(Path.Combine(repository, "Config/Custom/AvatarExRankMaterials.json"))));
var definition = AvatarExRankMaterials.Definitions.Values.First();
var ownedAvatar = new FormalAvatarInfo(definition.AvatarId, definition.AvatarId, false);
ownedAvatar.GetCurPathInfo().EquipId = 111;
avatars.Data.FormalAvatars.Add(ownedAvatar);
Check("protect the last owned character", avatars.CheckDeleteAvatar(ownedAvatar.AvatarId) == DeleteAvatarStatus.LastAvatar);
avatars.Data.FormalAvatars.Add(new FormalAvatarInfo(8001, 8002, false));
Check("protect every Trailblazer path", avatars.CheckDeleteAvatar(8002) == DeleteAvatarStatus.ProtectedAvatar);
var lineups = new LineupManager(player);
typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.LineupManager))!.SetValue(player, lineups);
var team = lineups.Data.Lineups[lineups.Data.CurLineup];
team.LeaderAvatarId = ownedAvatar.AvatarId;
team.BaseAvatars = [new LineupAvatarInfo { BaseAvatarId = ownedAvatar.AvatarId }];
Check("ExRank enables only a configured owned path", (await avatars.SetExRankEnabled(ownedAvatar.AvatarId, true)).Code == Retcode.RetSucc &&
    ownedAvatar.ActivatedExRankIds.Contains(definition.Id));
Check("ExRank off removes the enabled sidecar", (await avatars.SetExRankEnabled(null, false)).Count == 1 &&
    ownedAvatar.ActivatedExRankIds.Count == 0);
inventory.Data.EquipmentItems.Add(new() { UniqueId = 111, ItemId = 910001, Count = 1 });
inventory.Data.RelicItems.Add(new() { UniqueId = 112, ItemId = Relic, EquipAvatar = ownedAvatar.AvatarId, Count = 1 });
inventory.Data.RelicPresetPlans[2] = new() { AvatarId = ownedAvatar.AvatarId };
avatars.Data.DisplayAvatars.Add(ownedAvatar.AvatarId);
Check("delete releases both binding directions and repairs the current team",
    await avatars.DeleteAvatar(ownedAvatar.AvatarId) == DeleteAvatarStatus.Success &&
    team.BaseAvatars.Single().BaseAvatarId == 8001 && team.LeaderAvatarId == 8001 &&
    avatars.Data.DisplayAvatars.Count == 0 && inventory.Data.RelicPresetPlans.Count == 0 &&
    inventory.Data.RelicItems.Single().EquipAvatar == 0 && inventory.Data.EquipmentItems.Count == 1);
Check("a repeated avatar delete is harmless", await avatars.DeleteAvatar(ownedAvatar.AvatarId) == DeleteAvatarStatus.NotFound);
inventory.Data.EquipmentItems.Clear();

// --- Removal -----------------------------------------------------------------------------------------------------
SetBalance(100, 0, (Material, 5));
Check("RemoveItem rejects a negative currency count", await inventory.RemoveItem(Hcoin, -1_000_000_000) == null &&
                                                        player.Data.Hcoin == 100);
Check("RemoveItem rejects a negative material count", await inventory.RemoveItem(Material, -10) == null &&
                                                        Owned(Material) == 5);
Check("RemoveItem does not overdraw a currency", await inventory.RemoveItem(Hcoin, 101) == null &&
                                                  player.Data.Hcoin == 100);
Check("destroying ItemCount 0xC4653600 Jade is rejected", !await inventory.TryRemoveItems([(Hcoin, 0xC4653600L)]) &&
                                                         player.Data.Hcoin == 100);
Check("destroying more than owned is rejected", !await inventory.TryRemoveItems([(Material, 6)]) && Owned(Material) == 5);
Check("destroying zero is rejected", !await inventory.TryRemoveItems([(Material, 0)]));
Check("an unaffordable cost removes nothing", !await inventory.TryRemoveItems([(Material, 1), (Hcoin, 101)]) &&
                                              Owned(Material) == 5 && player.Data.Hcoin == 100);
Check("duplicate entries are checked by their total", !await inventory.TryRemoveItems([(Material, 3), (Material, 3)]) &&
                                                      Owned(Material) == 5);
Check("an affordable cost is removed", await inventory.TryRemoveItems([(Material, 2), (Hcoin, 40)]) &&
                                       Owned(Material) == 3 && player.Data.Hcoin == 60);

// --- Shop --------------------------------------------------------------------------------------------------------
SetBalance(0, 0);
var (retcode, bought) = await player.ShopManager!.BuyItem(Shop, MaterialGoods, 1);
Check("buying with zero balance is rejected", retcode == Retcode.RetItemNotEnough && bought.Count == 0 &&
                                              Owned(Output) == 0 && player.Data.Hcoin == 0);
SetBalance(1000, 0);
(retcode, bought) = await player.ShopManager.BuyItem(Shop, MaterialGoods, 0xFFFFFFFFL);
Check("GoodsNum 0xFFFFFFFF is rejected", retcode != Retcode.RetSucc && Owned(Output) == 0 && player.Data.Hcoin == 1000);
(retcode, bought) = await player.ShopManager.BuyItem(Shop, MaterialGoods, 0);
Check("GoodsNum 0 is rejected", retcode != Retcode.RetSucc && Owned(Output) == 0);
(retcode, bought) = await player.ShopManager.BuyItem(Shop, MaterialGoods, 7);
Check("buying more than the balance covers is rejected", retcode == Retcode.RetItemNotEnough && Owned(Output) == 0 &&
                                                         player.Data.Hcoin == 1000);
(retcode, bought) = await player.ShopManager.BuyItem(Shop, MaterialGoods, 6);
Check("an affordable purchase is charged in full", retcode == Retcode.RetSucc && Owned(Output) == 6 &&
                                                   player.Data.Hcoin == 40);

// --- Item synthesis ----------------------------------------------------------------------------------------------
SetBalance(0, 0);
var (composeRetcode, composed) = await inventory.ComposeItem(NormalCompose, 1, [Pile(Hcoin, 0xC4653600u)]);
Check("synthesis without materials is rejected", composeRetcode == Retcode.RetItemNotEnough && composed == null &&
                                                 Owned(Output) == 0);
SetBalance(0, 100, (Material, 3));
(composeRetcode, composed) = await inventory.ComposeItem(NormalCompose, 1, [Pile(Hcoin, 0xC4653600u)]);
Check("client cost entries are ignored for a normal recipe", composeRetcode == Retcode.RetSucc && Owned(Output) == 1 &&
                                                             Owned(Material) == 0 && player.Data.Scoin == 90 &&
                                                             player.Data.Hcoin == 0);
SetBalance(0, 100, (Material, 300));
(composeRetcode, _) = await inventory.ComposeItem(NormalCompose, -1, []);
Check("a negative synthesis count is rejected", composeRetcode != Retcode.RetSucc && Owned(Material) == 300);
(composeRetcode, _) = await inventory.ComposeItem(NormalCompose, 10_000, []);
Check("a synthesis count above MaxCount is rejected", composeRetcode != Retcode.RetSucc && Owned(Material) == 300);
(composeRetcode, _) = await inventory.ComposeItem(NormalCompose, 11, []);
Check("synthesis that the credits do not cover is rejected", composeRetcode == Retcode.RetItemNotEnough &&
                                                              Owned(Material) == 300 && player.Data.Scoin == 100);
SetBalance(0, 0, (Material, 1), (OtherMaterial, 1));
(composeRetcode, _) = await inventory.ComposeItem(SpecialCompose, 1, [Pile(Material, 1)]);
Check("a short special-material payment is rejected", composeRetcode != Retcode.RetSucc && Owned(Output) == 0 &&
                                                      Owned(Material) == 1);
(composeRetcode, _) = await inventory.ComposeItem(SpecialCompose, 1, [Pile(Material, 1), Pile(Hcoin, 1)]);
Check("special-material entries outside the recipe do not count", composeRetcode != Retcode.RetSucc && Owned(Output) == 0);
(composeRetcode, _) = await inventory.ComposeItem(SpecialCompose, 1, [Pile(Material, 1), Pile(OtherMaterial, 1)]);
Check("a special-material payment from the recipe's list is accepted", composeRetcode == Retcode.RetSucc &&
    Owned(Output) == 1 && Owned(Material) == 0 && Owned(OtherMaterial) == 0);
(composeRetcode, _) = await inventory.ComposeItem(EmptyCompose, 1, []);
Check("a recipe without any cost is rejected", composeRetcode != Retcode.RetSucc && Owned(Output) == 1);

// --- Relic synthesis ---------------------------------------------------------------------------------------------
ComposeSelectedRelicCsReq RelicReq(int relicId, uint mainAffix = 1, uint count = 1, params uint[] subAffixes)
{
    var req = new ComposeSelectedRelicCsReq
    {
        ComposeId = RelicCompose, ComposeRelicId = (uint)relicId, MainAffixId = mainAffix, Count = count,
        ComposeItemList = new ItemCostData { ItemList = { Pile(Resin, count), Pile(Hcoin, 0xC4653600u) } }
    };
    req.SubAffixIdList.AddRange(subAffixes);
    return req;
}
SetBalance(0, 0);
var (relicRetcode, relics) = await inventory.ComposeRelic(RelicReq(Relic));
Check("relic synthesis without materials is rejected", relicRetcode == Retcode.RetItemNotEnough && relics.Count == 0 &&
                                                       inventory.Data.RelicItems.Count == 0 && player.Data.Hcoin == 0);
SetBalance(0, 10000, (Material, 1000), (Resin, 10), (WishfulResin, 10));
(relicRetcode, relics) = await inventory.ComposeRelic(RelicReq(OtherRelic));
Check("a relic outside the recipe's RelicList is rejected", relicRetcode != Retcode.RetSucc &&
                                                             inventory.Data.RelicItems.Count == 0 && Owned(Resin) == 10);
(relicRetcode, relics) = await inventory.ComposeRelic(RelicReq(Relic, mainAffix: 99));
Check("a main affix outside the relic's group is rejected", relicRetcode != Retcode.RetSucc &&
                                                             inventory.Data.RelicItems.Count == 0);
(relicRetcode, relics) = await inventory.ComposeRelic(RelicReq(Relic, subAffixes: [99]));
Check("a sub affix outside the relic's group is rejected", relicRetcode != Retcode.RetSucc &&
                                                            inventory.Data.RelicItems.Count == 0);
(relicRetcode, relics) = await inventory.ComposeRelic(RelicReq(Relic, subAffixes: [1]));
Check("a sub affix repeating the main stat is rejected", relicRetcode != Retcode.RetSucc &&
                                                          inventory.Data.RelicItems.Count == 0);
(relicRetcode, relics) = await inventory.ComposeRelic(RelicReq(Relic, subAffixes: [2, 3, 4]));
Check("more than two designated sub affixes are rejected", relicRetcode != Retcode.RetSucc &&
                                                            inventory.Data.RelicItems.Count == 0);
(relicRetcode, relics) = await inventory.ComposeRelic(RelicReq(Relic, subAffixes: [2, 3]));
Check("designated sub affixes without resin are rejected", relicRetcode == Retcode.RetItemNotEnough &&
                                                            inventory.Data.RelicItems.Count == 0 && Owned(Resin) == 10);
(relicRetcode, relics) = await inventory.ComposeRelic(RelicReq(Relic, count: 21));
Check("a relic count above MaxCount is rejected", relicRetcode != Retcode.RetSucc && inventory.Data.RelicItems.Count == 0);
(relicRetcode, relics) = await inventory.ComposeRelic(RelicReq(Relic, count: 2));
Check("a valid relic synthesis charges the recipe and ignores client cost entries",
    relicRetcode == Retcode.RetSucc && relics.Count == 2 && relics.All(relic => relic.ItemId == Relic && relic.MainAffix == 1) &&
    Owned(Material) == 800 && player.Data.Scoin == 8000 && Owned(Resin) == 8 && player.Data.Hcoin == 0);
var designated = RelicReq(Relic, subAffixes: [2, 3]);
designated.WrItemList = new ItemCostData { ItemList = { Pile(WishfulResin, 1) } };
(relicRetcode, relics) = await inventory.ComposeRelic(designated);
Check("designated sub affixes paid with Wishful Resin are kept", relicRetcode == Retcode.RetSucc && relics.Count == 1 &&
    relics[0].SubAffixes.Any(sub => sub.Id == 2) && relics[0].SubAffixes.Any(sub => sub.Id == 3) &&
    Owned(WishfulResin) == 9);

// --- Item use ----------------------------------------------------------------------------------------------------
SetBalance(0, 0);
var (useRetcode, rewards) = await inventory.UseItem(GiftPack, 1);
Check("using an unowned item grants nothing", useRetcode == Retcode.RetItemNotEnough && rewards == null &&
                                              Owned(RewardMaterial) == 0);
SetBalance(0, 0, (GiftPack, 2));
(useRetcode, _) = await inventory.UseItem(GiftPack, 3);
Check("using more than owned grants nothing", useRetcode == Retcode.RetItemNotEnough && Owned(RewardMaterial) == 0 &&
                                              Owned(GiftPack) == 2);
(useRetcode, _) = await inventory.UseItem(GiftPack, -1);
Check("a negative use count grants nothing", useRetcode == Retcode.RetItemNotEnough && Owned(RewardMaterial) == 0);
(useRetcode, rewards) = await inventory.UseItem(GiftPack, 1);
Check("using an owned item consumes it and grants its reward", useRetcode == Retcode.RetSucc &&
                                                                Owned(GiftPack) == 1 && Owned(RewardMaterial) == 5);
SetBalance(0, 0, (GiftPack, 5));
(useRetcode, rewards) = await inventory.UseItem(GiftPack, 4);
Check("using several items at once grants the reward of each", useRetcode == Retcode.RetSucc && Owned(GiftPack) == 1 &&
    Owned(RewardMaterial) == 20 && rewards?.Sum(item => item.Count) == 20);
// The packs of shop 900 open on purchase, up to eight in one request.
GameData.ItemUseDataData[GiftPack].IsAutoUse = true;
goods.ItemID = GiftPack;
SetBalance(1000, 0);
(retcode, bought) = await player.ShopManager.BuyItem(Shop, MaterialGoods, 5);
Check("several packs bought at once are all opened", retcode == Retcode.RetSucc && player.Data.Hcoin == 200 &&
    Owned(GiftPack) == 0 && Owned(RewardMaterial) == 25 && bought.Sum(item => item.Count) == 25);
goods.ItemID = Output;
GameData.ItemUseDataData[GiftPack].IsAutoUse = false;

// Mission completion through ConsumeMissionItem must validate the sub before debiting materials.
{
    var mission = new MissionManager(player);
    mission.Data.EnableMissionOverride = true;
    typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.MissionManager))!.SetValue(player, mission);
    const int mainId = 990001, subId = 990002;
    var info = new MissionInfo { MainMissionID = mainId };
    var sub = new SubMissionInfo
    {
        ID = subId,
        MainMissionID = mainId,
        ParamItemList = [new MaterialItem { ItemID = Material, ItemNum = 1 }]
    };
    info.SubMissionList.Add(sub);
    var main = new MainMissionExcel { MainMissionID = mainId };
    typeof(MainMissionExcel).GetProperty(nameof(MainMissionExcel.MissionInfo))!.SetValue(main, info);
    main.SubMissionIds = [subId];
    GameData.MainMissionData[mainId] = main;
    GameData.SubMissionInfoData[subId] = new SubMissionData(subId)
    {
        MainMissionId = mainId,
        SubMissionInfo = sub,
        MainMissionInfo = info
    };

    await inventory.AddItem(Material, 2, notify: false);
    var transport = new CaptureTransport();
    var conversation = new KcpConversation(new IPEndPoint(IPAddress.Loopback, 1), transport,
        new KcpConversationOptions());
    var connection = new ProbeConnection(conversation) { Player = player };
    var handler = new HandlerFinishCosumeItemMissionCsReq();
    var request = new FinishCosumeItemMissionCsReq { SubMissionId = subId };
    await handler.OnHandle(connection, [], request.ToByteArray());
    Check("a consume request for a sub that is not running does not debit items", Owned(Material) == 2);
    Check("the sub is not completed by an invalid consume request",
        player.MissionManager!.GetSubMissionStatus(subId) != MissionPhaseEnum.Finish);
    conversation.Dispose();
}

// --- Farming run Trailblaze EXP ----------------------------------------------------------------------------------------
{
    Item(22, ItemMainTypeEnum.Virtual);
    GameData.CocoonConfigData[777701] = new CocoonConfigExcel { ID = 7777, MappingInfoID = 7777 };
    new MappingInfoExcel { ID = 7777, WorldLevel = 1, DisplayItemList = [new MappingInfoItem(22, 200)] }.Loaded();
    new MappingInfoExcel { ID = 7777, WorldLevel = 6 }.Loaded();
    Check("run Trailblaze EXP comes from MappingInfo, borrowing another row of an empty world level",
        InventoryManager.ClearExp(7777, 1) == 200 && InventoryManager.ClearExp(7777, 6) == 200 &&
        InventoryManager.ClearExp(7778, 1) == 0);
    var expBefore = player.Data.Exp;
    var drops = await inventory.HandleMappingInfo(7777, 1);
    Check("a run credits that EXP once", player.Data.Exp - expBefore == 200 &&
        drops.Count == 1 && drops[0] is { ItemId: 22, Count: 200 });

    // World levels 0, 1, 4 and 6 list nothing; the others pay as many materials as their level.
    GameData.CocoonConfigData[777801] = new CocoonConfigExcel { ID = 7778, MappingInfoID = 7778 };
    for (var level = 0; level <= 6; level++)
        new MappingInfoExcel
        {
            ID = 7778, WorldLevel = level,
            DisplayItemList = level is 2 or 3 or 5
                ? [new MappingInfoItem(22, 150), new MappingInfoItem(RewardMaterial, level)]
                : []
        }.Loaded();
    foreach (var (level, source) in new[] { (0, 2), (1, 2), (2, 2), (3, 3), (4, 3), (5, 5), (6, 5) })
    {
        SetBalance(0, 0);
        expBefore = player.Data.Exp;
        drops = await inventory.HandleMappingInfo(7778, level);
        Check($"a run at world level {level} pays the drops of level {source} once",
            Owned(RewardMaterial) == source && player.Data.Exp - expBefore == 150 && drops.Count == 2 &&
            drops.Single(item => item.ItemId == RewardMaterial).Count == source);
    }

    Check("a stage without drops at any world level has no row to borrow",
        InventoryManager.DropRow(7777, 6) is { WorldLevel: 6 } && InventoryManager.DropRow(7779, 6) == null);
}

// --- World shop reputation ---------------------------------------------------------------------------------------------
{
    const int CityShop = 401, Reputation = 900050, CityReward = 900051;
    Item(Reputation, ItemMainTypeEnum.Material);
    Item(CityReward, ItemMainTypeEnum.Material);
    GameData.RewardDataData[CityReward] = new RewardDataExcel { RewardID = CityReward, ItemID_1 = CityReward, Count_1 = 5 };
    new CityShopConfigExcel
        { ShopID = CityShop, RewardListGroupID = 401, ItemID = Reputation, MaxLevel = 3 }.Loaded();
    new CityShopRewardListExcel { GroupID = 401, Level = 1, TotalItem = 10 }.Loaded();
    new CityShopRewardListExcel { GroupID = 401, Level = 2, TotalItem = 90, RewardID = CityReward }.Loaded();
    new CityShopRewardListExcel { GroupID = 401, Level = 3, TotalItem = 90, RewardID = CityReward }.Loaded();
    GameData.ShopConfigData[CityShop] = new ShopConfigExcel
        { ShopID = CityShop, ShopType = 401, Goods = [new ShopGoodsConfigExcel { GoodsID = 1, ItemID = Material }] };
    typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.PlayerUnlockData))!.SetValue(player,
        DatabaseHelper.Instance!.GetInstanceOrCreateNew<PlayerUnlockData>(player.Uid));
    var shops = player.ShopManager!;
    March7thHoney.Proto.Shop Listed() => GetShopListScRsp.Parser.ParseFrom(new PacketGetShopListScRsp(401, player).Data).ShopList[0];

    SetBalance(0, 0, (Reputation, 9));
    var city = GameData.CityShopConfigData[CityShop];
    Check("level 1 cannot claim the level 2 reward", shops.GetCityLevel(city) == (1, 9) &&
        (await shops.TakeCityReward(CityShop, 2)).retcode == Retcode.RetCityLevelNotMeet);
    Check("a level without a reward cannot be claimed",
        (await shops.TakeCityReward(CityShop, 1)).retcode == Retcode.RetFail);
    SetBalance(0, 0, (Reputation, 100));
    var taken = await shops.TakeCityReward(CityShop, 3);
    Check("reaching a level pays its reward", shops.GetCityLevel(city) == (3, 10) &&
        taken.retcode == Retcode.RetSucc && Owned(CityReward) == 5 && shops.GetCityTaken(CityShop) == 8);
    Check("a level reward is paid once",
        (await shops.TakeCityReward(CityShop, 3)).retcode == Retcode.RetCityLevelRewardTaken &&
        Owned(CityReward) == 5);
    Check("the shop list carries level, EXP and the claimed levels",
        Listed() is { CityLevel: 3, CityExp: 10, CityTakenLevelReward: 8 });

    // A database from before these rewards has rows but no such column.
    using var db = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}");
    db.Open();
    using (var drop = db.CreateCommand())
    {
        drop.CommandText = "alter table UnlockData drop column CityShopTaken";
        drop.ExecuteNonQuery();
    }

    var store = EntityStores.Map[typeof(PlayerUnlockData)];
    store.EnsureTable(db);
    var older = store.LoadAll(db).OfType<PlayerUnlockData>().Single(row => row.Uid == player.Uid);
    Check("an unlock row from before the reward column loads with nothing claimed and can be saved",
        older.CityShopTaken.Count == 0 && older.HeadIcons.SequenceEqual(player.PlayerUnlockData!.HeadIcons));
    older.CityShopTaken[CityShop] = 8;
    store.Update(db, older);
    Check("the added column keeps a claim", store.LoadAll(db).OfType<PlayerUnlockData>()
        .Single(row => row.Uid == player.Uid).CityShopTaken.GetValueOrDefault(CityShop) == 8);
}

// --- Stagnant Shadow lookup --------------------------------------------------------------------------------------------
{
    // 4.8.0 FarmElementConfig: shadows 1129 and 1903 share stages 1012290-1012296, and 1903 is the later row.
    foreach (var id in new[] { 1129, 1903 })
        for (var level = 0; level <= 6; level++)
            new FarmElementConfigExcel
                { ID = id, MappingInfoID = id, WorldLevel = level, StaminaCost = 30, StageID = 1012290 + level }.Loaded();
    bool Found(int id, int level) => FarmElementConfigExcel.Find(id, level) is { StageID: var stage } row &&
        row.MappingInfoID == id && stage == 1012290 + level;
    Check("shadows that share their stages are found by ID and world level",
        Enumerable.Range(0, 7).All(level => Found(1129, level) && Found(1903, level)));
    Check("a stage number, an unknown shadow or an unknown world level finds nothing",
        FarmElementConfigExcel.Find(1012290, 0) == null && FarmElementConfigExcel.Find(1130, 0) == null &&
        FarmElementConfigExcel.Find(1129, 7) == null && FarmElementConfigExcel.Find(1128, 10) == null);

    // ResourceCache registers the formatters a snapshot needs.
    System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(ResourceCache).TypeHandle);
    GameDataSnapshot Cached() => MemoryPackSerializer.Deserialize<GameDataSnapshot>(
        MemoryPackSerializer.Serialize(GameData.CreateSnapshot()))!;
    var older = Cached();
    GameData.ApplySnapshot(Cached());
    Check("the resource cache keeps both shadows", Found(1129, 6) && Found(1903, 6));
    older.ActivityRuntimeData!.FarmElementByIdData = null;
    GameData.ApplySnapshot(older);
    Check("a cache without the index still finds every shadow of the stage table",
        Enumerable.Range(0, 7).All(level => Found(1903, level)) && FarmElementConfigExcel.Find(1129, 0) == null);
}

// --- Operation Briefing (III): AnyEquipmentPromoteCnt Light Cone ascension quest gate --------------------------------
{
    ServerUtils.InitializeHandlers();
    var quests = new QuestManager(player);
    typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.QuestManager))!.SetValue(player, quests);
    var mission = player.MissionManager!;

    // 4.8.0 QuestData / FinishWay: 1001725 is AnyEquipmentPromoteCnt NoPara.
    GameData.QuestDataData[1001725] = new QuestDataExcel
        { QuestID = 1001725, FinishWayID = 1001725, UnlockType = QuestUnlockTypeEnum.AutoUnlock };
    GameData.FinishWayData[1001725] = new FinishWayExcel
    {
        ID = 1001725, FinishType = MissionFinishTypeEnum.AnyEquipmentPromoteCnt,
        ParamType = QuestParaTypeEnum.NoPara, Progress = 1
    };
    // A second FinishWay with a larger target checks that the state-based count never inflates on repeated calls.
    GameData.QuestDataData[9901725] = new QuestDataExcel
        { QuestID = 9901725, FinishWayID = 9901725, UnlockType = QuestUnlockTypeEnum.AutoUnlock };
    GameData.FinishWayData[9901725] = new FinishWayExcel
    {
        ID = 9901725, FinishType = MissionFinishTypeEnum.AnyEquipmentPromoteCnt,
        ParamType = QuestParaTypeEnum.NoPara, Progress = 4
    };

    const int Cone = 910002, ExpMaterial = 900006;
    Item(Cone, ItemMainTypeEnum.Equipment);
    Item(ExpMaterial, ItemMainTypeEnum.Material);
    new EquipmentConfigExcel { EquipmentID = Cone, ExpType = 1, MaxPromotion = 3, MaxRank = 1 }.Loaded();
    for (var promotion = 0; promotion < 3; promotion++)
        new EquipmentPromotionConfigExcel
        {
            EquipmentID = Cone, Promotion = promotion, MaxLevel = 20 + 10 * promotion, WorldLevelRequire = 0,
            PromotionCostList = [new EquipmentPromotionConfigExcel.ItemParam { ItemID = Material, ItemNum = promotion + 2 }]
        }.Loaded();
    new EquipmentExpItemConfigExcel { ItemID = ExpMaterial, ExpProvide = 1000 }.Loaded();
    for (var level = 1; level < 80; level++)
        new EquipmentExpTypeExcel { ExpType = 1, Level = level, Exp = 1000 }.Loaded();
    player.Data.WorldLevel = 6;
    inventory.Data.EquipmentItems.Clear();
    var cone = new ItemData { UniqueId = 201, ItemId = Cone, Count = 1, Level = 20, Promotion = 0 };
    inventory.Data.EquipmentItems.Add(cone);

    SetBalance(0, 100000, (Material, 10), (ExpMaterial, 10));
    Check("a failed promotion does not advance the Light Cone ascension quest",
        !await inventory.PromoteEquipment(999) && quests.GetQuestStatus(1001725) == QuestStatus.QuestDoing &&
        quests.GetQuestProgress(1001725) == 0 && quests.WaitToSync.Count == 0);
    Check("normal PromoteEquipment completes the first ascension quest",
        await inventory.PromoteEquipment(cone.UniqueId) && cone.Promotion == 1 &&
        quests.GetQuestStatus(1001725) == QuestStatus.QuestFinish &&
        quests.GetQuestProgress(1001725) >= 1 && quests.WaitToSync.Count == 0);

    // Reset the quest to check the quick-up promotion path and idempotence independently.
    quests.ResetQuestState(1001725, QuestStatus.QuestDoing);
    SetBalance(0, 100000, (Material, 10), (ExpMaterial, 10));
    var quickPromote = new EquipmentQuickUpCsReq
    {
        EquipmentUniqueId = (uint)cone.UniqueId, IGOOJKMPMDC = 30, KLMIBJIKIBB = 2,
        BOBOKJBAMNB = new ItemCostData { ItemList = { Pile(ExpMaterial, 10) } },
        IDGEEENIMMK = new ItemCostData { ItemList = { Pile(Material, 3) } }
    };
    var (quickRetcode, _) = await inventory.QuickLevelUpEquipment(quickPromote);
    Check("EquipmentQuickUp promotion completes the Light Cone ascension quest",
        quickRetcode == Retcode.RetSucc && cone.Promotion == 2 &&
        quests.GetQuestStatus(1001725) == QuestStatus.QuestFinish &&
        quests.GetQuestProgress(1001725) >= 1 && quests.WaitToSync.Count == 0);

    // Promotion is a state-based sum, so repeated or login-wide updates cannot double-count it.
    await mission.HandleFinishType(MissionFinishTypeEnum.AnyEquipmentPromoteCnt);
    await mission.HandleFinishType(MissionFinishTypeEnum.AnyEquipmentPromoteCnt);
    Check("repeated AnyEquipmentPromoteCnt updates report the current total without inflating progress",
        quests.GetQuestProgress(9901725) == cone.Promotion &&
        quests.GetQuestStatus(9901725) == QuestStatus.QuestDoing);
}

Console.WriteLine($"Inventory regression checks: {checks}, failures: {failures.Count}");
foreach (var failure in failures) Console.WriteLine($"  FAIL {failure}");
try { Directory.Delete(scratch, true); } catch (IOException) { }
return failures.Count == 0 ? 0 : 1;

sealed class CaptureTransport : IKcpTransport
{
    public ValueTask SendPacketAsync(Memory<byte> packet, IPEndPoint remoteEndpoint,
        CancellationToken cancellationToken) => ValueTask.CompletedTask;
}

sealed class ProbeConnection(KcpConversation conversation) : Connection(conversation,
    new IPEndPoint(IPAddress.Loopback, 1))
{
    public override void Start()
    {
    }
}
