using System.Net;
using Google.Protobuf;
using March7thHoney.Database;
using March7thHoney.Database.Generated;
using March7thHoney.Database.Quests;
using March7thHoney.Data;
using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server;
using March7thHoney.GameServer.Server.Packet.Recv.Mission;
using March7thHoney.GameServer.Server.Packet.Send.Mission;
using March7thHoney.GameServer.Server.Packet.Send.PlayerSync;
using March7thHoney.Internationalization;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using March7thHoney.Util;
using Microsoft.Data.Sqlite;
using ConfigMissionInfo = March7thHoney.Data.Config.MissionInfo;

// Mission custom-value regression: server-authored set/add, per-key upsert, packet filling and
// source-generated finish-action registration. Resource-free: isolated config, temporary SQLite.
var repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
var scratch = Path.Combine(Path.GetTempPath(), "m7h-customvalue-regression-" + Guid.NewGuid().ToString("N"));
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

// Only the mission manager is wired: PlayerInstance.InitializeAsync needs the full resource tables.
var player = new PlayerInstance(71001) { Uid = 71001 };
var mission = new MissionManager(player);
if (typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.MissionManager)) is { } managerProperty)
    managerProperty.SetValue(player, mission);
else
    throw new InvalidOperationException("PlayerInstance.MissionManager is missing");
mission.Data.EnableMissionOverride = true;

ServerUtils.InitializeHandlers();
Check("SetCustomValue and AddCustomValue handlers are source-generated",
    MissionManager.ActionHandlers.ContainsKey(FinishActionTypeEnum.SetCustomValue) &&
    MissionManager.ActionHandlers.ContainsKey(FinishActionTypeEnum.AddCustomValue));

const int MainId = 1000001;
config.ServerOption.EnableQuest = true;
var quests = new March7thHoney.GameServer.Game.Quest.QuestManager(player);
typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.QuestManager))?.SetValue(player, quests);
GameData.QuestDataData[98001] = new QuestDataExcel
{
    QuestID = 98001, FinishWayID = 98001, UnlockType = March7thHoney.Enums.Quest.QuestUnlockTypeEnum.AutoUnlock
};
GameData.FinishWayData[98001] = new FinishWayExcel
{
    ID = 98001, FinishType = MissionFinishTypeEnum.MainMissionHasCustomValue, ParamInt2 = MainId,
    ParamStr1 = "Choice", ParamInt1 = 9, Progress = 1, ParamType = March7thHoney.Enums.Quest.QuestParaTypeEnum.Equal
};
await mission.SetMainMissionCustomValue(MainId, "Choice", 5, false);
var entry = mission.GetMainMissionCustomValues(MainId).Single();
Check("set creates a named entry",
    entry.Key == "Choice" && entry.CustomValue == 5 && entry.Index == 0);

Check("a different choice leaves the branch achievement open", quests.GetQuestStatus(98001) == QuestStatus.QuestDoing);
await mission.SetMainMissionCustomValue(MainId, "Choice", 9, false);
Check("a matching named choice awards the branch achievement before the next heartbeat",
    quests.GetQuestStatus(98001) == QuestStatus.QuestFinish);
Check("set overwrites the named entry in place",
    mission.GetMainMissionCustomValues(MainId).Count == 1 &&
    mission.GetMainMissionCustomValues(MainId)[0].CustomValue == 9);

await mission.SetMainMissionCustomValue(MainId, "Choice", uint.MaxValue, false);
await mission.SetMainMissionCustomValue(MainId, "Choice", 10, true);
Check("add saturates instead of wrapping",
    mission.GetMainMissionCustomValues(MainId).Count == 1 &&
    mission.GetMainMissionCustomValues(MainId)[0].CustomValue == uint.MaxValue);

await mission.SetMainMissionCustomValue(MainId, "Count", 3, false);
await mission.SetMainMissionCustomValue(MainId, "Count", 4, true);
entry = mission.GetMainMissionCustomValues(MainId).First(x => x.Key == "Count");
Check("add increments an existing value", entry.CustomValue == 7);

await mission.SetMainMissionCustomValue(0, "Ignored", 1, false);
await mission.SetMainMissionCustomValue(MainId, "", 1, false);
Check("invalid mission id and empty key are ignored",
    mission.GetMainMissionCustomValues(MainId).Count == 2 &&
    mission.GetMainMissionCustomValues(0).Count == 0);

var actions = new ConfigMissionInfo
{
    SubMissionList =
    [
        new SubMissionInfo
        {
            ID = 123456,
            FinishActionList =
            [
                new FinishActionInfo
                {
                    FinishActionType = FinishActionTypeEnum.SetCustomValue,
                    FinishActionParaString = ["ActionKey", "12"]
                },
                new FinishActionInfo
                {
                    FinishActionType = FinishActionTypeEnum.AddCustomValue,
                    FinishActionParaString = ["ActionKey", "8"]
                }
            ]
        }
    ]
};
await mission.HandleFinishAction(actions, 123456, MainId);
entry = mission.GetMainMissionCustomValues(MainId).First(x => x.Key == "ActionKey");
Check("finish actions update the owning main mission", entry.CustomValue == 20);

var malformed = new ConfigMissionInfo
{
    SubMissionList =
    [
        new SubMissionInfo
        {
            ID = 123457,
            FinishActionList =
            [
                new FinishActionInfo
                {
                    FinishActionType = FinishActionTypeEnum.SetCustomValue,
                    FinishActionParaString = ["MissingValue"]
                },
                new FinishActionInfo
                {
                    FinishActionType = FinishActionTypeEnum.AddCustomValue,
                    FinishActionParaString = ["MissingValue", "not-a-number"]
                }
            ]
        }
    ]
};
await mission.HandleFinishAction(malformed, 123457, MainId);
Check("malformed finish-action parameters are ignored",
    mission.GetMainMissionCustomValues(MainId).Count == 3 &&
    mission.GetMainMissionCustomValues(MainId).All(x => x.Key != "MissingValue"));

var stored = mission.GetMainMissionCustomValues(MainId);
var main = new MainMission { Id = MainId, Status = MissionStatus.MissionDoing };
MissionSyncBuilder.FillMainCustomValues(main, stored);
Check("MainMission.custom_value_list carries stored records",
    main.CustomValueList.Count == stored.Count &&
    main.CustomValueList.Any(x => x.BGDFHBAANLB == "ActionKey" && x.CustomValue == 20));

var status = new GetMissionStatusScRsp();
MissionSyncBuilder.FillMainMissionMcvList(status.MainMissionMcvList, MainId, stored);
var parsed = GetMissionStatusScRsp.Parser.ParseFrom(status.ToByteArray());
Check("GetMissionStatusScRsp.main_mission_mcv_list survives serialization",
    parsed.MainMissionMcvList.Count == 1 &&
    parsed.MainMissionMcvList[0].MainMissionId == MainId &&
    parsed.MainMissionMcvList[0].CustomValueList.CustomValueList.Any(x =>
        x.BGDFHBAANLB == "ActionKey" && x.CustomValue == 20));

var ignored = new GetMissionStatusScRsp();
MissionSyncBuilder.FillMainMissionMcvList(ignored.MainMissionMcvList, 0, stored);
MissionSyncBuilder.FillMainMissionMcvList(ignored.MainMissionMcvList, MainId, []);
Check("invalid main id and empty records emit no field", ignored.MainMissionMcvList.Count == 0);

var sync = new MissionSync();
MissionSyncBuilder.AttachCustomValues(sync, MainId, stored);
MissionSyncBuilder.AttachCustomValues(sync, MainId, [new MissionCustomValueRecord { Key = "Only", CustomValue = 1 }]);
MissionSyncBuilder.Finalize(sync);
Check("a later sync entry replaces the earlier one for the same main",
    sync.NLPKLNDCMOC.Count == 1 &&
    sync.NLPKLNDCMOC[0].CustomValueList.CustomValueList.Count == 1 &&
    sync.NLPKLNDCMOC[0].CustomValueList.CustomValueList[0].BGDFHBAANLB == "Only");

// Declared slots, client interop, boundary values, duplicate reports and real packet shapes.
const int DeclaredMainId = 3000001;
var declaredMain = new MainMissionExcel { MainMissionID = DeclaredMainId };
declaredMain.SetMissionInfo(new ConfigMissionInfo
{
    MainMissionID = DeclaredMainId,
    MissionCustomValueList =
    [
        new CustomValueInfo { Index = 1, Name = "LoadGroup_1" },
        new CustomValueInfo { Index = 3, Name = "LoadGroup_3" }
    ],
    SubMissionList =
    [
        new SubMissionInfo { ID = 123458 },
        new SubMissionInfo
        {
            ID = 123467,
            TakeType = SubMissionTakeTypeEnum.CustomValue,
            TakeParamStrList = ["LoadGroup_1", "33", "0"]
        },
        new SubMissionInfo
        {
            ID = 123468,
            TakeType = SubMissionTakeTypeEnum.CustomValue,
            TakeParamStrList = ["LoadGroup_1", "33", "123458"]
        }
    ]
});
GameData.MainMissionData[DeclaredMainId] = declaredMain;
mission.Data.SetMainMissionStatus(DeclaredMainId, MissionPhaseEnum.Accept);

await mission.SetMainMissionCustomValue(DeclaredMainId, "LoadGroup_1", 1, false);
await mission.SetMainMissionCustomValue(DeclaredMainId, "LoadGroup_3", 1, true);
Check("finish actions write the declared slot index",
    mission.GetMainMissionCustomValues(DeclaredMainId).Any(x =>
        x.Key == "LoadGroup_1" && x.Index == 1 && x.CustomValue == 1) &&
    mission.GetMainMissionCustomValues(DeclaredMainId).Any(x =>
        x.Key == "LoadGroup_3" && x.Index == 3 && x.CustomValue == 1));

Check("client update keeps the declared name and index",
    await mission.UpdateMainMissionCustomValue(DeclaredMainId, 7, "LoadGroup_1") == Retcode.RetSucc &&
    mission.GetMainMissionCustomValues(DeclaredMainId).Single(x => x.Key == "LoadGroup_1") is
        { Index: 1, CustomValue: 7 });
await mission.SetMainMissionCustomValue(DeclaredMainId, "LoadGroup_1", 5, true);
Check("finish-action add increments the client-written record in place",
    mission.GetMainMissionCustomValues(DeclaredMainId).Count(x => x.Key == "LoadGroup_1") == 1 &&
    mission.GetMainMissionCustomValues(DeclaredMainId).Single(x => x.Key == "LoadGroup_1") is
        { Index: 1, CustomValue: 12 });

// A declared slot has one identity whether the client addresses it by index or by name.
await mission.HandleCustomValue([new MissionCustomValue { Index = 1, CustomValue = 33 }], 123458);
Check("an index-only choice opens its named gate while respecting any unfinished prerequisite",
    mission.GetSubMissionStatus(123467) == MissionPhaseEnum.Accept &&
    mission.GetSubMissionStatus(123468) == MissionPhaseEnum.None);
Check("an index-only report of a declared slot updates its named record",
    mission.GetMainMissionCustomValues(DeclaredMainId).Count(x => x.Index == 1) == 1 &&
    mission.GetMainMissionCustomValues(DeclaredMainId).Single(x => x.Index == 1) is
        { Key: "LoadGroup_1", CustomValue: 33 });
await mission.HandleCustomValue([
    new MissionCustomValue { BGDFHBAANLB = "LoadGroup_1", Index = 1, CustomValue = 22 }
], 123458);
Check("a named report after an index-only one keeps a single record for the slot",
    mission.GetMainMissionCustomValues(DeclaredMainId).Count(x => x.Index == 1) == 1 &&
    mission.GetMainMissionCustomValues(DeclaredMainId).Single(x => x.Index == 1) is
        { Key: "LoadGroup_1", CustomValue: 22 });

// Undeclared named records all carry index 0; an index-only report of index 0 is a different value.
await mission.SetMainMissionCustomValue(DeclaredMainId, "Undeclared", 4, false);
await mission.HandleCustomValue([new MissionCustomValue { Index = 0, CustomValue = 44 }], 123458);
var separated = mission.GetMainMissionCustomValues(DeclaredMainId);
Check("an index-only report does not overwrite an undeclared named record with the same index",
    separated.Count(x => x.Key == "Undeclared" && x.CustomValue == 4) == 1 &&
    separated.Count(x => x.Key == "" && x.Index == 0 && x.CustomValue == 44) == 1);

await mission.HandleCustomValue([
    new MissionCustomValue { BGDFHBAANLB = "Dup", CustomValue = 1 },
    new MissionCustomValue { BGDFHBAANLB = "Dup", CustomValue = 2 },
    new MissionCustomValue { Index = 9, CustomValue = 11 },
    new MissionCustomValue { Index = 9, CustomValue = 12 }
], 123458);
var duplicates = mission.GetMainMissionCustomValues(DeclaredMainId);
Check("duplicate client keys and indices keep only the last report",
    duplicates.Count(x => x.Key == "Dup") == 1 && duplicates.Single(x => x.Key == "Dup").CustomValue == 2 &&
    duplicates.Count(x => x.Key == "" && x.Index == 9) == 1 &&
    duplicates.Single(x => x.Key == "" && x.Index == 9).CustomValue == 12);

await mission.SetMainMissionCustomValue(MainId, "FreshAdd", 7, true);
Check("add on a missing key creates the record",
    mission.GetMainMissionCustomValues(MainId).Count(x => x.Key == "FreshAdd") == 1 &&
    mission.GetMainMissionCustomValues(MainId).Single(x => x.Key == "FreshAdd").CustomValue == 7);

await mission.SetMainMissionCustomValue(MainId, "AddThenSet", 4, true);
await mission.SetMainMissionCustomValue(MainId, "AddThenSet", 30, false);
Check("set after add replaces the created value in place",
    mission.GetMainMissionCustomValues(MainId).Count(x => x.Key == "AddThenSet") == 1 &&
    mission.GetMainMissionCustomValues(MainId).Single(x => x.Key == "AddThenSet").CustomValue == 30);

await mission.SetMainMissionCustomValue(MainId, "Multi", 1, false);
await mission.SetMainMissionCustomValue(MainId, "Multi", 2, true);
await mission.SetMainMissionCustomValue(MainId, "Multi", uint.MaxValue, false);
await mission.SetMainMissionCustomValue(MainId, "Multi", 5, true);
Check("many operations on one key keep a single saturated record",
    mission.GetMainMissionCustomValues(MainId).Count(x => x.Key == "Multi") == 1 &&
    mission.GetMainMissionCustomValues(MainId).Single(x => x.Key == "Multi").CustomValue == uint.MaxValue);

await mission.SetMainMissionCustomValue(MainId, "Zero", 0, false);
await mission.SetMainMissionCustomValue(MainId, "Zero", 0, true);
Check("zero set and zero add keep one zero record",
    mission.GetMainMissionCustomValues(MainId).Count(x => x.Key == "Zero") == 1 &&
    mission.GetMainMissionCustomValues(MainId).Single(x => x.Key == "Zero").CustomValue == 0);

await mission.SetMainMissionCustomValue(MainId, "MaxZero", uint.MaxValue, false);
await mission.SetMainMissionCustomValue(MainId, "MaxZero", 0, true);
Check("uint.MaxValue plus zero stays saturated",
    mission.GetMainMissionCustomValues(MainId).Single(x => x.Key == "MaxZero").CustomValue == uint.MaxValue);

const int CapMainId = 3000002;
var capMain = new MainMissionExcel { MainMissionID = CapMainId };
capMain.SetMissionInfo(new ConfigMissionInfo
{
    MainMissionID = CapMainId,
    MissionCustomValueList = Enumerable.Range(1, 18)
        .Select(i => new CustomValueInfo { Index = i, Name = $"Cap_{i}" }).ToList(),
    SubMissionList = [new SubMissionInfo { ID = 123459 }]
});
GameData.MainMissionData[CapMainId] = capMain;
for (var i = 1; i <= 16; i++) await mission.SetMainMissionCustomValue(CapMainId, $"Cap_{i}", 1, false);
await mission.SetMainMissionCustomValue(CapMainId, "Cap_17", 1, false);
Check("authored keys are not dropped by the client-report cap when slots declare more",
    mission.GetMainMissionCustomValues(CapMainId).Count == 17 &&
    mission.GetMainMissionCustomValues(CapMainId).Any(x => x.Key == "Cap_17" && x.Index == 17));

// A sub gated on a custom value that only a finish action writes has no client report to open it.
const int GateMainId = 3000003;
var gateMain = new MainMissionExcel { MainMissionID = GateMainId };
gateMain.SetMissionInfo(new ConfigMissionInfo
{
    MainMissionID = GateMainId,
    MissionCustomValueList = Enumerable.Range(1, 20)
        .Select(i => new CustomValueInfo { Index = i, Name = $"Gate_{i}" }).ToList(),
    SubMissionList =
    [
        new SubMissionInfo
        {
            ID = 123460,
            FinishActionList =
            [
                new FinishActionInfo
                {
                    FinishActionType = FinishActionTypeEnum.SetCustomValue,
                    FinishActionParaString = ["Checkpoint", "1"]
                },
                new FinishActionInfo
                {
                    FinishActionType = FinishActionTypeEnum.AddCustomValue,
                    FinishActionParaString = ["Checkpoint", "1"]
                }
            ]
        },
        new SubMissionInfo
        {
            ID = 123461,
            TakeType = SubMissionTakeTypeEnum.CustomValue,
            TakeParamStrList = ["Checkpoint", "2", "0"]
        },
        new SubMissionInfo
        {
            ID = 123462,
            TakeType = SubMissionTakeTypeEnum.CustomValue,
            TakeParamStrList = ["Checkpoint", "9", "0"]
        },
        new SubMissionInfo
        {
            ID = 123463,
            TakeType = SubMissionTakeTypeEnum.CustomValue,
            TakeParamStrList = ["Gate_18", "1", "0"]
        }
    ]
});
GameData.MainMissionData[GateMainId] = gateMain;

await mission.SetMainMissionCustomValue(GateMainId, "Checkpoint", 2, false);
Check("a finish-action value does not open gates of a main that is not running",
    mission.GetSubMissionStatus(123461) == MissionPhaseEnum.None);

mission.Data.SetMainMissionStatus(GateMainId, MissionPhaseEnum.Accept);
await mission.SetMainMissionCustomValue(GateMainId, "Checkpoint", 1, false);
Check("a finish-action value that misses the gate accepts nothing",
    mission.GetSubMissionStatus(123461) == MissionPhaseEnum.None);
await mission.HandleFinishAction(gateMain.MissionInfo!, 123460);
Check("a finish-action value accepts the sub gated on it",
    mission.GetMainMissionCustomValues(GateMainId).Single(x => x.Key == "Checkpoint").CustomValue == 2 &&
    mission.GetSubMissionStatus(123461) == MissionPhaseEnum.Accept &&
    mission.GetSubMissionStatus(123462) == MissionPhaseEnum.None);

for (var i = 1; i <= 18; i++) await mission.SetMainMissionCustomValue(GateMainId, $"Gate_{i}", 1, false);
Check("gate evaluation keeps authored keys beyond the client-report cap",
    mission.GetMainMissionCustomValues(GateMainId).Count == 19 &&
    mission.GetSubMissionStatus(123463) == MissionPhaseEnum.Accept);

// [mainId, key, value] names the target main; [key, value] uses the owner of the finishing sub.
var explicitMain = new ConfigMissionInfo
{
    SubMissionList =
    [
        new SubMissionInfo
        {
            ID = 123464,
            FinishActionList =
            [
                new FinishActionInfo
                {
                    FinishActionType = FinishActionTypeEnum.SetCustomValue,
                    FinishActionParaString = [GateMainId.ToString(), "Explicit", "6"]
                },
                new FinishActionInfo
                {
                    FinishActionType = FinishActionTypeEnum.SetCustomValue,
                    FinishActionParaString = ["Implicit", "7"]
                },
                new FinishActionInfo
                {
                    FinishActionType = FinishActionTypeEnum.SetCustomValue,
                    FinishActionParaString = [GateMainId.ToString(), "BadValue", "x"]
                }
            ]
        }
    ]
};
await mission.HandleFinishAction(explicitMain, 123464, MainId);
Check("SetCustomValue accepts the [mainId, key, value] form",
    mission.GetMainMissionCustomValues(GateMainId).Any(x => x.Key == "Explicit" && x.CustomValue == 6) &&
    mission.GetMainMissionCustomValues(MainId).All(x => x.Key != "Explicit"));
Check("SetCustomValue [key, value] still targets the owning main",
    mission.GetMainMissionCustomValues(MainId).Any(x => x.Key == "Implicit" && x.CustomValue == 7));
Check("SetCustomValue ignores a three-string form without a numeric value",
    mission.GetMainMissionCustomValues(GateMainId).All(x => x.Key != "BadValue") &&
    mission.GetMainMissionCustomValues(MainId).All(x => x.Key != "BadValue" && x.Key != GateMainId.ToString()));

// Finish actions ordering: SetFloorSavedValue runs first, the rest keep their authored order.
// (The floor handler itself needs a scene; only the custom-value order is observable here.)
var ordered = new ConfigMissionInfo
{
    SubMissionList =
    [
        new SubMissionInfo
        {
            ID = 123465,
            FinishActionList =
            [
                new FinishActionInfo
                {
                    FinishActionType = FinishActionTypeEnum.SetCustomValue,
                    FinishActionParaString = ["Order", "5"]
                },
                new FinishActionInfo
                {
                    FinishActionType = FinishActionTypeEnum.AddCustomValue,
                    FinishActionParaString = ["Order", "2"]
                }
            ]
        }
    ]
};
await mission.HandleFinishAction(ordered, 123465, MainId);
Check("non-floor finish actions keep their authored order",
    mission.GetMainMissionCustomValues(MainId).Single(x => x.Key == "Order").CustomValue == 7);

// A re-accepted main starts a new run: an add must not count on top of the previous run's total.
const int ReacceptMainId = 3000004;
var reacceptMain = new MainMissionExcel { MainMissionID = ReacceptMainId };
reacceptMain.SetMissionInfo(new ConfigMissionInfo
{
    MainMissionID = ReacceptMainId,
    SubMissionList = [new SubMissionInfo { ID = 123466 }]
});
GameData.MainMissionData[ReacceptMainId] = reacceptMain;
mission.Data.SetMainMissionStatus(ReacceptMainId, MissionPhaseEnum.Accept);
await mission.SetMainMissionCustomValue(ReacceptMainId, "Runs", 3, true);
await mission.ReAcceptMainMission(ReacceptMainId, sendPacket: false);
await mission.SetMainMissionCustomValue(ReacceptMainId, "Runs", 3, true);
Check("re-accepting a main clears its custom values",
    mission.GetMainMissionCustomValues(ReacceptMainId).Single(x => x.Key == "Runs").CustomValue == 3);

var dataResponse = GetMissionDataScRsp.Parser.ParseFrom(new PacketGetMissionDataScRsp(player).Data);
Check("GetMissionDataScRsp carries stored custom values",
    dataResponse.MainMissionList.Any(x => x.Id == DeclaredMainId &&
        x.CustomValueList.Any(value => value.BGDFHBAANLB == "LoadGroup_1" && value.CustomValue == 22)));

var statusRequest = new GetMissionStatusCsReq { MainMissionIdList = { (uint)DeclaredMainId, (uint)DeclaredMainId } };
var statusResponse = GetMissionStatusScRsp.Parser.ParseFrom(
    new PacketGetMissionStatusScRsp(statusRequest, player).Data);
Check("GetMissionStatusScRsp carries one wrapper per requested main",
    statusResponse.MainMissionMcvList.Count == 1 &&
    statusResponse.MainMissionMcvList[0].MainMissionId == DeclaredMainId &&
    statusResponse.MainMissionMcvList[0].CustomValueList.CustomValueList.Any(value =>
        value.BGDFHBAANLB == "LoadGroup_1" && value.CustomValue == 22));

var pushSync = new MissionSync();
MissionSyncBuilder.AttachCustomValues(pushSync, DeclaredMainId, mission.GetMainMissionCustomValues(DeclaredMainId));
MissionSyncBuilder.Finalize(pushSync);
var pushed = PlayerSyncScNotify.Parser.ParseFrom(new PacketPlayerSyncScNotify(pushSync).Data);
Check("PlayerSyncScNotify carries MissionSync custom values",
    pushed.MissionSync.NLPKLNDCMOC.Any(record => record.Id == DeclaredMainId &&
        record.CustomValueList.CustomValueList.Any(value =>
            value.BGDFHBAANLB == "LoadGroup_1" && value.CustomValue == 22)));

DatabaseHelper.Instance!.SaveUidData(player.Uid);
using (var db = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}"))
{
    db.Open();
    var saved = EntityStores.Map[typeof(MissionData)].LoadAll(db).OfType<MissionData>()
        .Single(x => x.Uid == player.Uid);
    Check("custom values are written into the Mission table",
        saved.MainMissionCustomValues.TryGetValue(DeclaredMainId, out var savedValues) &&
        savedValues.Any(value => value.Key == "LoadGroup_1" && value.CustomValue == 22));
}
DatabaseHelper.UidInstanceMap.Clear();
new DatabaseHelper().Initialize(startSaveThread: false);
var reloaded = new MissionManager(player);
Check("custom values survive a database reload",
    reloaded.GetMainMissionCustomValues(DeclaredMainId).Any(value => value.Key == "LoadGroup_1" && value.CustomValue == 22));

// Progress of a counted step ("1/2"): the client takes the status from the same record, so it must be sent too.
{
    const int countedMain = 1000090, countedStep = 100009001;
    GameData.SubMissionInfoData[countedStep] = new SubMissionData(countedStep)
    {
        MainMissionId = countedMain,
        SubMissionInfo = new SubMissionInfo { ID = countedStep, MainMissionID = countedMain, Progress = 2 }
    };
    mission.Data.SetSubMissionStatus(countedStep, MissionPhaseEnum.Accept);
    using var conversation = new KcpConversation(new IPEndPoint(IPAddress.Loopback, 1), new DiscardTransport(),
        new KcpConversationOptions());
    var connection = new CaptureConnection(conversation);
    player.Connection = connection;

    bool SentHalfDone()
    {
        var sent = connection.Sent.Where(packet => packet.CmdId == CmdIds.PlayerSyncScNotify)
            .Select(packet => PlayerSyncScNotify.Parser.ParseFrom(packet.Data))
            .Where(notify => notify.MissionSync != null)
            .SelectMany(notify => notify.MissionSync.MissionList).Where(step => step.Id == countedStep).ToList();
        connection.Sent.Clear();
        return sent.Count == 1 && sent[0].Progress == 1 && sent[0].Status == MissionStatus.MissionDoing;
    }

    await mission.AddMissionProgress(countedStep, 1);
    Check("adding progress to a counted step sends it as running", SentHalfDone());
    await mission.SetMissionProgress(countedStep, 1);
    Check("setting the progress of a counted step sends it as running", SentHalfDone());
    player.Connection = null;
}

// A group or a dialogue graph can report ClientFinishMission for a SubMissionMultiFinish step.
// The request can carry the mission key with a zero numeric sub id.
{
    const int owner = 7000010, multi = 700001001, next = 700001002;
    var actor = new PlayerInstance(71002) { Uid = 71002 };
    var manager = new MissionManager(actor);
    typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.MissionManager))?.SetValue(actor, manager);
    manager.Data.EnableMissionOverride = true;
    var chapter = new MainMissionExcel { MainMissionID = owner };
    chapter.SetMissionInfo(new ConfigMissionInfo
    {
        MainMissionID = owner,
        FinishSubMissionList = [next],
        MissionCustomValueList = [new() { Index = 1, Name = "Result", ValidValueParamList = [0, 1, 2] }],
        SubMissionList =
        [
            new() { ID = multi, MainMissionID = owner, FinishType = MissionFinishTypeEnum.SubMissionMultiFinish,
                Progress = 1 },
            new() { ID = next, MainMissionID = owner, TakeType = SubMissionTakeTypeEnum.AnySequence,
                TakeParamIntList = [multi], FinishType = MissionFinishTypeEnum.Talk, ParamStr1 = "next", Progress = 1 }
        ]
    });
    GameData.MainMissionData[owner] = chapter;
    manager.Data.SetMainMissionStatus(owner, MissionPhaseEnum.Accept);
    manager.Data.SetSubMissionStatus(multi, MissionPhaseEnum.Accept);
    using var conversation = new KcpConversation(new IPEndPoint(IPAddress.Loopback, 1), new DiscardTransport(),
        new KcpConversationOptions());
    var connection = new CaptureConnection(conversation) { Player = actor };
    actor.Connection = connection;
    async Task Report(string key, uint id, uint value)
    {
        connection.Sent.Clear();
        var req = new FinishTalkMissionCsReq
        {
            TalkStr = key, SubMissionId = id,
            CustomValueList = { new MissionCustomValue { Index = 1, CustomValue = value } }
        };
        await new HandlerFinishTalkMissionCsReq().OnHandle(connection, [], req.ToByteArray());
    }

    await Report("0", multi, 1);
    Check("an unrelated talk cannot alter a multi-finish choice",
        connection.Sent.Count == 1 && connection.Sent[0].CmdId == CmdIds.FinishTalkMissionScRsp &&
        manager.GetSubMissionStatus(multi) == MissionPhaseEnum.Accept && manager.GetMainMissionCustomValues(owner).Count == 0);
    await Report($"Mission_{multi}", next, 1);
    Check("a mismatched explicit sub id cannot redirect a multi-finish report",
        manager.GetSubMissionStatus(multi) == MissionPhaseEnum.Accept && manager.GetMainMissionCustomValues(owner).Count == 0);
    await Report($"Mission_{multi}", 0, 2);
    Check("the canonical client key completes the running multi-finish step and keeps its indexed choice",
        manager.GetSubMissionStatus(multi) == MissionPhaseEnum.Finish &&
        manager.GetSubMissionStatus(next) == MissionPhaseEnum.Accept &&
        manager.GetMainMissionCustomValues(owner).SingleOrDefault() is { Key: "Result", Index: 1, CustomValue: 2 });
    await Report($"Mission_{multi}", multi, 1);
    Check("a repeated multi-finish report is acknowledged without rewriting the previous choice",
        connection.Sent.Count == 1 && connection.Sent[0].CmdId == CmdIds.FinishTalkMissionScRsp &&
        manager.GetMainMissionCustomValues(owner).SingleOrDefault()?.CustomValue == 2);
}

// A CustomValue gate can name a prerequisite sub that finishes after the client reported the value.
// The value is stored while the gate is closed; finishing the prerequisite must open it with that stored value.
{
    const int owner = 7000011, prerequisite = 700001101, first = 700001102, second = 700001103;
    var chapter = new MainMissionExcel { MainMissionID = owner };
    var chapterInfo = new ConfigMissionInfo
    {
        MainMissionID = owner,
        MissionCustomValueList = [new() { Index = 0, Name = "OldValue_0" }],
        StartSubMissionList = [prerequisite],
        FinishSubMissionList = [first, second],
        SubMissionList =
        [
            new() { ID = prerequisite, MainMissionID = owner, FinishType = MissionFinishTypeEnum.Talk },
            new()
            {
                ID = first, MainMissionID = owner, FinishType = MissionFinishTypeEnum.Talk,
                TakeType = SubMissionTakeTypeEnum.CustomValue, TakeParamStrList = ["OldValue_0", "1", "700001101"]
            },
            new()
            {
                ID = second, MainMissionID = owner, FinishType = MissionFinishTypeEnum.Talk,
                TakeType = SubMissionTakeTypeEnum.CustomValue, TakeParamStrList = ["OldValue_0", "2", "700001101"]
            }
        ]
    };
    chapter.SetMissionInfo(chapterInfo);
    chapter.SubMissionIds = [prerequisite, first, second];
    GameData.MainMissionData[owner] = chapter;
    foreach (var sub in chapterInfo.SubMissionList)
        GameData.SubMissionInfoData[sub.ID] = new SubMissionData(sub.ID)
        {
            MainMissionId = owner,
            MainMissionInfo = chapterInfo,
            SubMissionInfo = sub
        };
    mission.Data.SetMainMissionStatus(owner, MissionPhaseEnum.Accept);
    mission.Data.SetSubMissionStatus(prerequisite, MissionPhaseEnum.Accept);
    Check("a value reported before its prerequisite sub finishes is stored but opens nothing",
        await mission.UpdateMainMissionCustomValue(owner, 1, "OldValue_0") == Retcode.RetSucc &&
        mission.GetSubMissionStatus(first) == MissionPhaseEnum.None &&
        mission.GetSubMissionStatus(second) == MissionPhaseEnum.None);
    await mission.FinishSubMission(prerequisite);
    Check("finishing the prerequisite accepts the CustomValue-gated sub with the stored value",
        mission.GetSubMissionStatus(prerequisite) == MissionPhaseEnum.Finish &&
        mission.GetSubMissionStatus(first) == MissionPhaseEnum.Accept &&
        mission.GetSubMissionStatus(second) == MissionPhaseEnum.None);
}

await TrainPartyBedroomChecks.Run(Check);

Console.WriteLine($"CustomValue regression checks: {checks}, failures: {failures.Count}");
foreach (var failure in failures) Console.WriteLine($"  FAIL {failure}");
try { Directory.Delete(scratch, true); } catch (IOException) { }
return failures.Count == 0 ? 0 : 1;

sealed class DiscardTransport : IKcpTransport
{
    public ValueTask SendPacketAsync(Memory<byte> packet, IPEndPoint remoteEndpoint,
        CancellationToken cancellationToken) => ValueTask.CompletedTask;
}

sealed class CaptureConnection(KcpConversation conversation) : Connection(conversation,
    new IPEndPoint(IPAddress.Loopback, 1))
{
    public List<BasePacket> Sent { get; } = [];

    public override void Start()
    {
    }

    protected override Task OnPacketSentAsync(BasePacket packet)
    {
        Sent.Add(packet);
        return Task.CompletedTask;
    }
}
