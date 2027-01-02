using System.Buffers.Binary;
using System.Net;
using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Config;
using March7thHoney.Data.Config.Scene;
using March7thHoney.Data.Excel;
using March7thHoney.Database;
using March7thHoney.Database.Avatar;
using March7thHoney.Database.Lineup;
using March7thHoney.Database.Player;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Rogue;
using March7thHoney.GameServer.Game.Scene;
using March7thHoney.GameServer.Game.Scene.Entity;
using March7thHoney.GameServer.Server;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using March7thHoney.Util;
using LineupInfo = March7thHoney.Database.Lineup.LineupInfo;

// Standalone regression for the Simulated Universe Reviver (console prop 1002, cmd 1822/1853). It seeds a run
// lineup, the downed HP and the console prop directly, drives the real request handlers and captures outbound
// packets from an in-memory KCP conversation; no resource cache, network or client is used.

var repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
var scratch = Path.Combine(Path.GetTempPath(), "m7h-rogue-revive-regression-" + Guid.NewGuid().ToString("N"));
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
config.HttpServer.UseSSL = false;
config.GameServer.UsePacketEncryption = false;
config.ServerOption.EnableMission = false;
config.ServerOption.WelcomeMail.Enabled = false;
config.MuipServer.AdminKey = "local-rogue-revive-regression-only";
new DatabaseHelper().Initialize(startSaveThread: false);
ServerUtils.InitializeHandlers();
HandlerManager.Init();

// PlayerInstance.WireManagers validates activity catalogs. Seed the same minimum fixture used by the other
// standalone regressions; none of it participates in the checks below.
static void SeedActivityCatalogs()
{
    var b = GameData.B51RacingData;
    b.Cycles[1] = new B51RacingCycleExcel { ID = 1 };
    b.Cars[1] = new B51RacingCarExcel { ID = 1, Type = "Player", PartIDList = [1, 2, 3] };
    b.ChallengeCars[1] = new B51RacingChallengeCarExcel { ID = 1, PartIDList = [1, 2, 3] };
    b.Parts[1] = new B51RacingPartExcel { ID = 1, Type = B51RacingPartType.Head };
    b.Parts[2] = new B51RacingPartExcel { ID = 2, Type = B51RacingPartType.Engine };
    b.Parts[3] = new B51RacingPartExcel { ID = 3, Type = B51RacingPartType.RearWing };
    b.Drivers[1] = new B51RacingDriverExcel { ID = 1 };
    b.Paints[1] = new B51RacingLiveryExcel { ID = 1 };
    b.Matches[1] = new B51RacingMatchExcel { ID = 1, TrackIDList = [1] };
    b.Tracks[1] = new B51RacingTrackExcel { ID = 1, LittleGameConfig = "{}", TotalLap = 1 };
    b.RaidID = 1;
    b.UnlockSubMissionID = 1;
    b.MaxCarNumber = 1;
    b.ChallengeMatchIDs.Add(1);
    b.ChallengeDriverIDs.Add(1);
}
SeedActivityCatalogs();

var failures = new List<string>();
var checks = 0;
void Check(string name, bool pass)
{
    checks++;
    Console.WriteLine($"{(pass ? "PASS" : "FAIL")} {name}");
    if (!pass) failures.Add(name);
}

const int Hero = 8001;
const int Bailu = 1001;
const int Bronya = 1009;
const int ConsoleEntityId = 42;
const int WrongPropEntityId = 43;
const int ReviverPropId = 1002;

(CaptureTransport Transport, CaptureConnection Connection) AttachCapture(PlayerInstance player)
{
    var transport = new CaptureTransport();
    var conversation = new KcpConversation(new IPEndPoint(IPAddress.Loopback, 1), transport,
        new KcpConversationOptions());
    var connection = new CaptureConnection(conversation) { Player = player };
    player.Connection = connection;
    return (transport, connection);
}

static List<(ushort CmdId, byte[] Payload)> ParseFrames(IEnumerable<byte[]> frames)
{
    var packets = new List<(ushort, byte[])>();
    foreach (var frame in frames)
    {
        // BasePacket.BuildPacket writes a big-endian 9d74c714 / cmdId / reserved / length header.
        for (var i = 0; i <= frame.Length - 12; i++)
        {
            if (frame[i] != 0x9d || frame[i + 1] != 0x74 || frame[i + 2] != 0xc7 || frame[i + 3] != 0x14)
                continue;
            var cmdId = BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(i + 4, 2));
            var length = (int)BinaryPrimitives.ReadUInt32BigEndian(frame.AsSpan(i + 8, 4));
            if (length <= 0 || i + 12 + length > frame.Length) continue;
            packets.Add((cmdId, frame.AsSpan(i + 12, length).ToArray()));
        }
    }
    return packets;
}

async Task<List<(ushort CmdId, byte[] Payload)>> Send(CaptureConnection connection, CaptureTransport transport,
    int cmdId, IMessage request)
{
    var handler = HandlerManager.GetHandler(cmdId) ?? throw new InvalidOperationException($"Missing handler {cmdId}.");
    // A fresh KCP conversation per request keeps captured frames deterministic without a peer ACK loop.
    var localTransport = new CaptureTransport();
    using var localConversation = new KcpConversation(new IPEndPoint(IPAddress.Loopback, 1), localTransport,
        new KcpConversationOptions { NoDelay = true, UpdateInterval = 10, DisableCongestionControl = true, SendWindow = 128, ReceiveWindow = 128, SendQueueSize = 256, ReceiveQueueSize = 256 });
    var localPlayer = connection.Player!;
    var previousConnection = localPlayer.Connection;
    var localConnection = new CaptureConnection(localConversation) { Player = localPlayer };
    localPlayer.Connection = localConnection;
    await handler.OnHandle(localConnection, [], request.ToByteArray());
    await Task.Delay(350);
    localPlayer.Connection = previousConnection;
    var seen = new HashSet<string>();
    return ParseFrames(localTransport.Packets.ToArray())
        .Where(packet => seen.Add($"{packet.CmdId}:{Convert.ToHexString(packet.Payload)}")).ToList();
}

var player = new PlayerInstance(new PlayerData { Uid = 920_101, Name = "RR920101" }) { Uid = 920_101 };
await player.InitializeAsync();
var capture = AttachCapture(player);

var avatars = player.AvatarManager!.Data;
avatars.FormalAvatars.RemoveAll(avatar => avatar.BaseAvatarId is Hero or Bailu or Bronya);
foreach (var id in new[] { Hero, Bailu, Bronya })
    avatars.FormalAvatars.Add(new FormalAvatarInfo { BaseAvatarId = id, AvatarId = id, Level = 1 });

var lineups = player.LineupManager!.Data;
lineups.CurLineup = 0;
lineups.Lineups[0] = new LineupInfo
{
    Name = "",
    LineupType = 0,
    LeaderAvatarId = Hero,
    BaseAvatars = [new LineupAvatarInfo { BaseAvatarId = Hero }, new LineupAvatarInfo { BaseAvatarId = Bailu },
        new LineupAvatarInfo { BaseAvatarId = Bronya }],
    LineupData = lineups,
    AvatarData = avatars
};
player.LineupManager.SetExtraLineup(ExtraLineupType.LineupRogue, [Hero, Bailu, Bronya]);

var manager = player.RogueManager!;
var run = new RogueInstance
{
    AreaId = 110, MapId = 1, Status = RogueStatus.Doing, Coin = 200, BaseAvatarIds = [Hero, Bailu, Bronya]
};
typeof(RogueManager).GetProperty(nameof(RogueManager.RogueInstance))!.SetValue(manager, run);

var scene = new SceneInstance(player, new MazePlaneExcel { PlaneID = 1 }, 1, 1);
typeof(PlayerInstance).GetProperty(nameof(PlayerInstance.SceneInstance))!.SetValue(player, scene);
scene.Entities[ConsoleEntityId] = new EntityProp(scene, new MazePropExcel { ID = ReviverPropId },
    new GroupInfo { Id = 1 }, new PropInfo { ID = 1, PropID = ReviverPropId }) { EntityId = ConsoleEntityId };
scene.Entities[WrongPropEntityId] = new EntityProp(scene, new MazePropExcel { ID = 1001 },
    new GroupInfo { Id = 1 }, new PropInfo { ID = 2, PropID = 1001 }) { EntityId = WrongPropEntityId };

async Task<uint?> ShownHp(int avatarId)
{
    var frames = await Send(capture.Connection, capture.Transport, CmdIds.GetLineupAvatarDataCsReq,
        new GetLineupAvatarDataCsReq());
    var rsp = GetLineupAvatarDataScRsp.Parser.ParseFrom(
        frames.Single(frame => frame.CmdId == CmdIds.GetLineupAvatarDataScRsp).Payload);
    return rsp.AvatarDataList.FirstOrDefault(row => row.Id == (uint)avatarId)?.Hp;
}

async Task<ReviveRogueAvatarScRsp> Revive(int propEntityId, params int[] avatarIds)
{
    var req = new ReviveRogueAvatarCsReq { InteractedPropEntityId = (uint)propEntityId };
    req.NOEPBNMJFGL.AddRange(avatarIds.Select(id => (uint)id));
    var frames = await Send(capture.Connection, capture.Transport, CmdIds.ReviveRogueAvatarCsReq, req);
    return ReviveRogueAvatarScRsp.Parser.ParseFrom(
        frames.Single(frame => frame.CmdId == CmdIds.ReviveRogueAvatarScRsp).Payload);
}

int Hp(int id, bool extra) =>
    avatars.FormalAvatars.First(avatar => avatar.BaseAvatarId == id).GetCurHp(extra);

// 1. The client's revive-page query reports the run's separate HP, not the overworld HP (player log 08:24:16).
avatars.FormalAvatars.First(avatar => avatar.BaseAvatarId == Bailu).SetCurHp(0, true);
avatars.FormalAvatars.First(avatar => avatar.BaseAvatarId == Bronya).SetCurHp(0, true);
Check("the revive page sees downed extra-lineup avatars while overworld HP stays full",
    await ShownHp(Bailu) == 0 && await ShownHp(Bronya) == 0 && await ShownHp(Hero) == 10000 &&
    Hp(Bailu, false) == 10000 && Hp(Bronya, false) == 10000);

// 2. A bad console entity, an all-healthy selection or too few fragments changes nothing.
var noProp = await Revive(0, Bailu);
var wrongProp = await Revive(WrongPropEntityId, Bailu);
var healthy = await Revive(ConsoleEntityId, Hero);
run.Coin = 79;
var poor = await Revive(ConsoleEntityId, Bailu);
run.Coin = 200;
Check("a revive needs the Reviver prop, a downed avatar and 80 fragments per avatar",
    noProp.PLDKENJLKME != 0 && wrongProp.PLDKENJLKME != 0 && healthy.PLDKENJLKME != 0 &&
    poor.PLDKENJLKME == (uint)Retcode.RetRogueCoinNotEnough && run.Coin == 200 && Hp(Bailu, true) == 0);

// 3. Paying for two downed avatars takes 160 fragments, restores their run HP, and notifies coin + lineup.
var reqFrames = await Send(capture.Connection, capture.Transport, CmdIds.ReviveRogueAvatarCsReq,
    new ReviveRogueAvatarCsReq { InteractedPropEntityId = ConsoleEntityId, NOEPBNMJFGL = { Bailu, Bronya, Hero } });
var paid = ReviveRogueAvatarScRsp.Parser.ParseFrom(
    reqFrames.Single(frame => frame.CmdId == CmdIds.ReviveRogueAvatarScRsp).Payload);
var coinSync = reqFrames.Where(frame => frame.CmdId == CmdIds.SyncRogueVirtualItemInfoScNotify)
    .Select(frame => SyncRogueVirtualItemInfoScNotify.Parser.ParseFrom(frame.Payload).NIKDPODBIEF.LKHAIEIDAJL)
    .LastOrDefault();
var lineupSync = reqFrames.Where(frame => frame.CmdId == CmdIds.SyncLineupNotify)
    .Select(frame => SyncLineupNotify.Parser.ParseFrom(frame.Payload).Lineup)
    .LastOrDefault();
Check("a paid revive restores full run HP, takes 80 per avatar and syncs coin and lineup",
    paid.PLDKENJLKME == 0 && run.Coin == 40 && Hp(Bailu, true) == 10000 && Hp(Bronya, true) == 10000 &&
    await ShownHp(Bailu) == 10000 && await ShownHp(Bronya) == 10000 &&
    paid.PHNAANFIFGB.LNIEFKBMIPD.ItemList.Single().PileItem is { ItemId: 31, ItemNum: 80 } &&
    coinSync == 40 &&
    lineupSync?.AvatarList.ToDictionary(avatar => avatar.Id, avatar => avatar.Hp)
        .GetValueOrDefault((uint)Bailu) == 10000);
Check("the response reports the next revive price and a repeat request is refused",
    paid.PHNAANFIFGB.LNIEFKBMIPD.ItemList.Single().PileItem is { ItemId: 31, ItemNum: 80 } &&
    (await Revive(ConsoleEntityId, Bailu)).PLDKENJLKME != 0 && run.Coin == 40);

// 4. With missions on the console needs the Reviver talent (7); with missions off every run has it.
avatars.FormalAvatars.First(avatar => avatar.BaseAvatarId == Bailu).SetCurHp(0, true);
run.Coin = 200;
player.MissionManager!.Data.EnableMissionOverride = true;
manager.RogueData.Talents.Remove(7);
var untalented = await Revive(ConsoleEntityId, Bailu);
manager.RogueData.Talents.Add(7);
var talented = await Revive(ConsoleEntityId, Bailu);
player.MissionManager.Data.EnableMissionOverride = false;
Check("with missions on the Reviver requires its Ability Tree talent",
    untalented.PLDKENJLKME != 0 && talented.PLDKENJLKME == 0 && run.Coin == 120 && Hp(Bailu, true) == 10000);

Console.WriteLine($"Rogue revive regression checks: {checks}, failures: {failures.Count}");
foreach (var failure in failures) Console.WriteLine("FAILED: " + failure);
capture.Connection.DisposeConversation();
Environment.ExitCode = failures.Count == 0 ? 0 : 1;

sealed class CaptureTransport : IKcpTransport
{
    public List<byte[]> Packets { get; } = [];

    public ValueTask SendPacketAsync(Memory<byte> packet, IPEndPoint remoteEndpoint,
        CancellationToken cancellationToken)
    {
        Packets.Add(packet.ToArray());
        return ValueTask.CompletedTask;
    }
}

sealed class CaptureConnection : Connection
{
    private readonly KcpConversation _conversation;

    public CaptureConnection(KcpConversation conversation)
        : base(conversation, new IPEndPoint(IPAddress.Loopback, 1))
    {
        _conversation = conversation;
    }

    public override void Start()
    {
    }

    public void DisposeConversation() => _conversation.Dispose();
}
