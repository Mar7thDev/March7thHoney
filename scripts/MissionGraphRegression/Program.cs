using March7thHoney.Data;
using March7thHoney.Data.Config;
using March7thHoney.Data.Config.Scene;
using March7thHoney.Data.Config.Task;
using March7thHoney.Data.Excel;
using March7thHoney.Database;
using March7thHoney.Database.Player;
using March7thHoney.Enums.Avatar;
using March7thHoney.Enums.Mission;
using March7thHoney.Enums.Scene;
using March7thHoney.Enums.Task;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.GameServer.Game.LevelTasks;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Scene;
using March7thHoney.GameServer.Game.Scene.Entity;
using March7thHoney.Internationalization;
using March7thHoney.Util;
using Gender = March7thHoney.Proto.Gender;
using MissionStatus = March7thHoney.Proto.MissionStatus;
using MissionSync = March7thHoney.Proto.MissionSync;
using SubMissionData = March7thHoney.Data.Excel.SubMissionData;

// Resource-free regression for mission level graphs that change prop state.
// The graph objects and the scene entity are built directly; no private resources, network or client are used.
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
await levelTask.PropStateExecute(task, new SubMissionData(0));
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
await levelTask.PropStateExecute(missing, new SubMissionData(0));
Check("an unknown prop leaves the state unchanged", prop.State == PropStateEnum.Closed);

// A PropSetupUITrigger's ButtonCallback is the player's press. The server dispatches it early, at mission
// accept, so a PropStateExecute inside it must leave the prop for the real interaction.
prop.State = PropStateEnum.Closed;
var uiTrigger = new PropSetupUITrigger
{
    Type = "RPG.GameCore.PropSetupUITrigger",
    ButtonCallback = [task]
};
await levelTask.TriggerInitAct(new LevelInitSequeceConfigInfo { TaskList = [uiTrigger] },
    new SubMissionData(0));
Check("a ButtonCallback PropStateExecute dispatched at accept leaves the prop state unchanged",
    prop.State == PropStateEnum.Closed);

await levelTask.TriggerInitAct(new LevelInitSequeceConfigInfo { TaskList = [task] },
    new SubMissionData(0));
Check("a PropStateExecute in the graph's own task list still applies after a button dispatch",
    prop.State == PropStateEnum.Open);

// The first task yields in a client-owned callback. The ordinary graph task after that callback
// must see the restored dispatch scope and must not run until the callback has returned.
player.Data.CurrentGender = Gender.Man;
var probe = new PausableLevelTask(player);
var pause = new UnknownTaskConfigInfo { Type = "RPG.GameCore.PauseUntilReleased" };
var predicate = new PredicateTaskList
{
    Type = "RPG.GameCore.PredicateTaskList",
    Predicate = new ByHeroGender
    {
        Type = "RPG.GameCore.ByHeroGender",
        Gender = GenderTypeEnum.GENDER_MAN
    },
    SuccessTaskList = [pause, task]
};
var button = new PropSetupUITrigger
{
    Type = "RPG.GameCore.PropSetupUITrigger",
    ButtonCallback = [predicate]
};
var afterButton = new UnknownTaskConfigInfo { Type = "RPG.GameCore.ObserveAfterButton" };
prop.State = PropStateEnum.Closed;
probe.ObservedProp = prop;
var dispatch = probe.TriggerStartAct(new LevelStartSequeceConfigInfo { TaskList = [button, afterButton, task] },
    new SubMissionData(1)).AsTask();
Check("the start sequence waits for the selected predicate branch and its button callback",
    probe.Started && !dispatch.IsCompleted && probe.StateAfterButton == null && prop.State == PropStateEnum.Closed);
probe.Release.TrySetResult();
await dispatch.WaitAsync(TimeSpan.FromSeconds(5));
Check("the button keeps its client-only scope after the asynchronous task",
    probe.StateAfterButton == PropStateEnum.Closed);
Check("the graph resumes after the asynchronous callback and applies its own state",
    prop.State == PropStateEnum.Open);

// A treasure chest that a PropState sub expects in ChestUsed must be revealed as ChestClosed and left for the
// player's interact; placing it straight on ChestUsed hides the chest and closes the sub before it can be opened.
var chestGroup = new GroupInfo { Id = 52, SaveType = SaveTypeEnum.Reset };
var chestExcel = new MazePropExcel
{
    ID = 300006,
    PropType = PropTypeEnum.PROP_TREASURE_CHEST,
    PropStateList =
        [PropStateEnum.ChestLocked, PropStateEnum.ChestClosed, PropStateEnum.ChestUsed, PropStateEnum.Hidden]
};
var chestInfo = new PropInfo
{
    ID = 300006,
    PropID = 300006,
    InitLevelGraph = "Config/Level/Props/Test/InitLevelGraph_Chest.json",
    State = PropStateEnum.Hidden
};
var chest = new EntityProp(scene, chestExcel, chestGroup, chestInfo)
{
    GroupId = 52,
    InstId = 300006,
    State = PropStateEnum.Hidden
};
scene.Entities[2] = chest;
var chestSub = new SubMissionData(940001)
{
    MainMissionId = 1,
    SubMissionInfo = new SubMissionInfo
    {
        ID = 940001,
        FinishType = MissionFinishTypeEnum.PropState,
        ParamInt1 = 52,
        ParamInt2 = 300006,
        ParamInt3 = (int)PropStateEnum.ChestUsed,
        LevelFloorID = 9981
    }
};
await levelTask.ApplyMissionPropState(chestSub);
Check("a hidden treasure chest that a PropState sub wants in ChestUsed is revealed as ChestClosed",
    chest.State == PropStateEnum.ChestClosed);
await levelTask.ApplyMissionPropState(chestSub);
Check("an already revealed treasure chest is not forced to ChestUsed by a scene rebuild",
    chest.State == PropStateEnum.ChestClosed);
chest.State = PropStateEnum.ChestLocked;
await levelTask.ApplyMissionPropState(chestSub);
Check("a locked treasure chest that a PropState sub wants in ChestUsed is revealed as ChestClosed",
    chest.State == PropStateEnum.ChestClosed);

// Night on the Great Mine (I) reward subs (201040106, 201040111, 201040116) point at Hidden treasure
// chests but their graphs carry no ChangePropState. The chest must appear when the sub is accepted and
// on scene reconciliation, while the PropState handler waits for the player to open it (ChestUsed).
var lateChestInfo = new SubMissionInfo
{
    ID = 940002,
    FinishType = MissionFinishTypeEnum.PropState,
    ParamInt1 = 52,
    ParamInt2 = 300006,
    ParamInt3 = (int)PropStateEnum.ChestUsed,
    LevelFloorID = 9981
};
var lateChestSub = new SubMissionData(940002) { MainMissionId = 1, SubMissionInfo = lateChestInfo };
var reconcileChestInfo = new SubMissionInfo
{
    ID = 940003,
    FinishType = MissionFinishTypeEnum.PropState,
    ParamInt1 = 52,
    ParamInt2 = 300006,
    ParamInt3 = (int)PropStateEnum.ChestUsed,
    LevelFloorID = 9981
};
var reconcileChestSub = new SubMissionData(940003) { MainMissionId = 1, SubMissionInfo = reconcileChestInfo };
var lateChestMainInfo = new MissionInfo { MainMissionID = 1, StartSubMissionList = [940002], FinishSubMissionList = [] };
lateChestMainInfo.SubMissionList.Add(lateChestInfo);
lateChestMainInfo.SubMissionList.Add(reconcileChestInfo);
var lateChestMain = new MainMissionExcel { MainMissionID = 1 };
lateChestMain.SetMissionInfo(lateChestMainInfo);
lateChestMain.SubMissionIds = [940002, 940003];
GameData.MainMissionData[1] = lateChestMain;
GameData.SubMissionInfoData[940002] = lateChestSub;
GameData.SubMissionInfoData[940003] = reconcileChestSub;
var mission = new MissionManager(player);
mission.Data.EnableMissionOverride = true;
mission.Data.SetMainMissionStatus(1, MissionPhaseEnum.Accept);
typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.MissionManager))!.SetValue(player, mission);
typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.TaskManager))!.SetValue(player, new TaskManager(player));

chest.State = PropStateEnum.Hidden;
await mission.AcceptSubMission(940002, false, doFinishTypeAction: false);
Check("accepting a PropState sub with no ChangePropState reveals its hidden treasure chest",
    chest.State == PropStateEnum.ChestClosed);
chest.State = PropStateEnum.Hidden;
mission.Data.SetSubMissionStatus(940003, MissionPhaseEnum.Accept);
await mission.ApplyRunningMissionPropStates();
Check("scene reconciliation reveals a hidden treasure chest for a PropState sub with no ChangePropState",
    chest.State == PropStateEnum.ChestClosed);

Console.WriteLine($"Mission graph regression checks: {checks}, failures: {failures.Count}");
try { Directory.Delete(scratch, true); } catch (IOException) { }
return failures.Count == 0 ? 0 : 1;

sealed class PausableLevelTask(PlayerInstance player) : LevelTask(player)
{
    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public bool Started { get; private set; }
    public EntityProp? ObservedProp { get; set; }
    public PropStateEnum? StateAfterButton { get; private set; }

    public async ValueTask<object?> PauseUntilReleased(TaskConfigInfo act, SubMissionData subMission,
        GroupInfo? group = null)
    {
        Started = true;
        await Release.Task;
        return null;
    }

    public ValueTask<object?> ObserveAfterButton(TaskConfigInfo act, SubMissionData subMission, GroupInfo? group = null)
    {
        StateAfterButton = ObservedProp?.State;
        return ValueTask.FromResult<object?>(null);
    }
}
