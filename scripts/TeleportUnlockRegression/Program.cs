using March7thHoney.Data;
using March7thHoney.Data.Config.Scene;
using March7thHoney.Data.Custom;
using March7thHoney.Data.Excel;
using March7thHoney.Database;
using March7thHoney.Database.Generated;
using March7thHoney.Database.Scene;
using March7thHoney.Enums.Scene;
using March7thHoney.GameServer.Game.Avatar;
using March7thHoney.GameServer.Game.Lineup;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.GameServer.Game.Scene;
using March7thHoney.GameServer.Server.Packet.Send.Scene;
using March7thHoney.Internationalization;
using March7thHoney.Proto;
using March7thHoney.Util;
using Microsoft.Data.Sqlite;

// Teleport-unlock persistence regression: RecordTeleportUnlock writes SceneData.UnlockedTeleportData, so a
// new unlock must flag the owner for the periodic flush. Resource-free: isolated config, temporary SQLite.
var repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
var scratch = Path.Combine(Path.GetTempPath(), "m7h-teleportunlock-regression-" + Guid.NewGuid().ToString("N"));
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
config.ServerOption.AutoLightSection = false;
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

const int Uid = 72001;
const int FloorId = 20101001;
var player = new PlayerInstance(Uid) { Uid = Uid };
var sceneData = DatabaseHelper.Instance!.GetInstanceOrCreateNew<SceneData>(Uid);
typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.SceneData))!.SetValue(player, sceneData);

DatabaseHelper.ClearDirty(Uid);
var baseline = DatabaseHelper.DirtyCount;

Check("an already-known waypoint leaves the player clean",
    !await player.RecordTeleportUnlock(FloorId, 0, false) && DatabaseHelper.DirtyCount == baseline);

Check("a new unlock is recorded", await player.RecordTeleportUnlock(FloorId, 1001, false));
Check("a new unlock flags the player for the next flush", DatabaseHelper.DirtyCount == baseline + 1);

DatabaseHelper.ClearDirty(Uid);
Check("repeating an unlock reports false and does not flag the player again",
    !await player.RecordTeleportUnlock(FloorId, 1001, false) && DatabaseHelper.DirtyCount == baseline);

Check("a second waypoint on the same floor is new", await player.RecordTeleportUnlock(FloorId, 1002, false));
Check("a second waypoint flags the player again", DatabaseHelper.DirtyCount == baseline + 1);

// The notify=true path must persist as well (the packet itself needs no live session here).
DatabaseHelper.ClearDirty(Uid);
Check("a notified unlock is recorded", await player.RecordTeleportUnlock(FloorId + 1, 2001, true));
Check("a notified unlock flags the player", DatabaseHelper.DirtyCount == baseline + 1);

// Periodic flush: only dirty uids are written, so the unlock must be in the database afterwards.
DatabaseHelper.Instance!.SaveDatabase();
Check("the periodic flush consumed the dirty flag", DatabaseHelper.DirtyCount == baseline);
using (var db = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}"))
{
    db.Open();
    var saved = EntityStores.Map[typeof(SceneData)].LoadAll(db).OfType<SceneData>().SingleOrDefault(x => x.Uid == Uid);
    Check("the flushed row carries every recorded unlock",
        saved != null &&
        saved.UnlockedTeleportData.TryGetValue(FloorId, out var first) && first.Contains(1001) && first.Contains(1002) &&
        saved.UnlockedTeleportData.TryGetValue(FloorId + 1, out var second) && second.Contains(2001));
}

// Verify server scene transfers prioritize unlocked landing waypoint groups by distance.
const int TransferPlaneId = 20102;
const int TransferFloorId = 20102001;
var transferFloor = new FloorInfo { FloorID = TransferFloorId };
int[] groupList = [10, 20, 30, 40, 50, 60, 70];
for (var i = 0; i < groupList.Length; i++)
    transferFloor.GroupInstanceList.Add(new FloorGroupInfo { ID = groupList[i] });
transferFloor.DimensionList.Add(new FloorDimensionInfo { ID = 0, GroupIndexList = [0, 1, 2, 3, 4, 6] });

void AddGroup(int groupId, GroupLoadSideEnum loadSide, AnchorInfo[] anchors, PropInfo[] props)
{
    var group = new GroupInfo { Id = groupId, LoadSide = loadSide };
    group.AnchorList.AddRange(anchors);
    group.PropList.AddRange(props);
    transferFloor.Groups[groupId] = group;
}

AddGroup(10, GroupLoadSideEnum.Server, [], []);
AddGroup(20, GroupLoadSideEnum.Server, [new AnchorInfo { ID = 1, PosX = 3f }],
    [new PropInfo { ID = 300001, PropID = 100, MappingInfoID = 3001, AnchorGroupID = 20, AnchorID = 1 }]);
AddGroup(30, GroupLoadSideEnum.Server, [new AnchorInfo { ID = 1, PosX = 1f }],
    [new PropInfo { ID = 300001, PropID = 100, MappingInfoID = 3002, AnchorGroupID = 30, AnchorID = 1 }]);
AddGroup(40, GroupLoadSideEnum.Server, [new AnchorInfo { ID = 1, PosX = 0f }],
    [new PropInfo { ID = 300001, PropID = 100, MappingInfoID = 3003, AnchorGroupID = 40, AnchorID = 1 }]);
AddGroup(50, GroupLoadSideEnum.Server, [],
    [new PropInfo { ID = 300001, PropID = 101, MappingInfoID = 3005, AnchorGroupID = 60, AnchorID = 1 }]);
AddGroup(60, GroupLoadSideEnum.Client, [new AnchorInfo { ID = 1, PosX = 2f }],
    [new PropInfo { ID = 300001, PropID = 101, MappingInfoID = 3004, AnchorGroupID = 60, AnchorID = 1 }]);
AddGroup(70, GroupLoadSideEnum.Server, [new AnchorInfo { ID = 1, PosX = 10f }],
    [new PropInfo { ID = 300001, PropID = 100, MappingInfoID = 3006, AnchorGroupID = 70, AnchorID = 1 }]);
transferFloor.OnLoad();

var landingPoints = transferFloor.GetLandingPoints(0).ToArray();
Check("a replacement marker keeps the original map icon unlock mapping",
    landingPoints.Any(link => link.MappingId == 3004 && link.Target.GroupId == 50 && link.Target.Marker.MappingInfoID == 3005));

await player.RecordTeleportUnlock(TransferFloorId, 3001, false);
await player.RecordTeleportUnlock(TransferFloorId, 3002, false);
await player.RecordTeleportUnlock(TransferFloorId, 3004, false);
await player.RecordTeleportUnlock(TransferFloorId, 3006, false);

void AttachManager(string property, object value) =>
    typeof(PlayerInstance).GetProperty(property)!.SetValue(player, value);

var missions = new MissionManager(player);
missions.Data.EnableMissionOverride = true;
AttachManager(nameof(PlayerInstance.MissionManager), missions);
AttachManager(nameof(PlayerInstance.AvatarManager), new AvatarManager(player));
AttachManager(nameof(PlayerInstance.LineupManager), new LineupManager(player));
player.Components.Add(new FiveDimComponent(player));
player.Data.Pos = new Position(0, 0, 0);

int[] initialGroups = [10, 40, 70, 20, 50, 30];
var overworldPlane = new MazePlaneExcel { PlaneID = TransferPlaneId, WorldID = 101, PlaneType = PlaneTypeEnum.Maze };
var overworldScene = new SceneInstance(player, overworldPlane, TransferFloorId, 1) { FloorInfo = transferFloor };
overworldScene.Groups.AddRange(initialGroups);

static int[] GroupOrder(SceneInfo info) => info.EntityGroupList.Skip(1).Select(group => (int)group.GroupId).ToArray();

int[] expectedTransferOrder = [30, 50, 20, 10, 40, 70];
Check("transfer serialization prioritizes unlocked landing groups within range by distance",
    GroupOrder(overworldScene.ToProto(transfer: true)).SequenceEqual(expectedTransferOrder));

var notifyPacket = new PacketEnterSceneByServerScNotify(overworldScene);
var notify = EnterSceneByServerScNotify.Parser.ParseFrom(notifyPacket.Data);
Check("EnterSceneByServerScNotify serializes groups in transfer landing order",
    GroupOrder(notify.Scene).SequenceEqual(expectedTransferOrder));

Check("non-transfer scene serialization preserves original group order",
    GroupOrder(overworldScene.ToProto()).SequenceEqual(initialGroups));

var challengePlane = new MazePlaneExcel { PlaneID = TransferPlaneId + 1, WorldID = 101, PlaneType = PlaneTypeEnum.Challenge };
var challengeScene = new SceneInstance(player, challengePlane, TransferFloorId, 1) { FloorInfo = transferFloor };
challengeScene.Groups.AddRange(initialGroups);
Check("instance run planes keep original group order during transfers",
    GroupOrder(challengeScene.ToProto(transfer: true)).SequenceEqual(initialGroups));

GameData.MazePlaneData[TransferPlaneId] = overworldPlane;
GameData.GroupCarriers.Floors[TransferFloorId] = new FloorGroupCarriers
{
    Carriers = [new GroupCarrier { Groups = [70], Formations = [new CarrierPose { X = -10 }] }]
};
try
{
    int[] expectedCarrierOrder = [70, 30, 50, 20, 10, 40];
    Check("carrier-shifted anchors participate in transfer landing priority",
        GroupOrder(overworldScene.ToProto(transfer: true)).SequenceEqual(expectedCarrierOrder));
}
finally
{
    GameData.GroupCarriers.Floors.Remove(TransferFloorId);
    GameData.MazePlaneData.Remove(TransferPlaneId);
}

// A waypoint that another dimension repeats under the same MappingInfoID: the teleport cache holds that other
// copy, so the replaced icon resolves to a second landing point of the same marker ID.
const int CopyFloorId = 20102002;
var copyFloor = new FloorInfo { FloorID = CopyFloorId };
int[] copyGroupList = [80, 85, 90, 95];
foreach (var id in copyGroupList) copyFloor.GroupInstanceList.Add(new FloorGroupInfo { ID = id });
copyFloor.DimensionList.Add(new FloorDimensionInfo { ID = 0, GroupIndexList = [1, 2] });
void AddCopyGroup(int groupId, GroupLoadSideEnum loadSide, AnchorInfo[] anchors, PropInfo[] props)
{
    var group = new GroupInfo { Id = groupId, LoadSide = loadSide };
    group.AnchorList.AddRange(anchors);
    group.PropList.AddRange(props);
    copyFloor.Groups[groupId] = group;
}

AddCopyGroup(80, GroupLoadSideEnum.Server, [],
    [new PropInfo { ID = 300001, PropID = 100, MappingInfoID = 4001, AnchorGroupID = 90, AnchorID = 1 }]);
AddCopyGroup(85, GroupLoadSideEnum.Server, [], []);
AddCopyGroup(90, GroupLoadSideEnum.Server, [new AnchorInfo { ID = 1, PosX = 1f }],
    [new PropInfo { ID = 300001, PropID = 100, MappingInfoID = 4001, AnchorGroupID = 90, AnchorID = 1 }]);
AddCopyGroup(95, GroupLoadSideEnum.Client, [],
    [new PropInfo { ID = 300001, PropID = 100, MappingInfoID = 4002, AnchorGroupID = 90, AnchorID = 1 }]);
copyFloor.OnLoad();
await player.RecordTeleportUnlock(CopyFloorId, 4002, false);

var copyScene = new SceneInstance(player, overworldPlane, CopyFloorId, 1) { FloorInfo = copyFloor };
copyScene.Groups.AddRange([85, 90]);
int[]? copyOrder = null;
try
{
    copyOrder = GroupOrder(copyScene.ToProto(transfer: true));
}
catch (NullReferenceException)
{
}

Check("a waypoint repeated in another dimension still orders the transfer by its unlocked icon",
    copyOrder != null && copyOrder.SequenceEqual(new[] { 90, 85 }));

Console.WriteLine($"TeleportUnlock regression checks: {checks}, failures: {failures.Count}");
foreach (var failure in failures) Console.WriteLine($"  FAIL {failure}");
try { Directory.Delete(scratch, true); } catch (IOException) { }
return failures.Count == 0 ? 0 : 1;
