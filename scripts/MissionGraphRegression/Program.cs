using March7thHoney.Configuration;
using March7thHoney.Data;
using March7thHoney.Data.Config;
using March7thHoney.Data.Config.Scene;
using March7thHoney.Data.Config.Task;
using March7thHoney.Data.Excel;
using March7thHoney.Database;
using March7thHoney.Database.Player;
using March7thHoney.Enums.Mission;
using March7thHoney.Enums.Scene;
using March7thHoney.Enums.Task;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.GameServer.Game.Mission.FinishType.Handler;
using March7thHoney.GameServer.Game.Quest;
using March7thHoney.GameServer.Game.LevelTasks;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Scene;
using March7thHoney.GameServer.Game.Scene.Entity;
using March7thHoney.Internationalization;
using March7thHoney.Util;
using MissionStatus = March7thHoney.Proto.MissionStatus;
using MissionSync = March7thHoney.Proto.MissionSync;

var repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
var scratch = Path.Combine(Path.GetTempPath(), "m7h-missiongraph-regression-" + Guid.NewGuid().ToString("N"));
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

// Resource-free regression for mission level graphs that change prop state.
// The graph objects and the scene entity are built directly; no private resources, network or client are used.

var failures = new List<string>();
var checks = 0;
void Check(string name, bool pass)
{
    checks++;
    Console.WriteLine($"{(pass ? "PASS" : "FAIL")} {name}");
    if (!pass) failures.Add(name);
}

// The official 4.8 server only lists a step for the client to reset when its main starts there.
var openingSync = new MissionSync();
MissionSyncBuilder.NoteAcceptedSub(openingSync, 200010601, opensMain: true);
Check("a main that starts lists its opening step for the client to reset",
    openingSync.LEBFLAKCJCM.SequenceEqual(new[] { 200010601u }) &&
    openingSync.MissionList.Single().Status == MissionStatus.MissionDoing);
var followingSync = new MissionSync();
MissionSyncBuilder.NoteAcceptedSub(followingSync, 200010603);
Check("a step that follows another opens without being reset in the client",
    followingSync.LEBFLAKCJCM.Count == 0 &&
    followingSync.MissionList.Single().Status == MissionStatus.MissionDoing);

static DynamicFloat Constant(int value) => new()
{
    FixedValue = new FixedValueInfo<int> { Value = value }
};

var player = new PlayerInstance(new PlayerData { Uid = 910001 }) { Uid = 910001 };
var plane = new MazePlaneExcel { PlaneID = 998, StartFloorID = 9981 };
var scene = new SceneInstance(player, plane, 9981, 1);
typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.SceneInstance))!.SetValue(player, scene);

var group = new GroupInfo { Id = 51, SaveType = SaveTypeEnum.Reset };
var propInfo = new PropInfo { ID = 300005, PropID = 300005 };
var excel = new MazePropExcel { ID = 300005 };
var prop = new EntityProp(scene, excel, group, propInfo)
{
    GroupId = 51,
    InstId = 300005,
    State = PropStateEnum.Closed
};
scene.Entities[1] = prop;

var task = new PropStateExecute
{
    Type = "RPG.GameCore.PropStateExecute",
    State = PropStateEnum.Open,
    TargetType = new TargetFetchAdvPropEx
    {
        Type = "RPG.GameCore.TargetFetchAdvPropEx",
        FetchType = TargetFetchAdvPropFetchTypeEnum.SinglePropByPropID,
        SinglePropID = new FetchAdvPropData
        {
            GroupID = Constant(51),
            ID = Constant(300005)
        }
    }
};

var levelTask = new LevelTask(player);
await levelTask.PropStateExecute(task, new March7thHoney.Data.Excel.SubMissionData(0));
Check("PropStateExecute applies the requested state to the resolved prop", prop.State == PropStateEnum.Open);

prop.State = PropStateEnum.Closed;
var missing = new PropStateExecute
{
    Type = "RPG.GameCore.PropStateExecute",
    State = PropStateEnum.Open,
    TargetType = new TargetFetchAdvPropEx
    {
        Type = "RPG.GameCore.TargetFetchAdvPropEx",
        FetchType = TargetFetchAdvPropFetchTypeEnum.SinglePropByPropID,
        SinglePropID = new FetchAdvPropData
        {
            GroupID = Constant(51),
            ID = Constant(999999)
        }
    }
};
await levelTask.PropStateExecute(missing, new March7thHoney.Data.Excel.SubMissionData(0));
Check("an unknown prop leaves the state unchanged", prop.State == PropStateEnum.Closed);

// A PropSetupUITrigger's ButtonCallback is the player's press. The server dispatches it early, at mission
// accept, so a PropStateExecute inside it must leave the prop for the real interaction.
prop.State = PropStateEnum.Closed;
var uiTrigger = new PropSetupUITrigger
{
    Type = "RPG.GameCore.PropSetupUITrigger",
    ButtonCallback = [task]
};
levelTask.TriggerInitAct(new LevelInitSequeceConfigInfo { TaskList = [uiTrigger] },
    new March7thHoney.Data.Excel.SubMissionData(0));
Check("a ButtonCallback PropStateExecute dispatched at accept leaves the prop state unchanged",
    prop.State == PropStateEnum.Closed);

levelTask.TriggerInitAct(new LevelInitSequeceConfigInfo { TaskList = [task] },
    new March7thHoney.Data.Excel.SubMissionData(0));
Check("a PropStateExecute in the graph's own task list still applies after a button dispatch",
    prop.State == PropStateEnum.Open);

// Express Renovation Escapade (4020800): TrainCakeCatchOpenBoxCsReq / SearchCsReq raise the CakeCatch finish
// types so sub 402080008 hands off to talk 402080006, which in turn starts 402080009.
MissionManager.FinishTypeHandlers[MissionFinishTypeEnum.CakeCatchOpenBox] = new MissionHandlerCakeCatchOpenBox();
MissionManager.FinishTypeHandlers[MissionFinishTypeEnum.CakeCatchSearchCake] = new MissionHandlerCakeCatchSearchCake();
SubMissionInfo CakeSub(int id, MissionFinishTypeEnum type, string talkStr = "", int dependsOn = 0) => new()
{
    ID = id,
    MainMissionID = 4020800,
    FinishType = type,
    ParamStr1 = talkStr,
    TakeType = dependsOn == 0 ? SubMissionTakeTypeEnum.Auto : SubMissionTakeTypeEnum.AnySequence,
    TakeParamIntList = dependsOn == 0 ? [] : [dependsOn],
    Progress = 1
};
var cakeSubs = new[]
{
    CakeSub(402080008, MissionFinishTypeEnum.CakeCatchOpenBox, dependsOn: 402080005),
    CakeSub(402080006, MissionFinishTypeEnum.Talk, "Mission_402080006", 402080008),
    CakeSub(402080009, MissionFinishTypeEnum.CakeCatchSearchCake, dependsOn: 402080006),
    CakeSub(402080012, MissionFinishTypeEnum.Talk, "Mission_402080012", 402080009)
};
var cakeMainInfo = new MissionInfo
{
    MainMissionID = 4020800,
    StartSubMissionList = [402080008],
    FinishSubMissionList = [402080012]
};
foreach (var info in cakeSubs) cakeMainInfo.SubMissionList.Add(info);
var cakeMain = new MainMissionExcel { MainMissionID = 4020800 };
cakeMain.SetMissionInfo(cakeMainInfo);
cakeMain.SubMissionIds = cakeSubs.Select(x => x.ID).ToList();
GameData.MainMissionData[4020800] = cakeMain;
foreach (var info in cakeSubs)
    GameData.SubMissionInfoData[info.ID] = new SubMissionData(info.ID)
        { MainMissionId = 4020800, SubMissionInfo = info };
var cakeMission = new MissionManager(player);
cakeMission.Data.EnableMissionOverride = true;
typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.MissionManager))!.SetValue(player, cakeMission);
typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.TaskManager))!.SetValue(player, new TaskManager(player));
typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.QuestManager))!.SetValue(player, new QuestManager(player));
cakeMission.Data.SetMainMissionStatus(4020800, MissionPhaseEnum.Accept);
await cakeMission.AcceptSubMission(402080008, false);
Check("CakeCatchOpenBox sub 402080008 is running before the box is opened",
    cakeMission.GetSubMissionStatus(402080008) == MissionPhaseEnum.Accept);
await cakeMission.TriggerCountEvent(MissionFinishTypeEnum.CakeCatchOpenBox);
Check("opening the box finishes 402080008 and starts talk 402080006",
    cakeMission.GetSubMissionStatus(402080008) == MissionPhaseEnum.Finish &&
    cakeMission.GetSubMissionStatus(402080006) == MissionPhaseEnum.Accept);
await cakeMission.HandleTalkStr("Mission_402080006");
Check("finishing talk 402080006 starts CakeCatchSearchCake sub 402080009",
    cakeMission.GetSubMissionStatus(402080009) == MissionPhaseEnum.Accept);
await cakeMission.TriggerCountEvent(MissionFinishTypeEnum.CakeCatchSearchCake);
Check("searching the cake finishes 402080009 and starts 402080012",
    cakeMission.GetSubMissionStatus(402080009) == MissionPhaseEnum.Finish &&
    cakeMission.GetSubMissionStatus(402080012) == MissionPhaseEnum.Accept);

Console.WriteLine($"Mission graph regression checks: {checks}, failures: {failures.Count}");
return failures.Count == 0 ? 0 : 1;
