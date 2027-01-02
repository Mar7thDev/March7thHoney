using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;
using March7thHoney.Data;
using March7thHoney.Data.Config;
using March7thHoney.Data.Config.Task;
using March7thHoney.Data.Excel;
using March7thHoney.Database;
using March7thHoney.Database.Player;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Rogue;
using March7thHoney.GameServer.Game.RogueCommon;
using March7thHoney.GameServer.Server;
using March7thHoney.GameServer.Server.Packet.Recv.Rogue;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using March7thHoney.Util;
using Google.Protobuf;

// Standalone, resource-free regression for Simulated Universe Pause & Save (QuitRogueCsReq).
//
// The 4.8 client senders are RPG.Client.RogueModule.QuitCurrentRogue() (in-run Quit: QuitRogueCsReq with the
// current area_id) and RPG.Client.RogueModule.QuitRogue() (lobby Give Up: area_id 0). SyncRogueStatusScNotify
// with RogueStatus_Finish makes the client send LeaveRogueCsReq, settling and discarding the run. This checks
// the emitted packets, the saved run blob and its resurrection from the database without Resource.bin.

var repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
var scratch = Path.Combine(Path.GetTempPath(), "m7h-rogue-pause-regression-" + Guid.NewGuid().ToString("N"));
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
config.MuipServer.AdminKey = "local-rogue-pause-regression-only";
new DatabaseHelper().Initialize(startSaveThread: false);
ServerUtils.InitializeHandlers();

// PlayerInstance.WireManagers validates activity catalogs. Seed the same minimum fixture as the other
// resource-free regressions; none of it participates in the checks below.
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
// Area 120 for the lobby overview's IsDoing row; no map or room tables are needed by these checks.
GameData.RogueAreaConfigData[120] = new RogueAreaConfigExcel { RogueAreaID = 120, AreaProgress = 2, Difficulty = 1 };

var failures = new List<string>();
var checks = 0;
void Check(string name, bool pass)
{
    checks++;
    Console.WriteLine($"{(pass ? "PASS" : "FAIL")} {name}");
    if (!pass) failures.Add(name);
}

// Two in-memory KCP peers provide real ACKs so multi-packet replies flush without sockets.
var outbound = new LoopbackKcpTransport();
var inbound = new LoopbackKcpTransport();
var endpoint = new IPEndPoint(IPAddress.Loopback, 60009);
var options = new KcpConversationOptions
{
    NoDelay = true, UpdateInterval = 10, DisableCongestionControl = true,
    SendWindow = 128, ReceiveWindow = 128, SendQueueSize = 256, ReceiveQueueSize = 256
};
using var serverPeer = new KcpConversation(endpoint, outbound, options);
using var clientPeer = new KcpConversation(endpoint, inbound, options);
outbound.Peer = clientPeer;
inbound.Peer = serverPeer;
outbound.Start();
inbound.Start();

void AttachCapture(PlayerInstance player) => player.Connection = new CaptureConnection(serverPeer) { Player = player };

async Task<List<(ushort CmdId, byte[] Payload)>> Drain(PlayerInstance player)
{
    await player.SendPacket(new BasePacket(ushort.MaxValue)); // deterministic end-of-batch marker
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    var buffer = new byte[March7thHoneyConnection.MaxPacketBytes];
    var packets = new List<(ushort, byte[])>();
    while (true)
    {
        var received = await clientPeer.ReceiveAsync(buffer, timeout.Token);
        if (received.TransportClosed || received.BytesReceived < 16)
            throw new InvalidDataException("Rogue Pause & Save regression did not receive a complete game packet.");
        var cmdId = BinaryPrimitives.ReadUInt16BigEndian(buffer.AsSpan(4));
        if (cmdId == ushort.MaxValue) return packets;
        var length = (int)BinaryPrimitives.ReadUInt32BigEndian(buffer.AsSpan(8));
        if (length > 0 && 12 + length <= received.BytesReceived)
            packets.Add((cmdId, buffer.AsSpan(12, length).ToArray()));
    }
}

async Task<(PlayerInstance Player, RogueInstance Run)> NewPausedRun(int uid, bool isWin = false)
{
    var player = new PlayerInstance(new PlayerData { Uid = uid, Name = $"RP{uid}" }) { Uid = uid };
    await player.InitializeAsync();
    var run = new RogueInstance
    {
        AreaId = 120,
        MapId = 200,
        AeonId = 1,
        Status = RogueStatus.Doing,
        IsWin = isWin,
        CurrentSiteId = 1,
        StartSiteId = 1,
        Coin = 50,
        ActionSeq = 1,
        BaseAvatarIds = [1001, 1002]
    };
    run.Rooms[1] = new RogueRoomData { SiteId = 1, RoomId = 20001, Status = RogueRoomStatus.Play };
    typeof(RogueManager).GetProperty(nameof(RogueManager.RogueInstance))!.SetValue(player.RogueManager, run);
    player.RogueManager!.PauseRogue();
    AttachCapture(player);
    return (player, run);
}

// 1. Pause & Save (non-zero area_id) keeps the run Doing and never sends the Finish status that triggers
//    the client's LeaveRogueCsReq settlement.
{
    var (player, run) = await NewPausedRun(930_001);
    var manager = player.RogueManager!;
    var finishCntBefore = manager.RogueData.FinishCnt;
    await new HandlerQuitRogueCsReq().OnHandle(player.Connection!, [],
        new QuitRogueCsReq { AreaId = (uint)run.AreaId }.ToByteArray());
    var sent = await Drain(player);
    var status = sent.Where(frame => frame.CmdId == CmdIds.SyncRogueStatusScNotify)
        .Select(frame => SyncRogueStatusScNotify.Parser.ParseFrom(frame.Payload)).SingleOrDefault();
    var rsp = sent.Where(frame => frame.CmdId == CmdIds.QuitRogueScRsp)
        .Select(frame => QuitRogueScRsp.Parser.ParseFrom(frame.Payload)).SingleOrDefault();

    Check("Pause & Save keeps the run Doing and saved",
        ReferenceEquals(manager.RogueInstance, run) && run.Status == RogueStatus.Doing &&
        !run.IsWin && manager.RogueData.FinishCnt == finishCntBefore &&
        manager.RogueData.RunBlob != null);
    Check("Pause & Save answers with Doing status and no finish settlement",
        status?.Status == RogueStatus.Doing &&
        rsp?.RogueGameInfo?.CFDIKLBINHK?.Status == RogueStatus.Doing &&
        sent.All(frame => frame.CmdId != CmdIds.SyncRogueFinishScNotify));

    // The client's Continue button reads area IsDoing (Doing/Pending) and CurrentStatus from RogueGameInfo.
    var info = manager.BuildRogueGameInfo();
    var area = info.LFLCDNGALME.ACLKMFCDMED.OJGOAOPLMLB.Single(row => row.AreaId == (uint)run.AreaId);
    Check("the lobby overview still advertises an active run for Continue",
        area.NHDLEFAAPOB == RogueStatus.Doing && area.MapId == (uint)run.MapId &&
        info.CFDIKLBINHK?.Status == RogueStatus.Doing &&
        info.CFDIKLBINHK.COOOMDKGODF?.ANHDBMOPGDC == (uint)run.CurrentSiteId);

    // Repeating the same Pause & Save is idempotent.
    await new HandlerQuitRogueCsReq().OnHandle(player.Connection!, [],
        new QuitRogueCsReq { AreaId = (uint)run.AreaId }.ToByteArray());
    var repeat = await Drain(player);
    Check("repeated Pause & Save never finishes the run",
        run.Status == RogueStatus.Doing &&
        repeat.Where(frame => frame.CmdId == CmdIds.SyncRogueStatusScNotify)
            .All(frame => SyncRogueStatusScNotify.Parser.ParseFrom(frame.Payload).Status == RogueStatus.Doing) &&
        repeat.All(frame => frame.CmdId != CmdIds.SyncRogueFinishScNotify));

    Check("the saved blob round-trips the paused run",
        RogueRunBlob.TryLoad<RogueInstance>(manager.RogueData.RunBlob, out var loaded) &&
        loaded is { Status: RogueStatus.Doing, IsWin: false, AreaId: 120, CurrentSiteId: 1 } &&
        loaded.Rooms[1].Status == RogueRoomStatus.Play &&
        loaded.BaseAvatarIds.SequenceEqual(run.BaseAvatarIds));

    DatabaseHelper.Instance!.SaveDatabase();
    var relog = new PlayerInstance(new PlayerData { Uid = player.Uid, Name = player.Data.Name }) { Uid = player.Uid };
    await relog.InitializeAsync();
    Check("a paused run resurrects from the database on relogin",
        relog.RogueManager!.RogueInstance is { Status: RogueStatus.Doing, IsWin: false } restored &&
        restored.AreaId == run.AreaId && restored.MapId == run.MapId &&
        restored.CurrentSiteId == run.CurrentSiteId &&
        restored.Rooms[1].Status == RogueRoomStatus.Play);
}

// 2. Give Up (area_id 0) still ends the run with a Finish status so the client settles it.
{
    var (player, run) = await NewPausedRun(930_002);
    await new HandlerQuitRogueCsReq().OnHandle(player.Connection!, [], new QuitRogueCsReq().ToByteArray());
    var sent = await Drain(player);
    var status = sent.Where(frame => frame.CmdId == CmdIds.SyncRogueStatusScNotify)
        .Select(frame => SyncRogueStatusScNotify.Parser.ParseFrom(frame.Payload)).SingleOrDefault();
    var rsp = sent.Where(frame => frame.CmdId == CmdIds.QuitRogueScRsp)
        .Select(frame => QuitRogueScRsp.Parser.ParseFrom(frame.Payload)).SingleOrDefault();
    Check("Give Up without an area_id finishes the run for settlement",
        run.Status == RogueStatus.Finish && status?.Status == RogueStatus.Finish &&
        rsp?.RogueGameInfo?.CFDIKLBINHK?.Status == RogueStatus.Finish);
}

// 3. A won but unsettled run still finishes on QuitRogueCsReq even with an area_id, preserving the
//    existing victory-settlement path.
{
    var (player, run) = await NewPausedRun(930_003, isWin: true);
    await new HandlerQuitRogueCsReq().OnHandle(player.Connection!, [],
        new QuitRogueCsReq { AreaId = (uint)run.AreaId }.ToByteArray());
    var sent = await Drain(player);
    Check("a won run still reports Finish so its settlement continues",
        run.Status == RogueStatus.Finish &&
        sent.Any(frame => frame.CmdId == CmdIds.SyncRogueStatusScNotify &&
            SyncRogueStatusScNotify.Parser.ParseFrom(frame.Payload).Status == RogueStatus.Finish));
}

outbound.StopAsync().GetAwaiter().GetResult();
inbound.StopAsync().GetAwaiter().GetResult();
Console.WriteLine($"Rogue Pause & Save regression checks: {checks}, failures: {failures.Count}");
foreach (var failure in failures) Console.WriteLine("FAILED: " + failure);
Environment.ExitCode = failures.Count == 0 ? 0 : 1;

sealed class CaptureConnection(KcpConversation conversation) : Connection(conversation, new IPEndPoint(IPAddress.Loopback, 60009))
{
    public override void Start()
    {
    }
}

sealed class LoopbackKcpTransport : IKcpTransport
{
    private readonly Channel<UdpReceiveResult> packets = Channel.CreateUnbounded<UdpReceiveResult>();
    private Task? pump;
    public KcpConversation? Peer { get; set; }

    public void Start() => pump = Task.Run(async () =>
    {
        await foreach (var packet in packets.Reader.ReadAllAsync())
            await Peer!.InputPakcetAsync(packet);
    });

    public async Task StopAsync()
    {
        packets.Writer.TryComplete();
        if (pump != null) await pump.WaitAsync(TimeSpan.FromSeconds(5));
    }

    public ValueTask SendPacketAsync(Memory<byte> packet, IPEndPoint remoteEndpoint,
        CancellationToken cancellationToken)
    {
        packets.Writer.TryWrite(new UdpReceiveResult(packet.ToArray(), remoteEndpoint));
        return ValueTask.CompletedTask;
    }
}
