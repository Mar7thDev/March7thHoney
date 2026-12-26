using March7thHoney.Data;
using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.Database;
using March7thHoney.Database.Player;
using March7thHoney.Internationalization;
using March7thHoney.Util;

// Resource-free regression for ReAcceptMainMission state reset. Re-accept restarts a mission run, so the
// per-submission progress counter must be cleared just as RemoveMainMission and the tutorial replay do.

var repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
var scratch = Path.Combine(Path.GetTempPath(), "m7h-reaccept-regression-" + Guid.NewGuid().ToString("N"));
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
config.ServerOption.EnableMission = false;
config.ServerOption.WelcomeMail.Enabled = false;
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

void Register(int mainId, int subId)
{
    var info = new MissionInfo { MainMissionID = mainId };
    info.StartSubMissionList.Add(subId);
    info.FinishSubMissionList.Add(subId);
    info.SubMissionList.Add(new SubMissionInfo { ID = subId, MainMissionID = mainId, FinishType = MissionFinishTypeEnum.Talk });
    var main = new MainMissionExcel { MainMissionID = mainId };
    typeof(MainMissionExcel).GetProperty(nameof(MainMissionExcel.MissionInfo))!.SetValue(main, info);
    main.SubMissionIds = [subId];
    GameData.MainMissionData[mainId] = main;
    GameData.SubMissionInfoData[subId] = new SubMissionData(subId)
    {
        MainMissionId = mainId,
        MainMissionInfo = info,
        SubMissionInfo = info.SubMissionList[0]
    };
}

const int mainId = 990001, subId = 990002, otherSub = 990009;
Register(mainId, subId);
Register(990003, otherSub);

var player = new PlayerInstance(new PlayerData { Uid = 910001 }) { Uid = 910001 };
var mission = new MissionManager(player);
mission.Data.EnableMissionOverride = true;
typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.MissionManager))!.SetValue(player, mission);
typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.QuestManager))!.SetValue(player,
    new March7thHoney.GameServer.Game.Quest.QuestManager(player));
typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.RaidManager))!.SetValue(player,
    new March7thHoney.GameServer.Game.Raid.RaidManager(player));

mission.Data.SetMainMissionStatus(mainId, MissionPhaseEnum.Accept);
mission.Data.SetSubMissionStatus(subId, MissionPhaseEnum.Accept);
mission.Data.SubMissionProgressDict[subId] = 3;
mission.Data.SubMissionProgressDict[otherSub] = 5;

await mission.ReAcceptMainMission(mainId, sendPacket: false);
Check("ReAccept resets the main and its submissions",
    mission.GetMainMissionStatus(mainId) == MissionPhaseEnum.Accept &&
    mission.GetSubMissionStatus(subId) == MissionPhaseEnum.Accept);
Check("ReAccept clears the restarted submission's progress",
    mission.Data.SubMissionProgressDict.GetValueOrDefault(subId) == 0);
Check("ReAccept leaves another mission's progress untouched",
    mission.Data.SubMissionProgressDict.GetValueOrDefault(otherSub) == 5);

// delSubMission: a finished sub stays finished, and a cancelled sub does not hold the main's finish gate open.
{
    const int branchMain = 990010, keptSub = 990011, deletedSub = 990012, doneSub = 990013;
    var info = new MissionInfo { MainMissionID = branchMain };
    var main = new MainMissionExcel { MainMissionID = branchMain };
    typeof(MainMissionExcel).GetProperty(nameof(MainMissionExcel.MissionInfo))!.SetValue(main, info);
    main.SubMissionIds = [keptSub, deletedSub, doneSub];
    GameData.MainMissionData[branchMain] = main;
    foreach (var id in main.SubMissionIds)
    {
        var sub = new SubMissionInfo { ID = id, MainMissionID = branchMain, FinishType = MissionFinishTypeEnum.Talk };
        info.SubMissionList.Add(sub);
        info.FinishSubMissionList.Add(id);
        GameData.SubMissionInfoData[id] = new SubMissionData(id)
        {
            MainMissionId = branchMain,
            MainMissionInfo = info,
            SubMissionInfo = sub
        };
    }

    // Finishing the main mission pays its reward through the inventory.
    typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.InventoryManager))!.SetValue(player,
        new March7thHoney.GameServer.Game.Inventory.InventoryManager(player));
    mission.Data.SetMainMissionStatus(branchMain, MissionPhaseEnum.Accept);
    mission.Data.SetSubMissionStatus(keptSub, MissionPhaseEnum.Accept);
    mission.Data.SetSubMissionStatus(deletedSub, MissionPhaseEnum.Accept);
    mission.Data.SetSubMissionStatus(doneSub, MissionPhaseEnum.Finish);

    await mission.DeleteSubMission(doneSub);
    Check("Deleting a finished submission leaves it finished",
        mission.GetSubMissionStatus(doneSub) == MissionPhaseEnum.Finish &&
        mission.Data.FinishedSubMissionIds.Contains(doneSub) &&
        !mission.Data.CancelledSubMissionIds.Contains(doneSub));
    await mission.DeleteSubMission(deletedSub);
    Check("Deleting a running submission cancels it",
        mission.GetSubMissionStatus(deletedSub) == MissionPhaseEnum.Cancel);
    await mission.DeleteSubMission(990019);
    Check("Deleting a submission that was never accepted is a no-op",
        mission.GetSubMissionStatus(990019) == MissionPhaseEnum.None);
    await mission.FinishSubMission(keptSub);
    Check("A cancelled submission in the finish gate does not block the main mission",
        mission.GetSubMissionStatus(keptSub) == MissionPhaseEnum.Finish &&
        mission.GetMainMissionStatus(branchMain) == MissionPhaseEnum.Finish);
}

// A campaign can wait for several perform messages, leave a branch until the next reset,
// then offer a follow-up quest without requiring a reconnect.
{
    March7thHoney.GameServer.Server.ServerUtils.InitializeHandlers();
    var messages = new March7thHoney.GameServer.Game.Message.MessageManager(player);
    typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.MessageManager))?.SetValue(player, messages);
    config.ServerOption.EnableQuest = true;
    const int story = 911000, chat = 911001, wait = 911002, sequel = 911010, intro = 911011;
    var parent = new MainMissionExcel { MainMissionID = story };
    parent.SetMissionInfo(new MissionInfo
    {
        MainMissionID = story, StartSubMissionList = [chat], FinishSubMissionList = [wait],
        SubMissionList =
        [
            new SubMissionInfo { ID = chat, MainMissionID = story, FinishType = MissionFinishTypeEnum.MultiMessagePerformSectionFinish,
                ParamIntList = [301, 302, 303], Progress = 3 },
            new SubMissionInfo { ID = wait, MainMissionID = story, TakeType = SubMissionTakeTypeEnum.AnySequence,
                TakeParamIntList = [chat], FinishType = MissionFinishTypeEnum.WaitDays, ParamInt1 = 1, Progress = 1 }
        ]
    });
    GameData.MainMissionData[story] = parent;
    Register(sequel, intro);
    GameData.MainMissionData[sequel].TakeParam = [new MissionParam { Type = MissionTakeTypeEnum.SequenceNextDay, Value = story }];
    foreach (var section in new[] { 301, 302, 303, 304 })
        GameData.MessageSectionConfigData[section] = new MessageSectionConfigExcel { ID = section, IsPerformMessage = true };
    GameData.QuestDataData[911099] = new QuestDataExcel
    {
        QuestID = 911099, UnlockType = March7thHoney.Enums.Quest.QuestUnlockTypeEnum.FinishMission,
        UnlockParamList = [story], FinishWayID = 911099
    };
    GameData.FinishWayData[911099] = new FinishWayExcel
    {
        ID = 911099, FinishType = MissionFinishTypeEnum.FinishMission, ParamIntList = [story], Progress = 1
    };

    player.Data.FakeTimeDate = 20261231;
    await mission.AcceptMainMission(story);
    await messages.FinishPerformSection(302);
    await messages.FinishPerformSection(304);
    await messages.FinishPerformSection(302);
    Check("a repeated or unrelated performance cannot complete a multi-message objective",
        mission.GetMissionProgress(chat) == 1 && mission.GetSubMissionStatus(wait) == MissionPhaseEnum.None);
    await messages.FinishPerformSection(303);
    await messages.FinishPerformSection(301);
    Check("all required conversations continue the story into a timed wait",
        mission.GetSubMissionStatus(chat) == MissionPhaseEnum.Finish && mission.GetSubMissionStatus(wait) == MissionPhaseEnum.Accept);
    await mission.HandleFinishType(MissionFinishTypeEnum.WaitDays);
    Check("the same daily window cannot advance the wait", mission.GetMainMissionStatus(story) == MissionPhaseEnum.Accept);
    player.Data.FakeTimeDate = 20270101;
    await mission.HandleFinishType(MissionFinishTypeEnum.WaitDays);
    Check("a later reset completes the wait and refreshes the linked quest immediately",
        mission.GetMainMissionStatus(story) == MissionPhaseEnum.Finish &&
        player.QuestManager?.GetQuestStatus(911099) == March7thHoney.Proto.QuestStatus.QuestFinish);
    Check("the sequel stays closed on its predecessor's completion day",
        mission.GetMainMissionStatus(sequel) == MissionPhaseEnum.None);
    player.Data.FakeTimeDate = 20270102;
    await mission.AcceptMainMissionByCondition();
    Check("SequenceNextDay grants the sequel after the next reset", mission.GetSubMissionStatus(intro) == MissionPhaseEnum.Accept);
}

// Sword Training uses the same list of endings with increasing progress requirements.
{
    const int root = 912000, gate = 912001;
    Register(root, gate);
    var step = GameData.SubMissionInfoData[gate].SubMissionInfo ?? throw new InvalidOperationException();
    step.FinishType = MissionFinishTypeEnum.FinishMission;
    step.ParamIntList = [912010, 912020, 912030];
    step.Progress = 2;
    mission.Data.SetMainMissionStatus(912010, MissionPhaseEnum.Finish);
    await mission.AcceptMainMission(root);
    Check("a partial set of endings shows the actual count without closing the gate",
        mission.GetSubMissionStatus(gate) == MissionPhaseEnum.Accept && mission.GetMissionProgress(gate) == 1);
    mission.Data.SetMainMissionStatus(912030, MissionPhaseEnum.Finish);
    await mission.HandleFinishType(MissionFinishTypeEnum.FinishMission);
    Check("any two distinct endings satisfy a two-of-three gate", mission.GetMainMissionStatus(root) == MissionPhaseEnum.Finish);
}

// Activity objectives open their milestones during play, including on the request that finishes a chain.
{
    var quests = player.QuestManager ?? throw new InvalidOperationException();
    void Quest(int id, MissionFinishTypeEnum type, int goal, params int[] ids)
    {
        GameData.QuestDataData[id] = new QuestDataExcel
        {
            QuestID = id, FinishWayID = id, UnlockType = March7thHoney.Enums.Quest.QuestUnlockTypeEnum.AutoUnlock
        };
        GameData.FinishWayData[id] = new FinishWayExcel
        {
            ID = id, FinishType = type, Progress = goal, ParamIntList = [.. ids]
        };
    }
    Quest(913001, MissionFinishTypeEnum.FinishQuestByClient, 1);
    Quest(913002, MissionFinishTypeEnum.FinishQuestByClient, 1);
    Quest(913003, MissionFinishTypeEnum.FinishQuest, 2, 913001, 913002);
    Quest(913004, MissionFinishTypeEnum.FinishQuest, 1, 913003);
    Quest(913005, MissionFinishTypeEnum.FinishQuestListAndTakeReward, 2, 913001, 913002);
    await quests.FinishQuestByClient(913001);
    await quests.FinishQuestByClient(913001);
    Check("an event updates the aggregate once and a duplicate adds nothing",
        quests.GetQuestProgress(913003) == 1 && quests.GetQuestProgress(913005) == 0);
    await quests.FinishQuest(913002);
    Check("the event and its nested milestone settle without waiting for a heartbeat",
        quests.GetQuestStatus(913004) == March7thHoney.Proto.QuestStatus.QuestFinish);
    await quests.TakeQuestReward(913001);
    await quests.TakeQuestReward(913001);
    Check("a claim milestone requires an actual claim", quests.GetQuestProgress(913005) == 1);
    await quests.TakeQuestOptionalReward(913002, 0);
    Check("normal and optional claims feed the same total",
        quests.GetQuestStatus(913005) == March7thHoney.Proto.QuestStatus.QuestFinish);
}

Console.WriteLine($"Reaccept regression checks: {checks}, failures: {failures.Count}");
try { Directory.Delete(scratch, true); } catch (IOException) { }
return failures.Count == 0 ? 0 : 1;
