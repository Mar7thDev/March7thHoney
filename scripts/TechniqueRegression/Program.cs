using System.Buffers.Binary;
using System.Net;
using March7thHoney.Data;
using March7thHoney.Data.Config;
using March7thHoney.Data.Config.AdventureAbility;
using March7thHoney.Data.Config.SummonUnit;
using March7thHoney.Data.Config.Task;
using March7thHoney.Data.Excel;
using March7thHoney.Database;
using March7thHoney.Database.Avatar;
using March7thHoney.Database.Lineup;
using March7thHoney.Database.Player;
using March7thHoney.GameServer.Game.Battle;
using March7thHoney.GameServer.Game.LevelTasks.AvatarTask;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Scene;
using March7thHoney.GameServer.Server;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using March7thHoney.Util;
using LineupInfo = March7thHoney.Database.Lineup.LineupInfo;

// Standalone regression for overworld technique tasks that change the team's state.
//
// The Destruction Trailblazer's technique (skills 800107/800207) runs AdventureModifyTeamPlayerHP from the
// OnStart list of its MazeSkill ability. Ability tasks are dispatched by the name of their configured type, so
// the task is driven through AbilityLevelTask.TriggerTask exactly as a cast would. No Resource.bin and no real
// network: avatars and the lineup are seeded directly, and outbound packets are captured from a KCP conversation
// backed by an in-memory transport. Client rendering of the healed HP is not verified here.

var repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
var scratch = Path.Combine(Path.GetTempPath(), "m7h-technique-regression-" + Guid.NewGuid().ToString("N"));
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
config.MuipServer.AdminKey = "local-technique-regression-only";
new DatabaseHelper().Initialize(startSaveThread: false);
ServerUtils.InitializeHandlers();

// PlayerInstance.WireManagers validates activity catalogs. Seed the same minimum fixture used by the
// other standalone regressions; none of it participates in the checks below.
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

const int Wounded = 1001;
const int NearlyFull = 1002;
const int Downed = 1003;

// Seeds three formal avatars in the current normal lineup with the given HP (1/10000 of max HP).
async Task<(PlayerInstance Player, AvatarSceneInfo Caster)> NewPlayer(int uid, int woundedHp, int nearlyFullHp,
    int downedHp)
{
    var player = new PlayerInstance(new PlayerData { Uid = uid, Name = $"TQ{uid}" }) { Uid = uid };
    await player.InitializeAsync();
    var avatars = player.AvatarManager!.Data;
    avatars.FormalAvatars.RemoveAll(avatar => avatar.BaseAvatarId is Wounded or NearlyFull or Downed);
    foreach (var (id, hp) in new[] { (Wounded, woundedHp), (NearlyFull, nearlyFullHp), (Downed, downedHp) })
    {
        var avatar = new FormalAvatarInfo { BaseAvatarId = id, AvatarId = id, Level = 1 };
        avatar.SetCurHp(hp, false);
        avatars.FormalAvatars.Add(avatar);
    }

    var lineups = player.LineupManager!.Data;
    lineups.CurExtraLineup = -1;
    lineups.CurLineup = 0;
    lineups.Lineups[0] = new LineupInfo
    {
        Name = "",
        LineupType = 0,
        LeaderAvatarId = Wounded,
        BaseAvatars =
        [
            new LineupAvatarInfo { BaseAvatarId = Wounded },
            new LineupAvatarInfo { BaseAvatarId = NearlyFull },
            new LineupAvatarInfo { BaseAvatarId = Downed }
        ],
        LineupData = lineups,
        AvatarData = avatars
    };

    var caster = new AvatarSceneInfo(avatars.FormalAvatars.First(avatar => avatar.BaseAvatarId == Wounded),
        AvatarType.AvatarFormalType, player);
    return (player, caster);
}

int Hp(PlayerInstance player, int avatarId) =>
    player.AvatarManager!.Data.FormalAvatars.First(avatar => avatar.BaseAvatarId == avatarId).GetCurHp(false);

// Drives the task through the name-based dispatch a MazeSkill cast uses.
async Task CastTeamHeal(PlayerInstance player, AvatarSceneInfo caster)
{
    var task = new UnknownTaskConfigInfo { Type = "RPG.GameCore.AdventureModifyTeamPlayerHP" };
    await player.TaskManager!.AbilityLevelTask.TriggerTask(new AbilityLevelParam(
        new AdventureAbilityConfigListInfo(), task, caster, [], new SceneCastSkillCsReq(), null));
}

// A KCP conversation needs peer ACKs to keep flushing new segments, so every observed send gets its own
// fresh conversation; nothing depends on retransmit/window state from an earlier check.
(CaptureTransport Transport, CaptureConnection Connection) AttachCapture(PlayerInstance player)
{
    var transport = new CaptureTransport();
    var conversation = new KcpConversation(new IPEndPoint(IPAddress.Loopback, 1), transport,
        new KcpConversationOptions());
    var connection = new CaptureConnection(conversation);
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

// The KCP update timer flushes queued sends every 100 ms; wait slightly longer before draining. Without peer ACKs
// the conversation retransmits frames, so duplicates are dropped inside this one drain.
async Task<List<(ushort CmdId, byte[] Payload)>> Drain(CaptureTransport transport)
{
    await Task.Delay(300);
    var seen = new HashSet<string>();
    var frames = transport.Packets.ToArray();
    transport.Packets.Clear();
    return ParseFrames(frames).Where(packet => seen.Add($"{packet.CmdId}:{Convert.ToHexString(packet.Payload)}"))
        .ToList();
}

// 1. The technique heals every living ally by 15% of max HP, caps at full HP and does not revive.
{
    var (player, caster) = await NewPlayer(920_001, 5000, 9000, 0);
    var capture = AttachCapture(player);
    await CastTeamHeal(player, caster);
    var sent = await Drain(capture.Transport);
    capture.Connection.DisposeConversation();

    Check("a wounded ally recovers 15% of max HP", Hp(player, Wounded) == 6500);
    Check("an ally near full HP is capped at full HP", Hp(player, NearlyFull) == 10000);
    Check("a downed ally is not revived", Hp(player, Downed) == 0);

    var syncs = sent.Where(packet => packet.CmdId == CmdIds.SyncLineupNotify).ToList();
    Check("the healed lineup is synced to the client once", syncs.Count == 1);
    var hpById = syncs.Count == 1
        ? SyncLineupNotify.Parser.ParseFrom(syncs[0].Payload).Lineup.AvatarList.ToDictionary(a => a.Id, a => a.Hp)
        : new Dictionary<uint, uint>();
    Check("the lineup sync carries the healed HP",
        hpById.GetValueOrDefault((uint)Wounded) == 6500 && hpById.GetValueOrDefault((uint)NearlyFull) == 10000 &&
        hpById.GetValueOrDefault((uint)Downed, uint.MaxValue) == 0);
}

// 2. With nothing to heal the cast changes nothing and sends no lineup sync.
{
    var (player, caster) = await NewPlayer(920_002, 10000, 10000, 0);
    var capture = AttachCapture(player);
    await CastTeamHeal(player, caster);
    var sent = await Drain(capture.Transport);
    capture.Connection.DisposeConversation();

    Check("a team at full HP stays unchanged",
        Hp(player, Wounded) == 10000 && Hp(player, NearlyFull) == 10000 && Hp(player, Downed) == 0);
    Check("a team at full HP gets no lineup sync", sent.All(packet => packet.CmdId != CmdIds.SyncLineupNotify));
}

// 3. Buffs that freeze enemies are never backfilled onto the caster, even when the modifier definition is missing.
{
    const int FreezeBuff = 990102;
    MazeBuffExcel Buff(int id, string modifier, string useType) =>
        new() { ID = id, Lv = 1, ModifierName = modifier, UseType = useType };
    GameData.AdventureModifierData["Regression_TimeLock"] = new AdventureModifierConfig
        { BehaviorFlagList = ["TimeLock"] };
    GameData.AdventureModifierData["Regression_Debuff"] = new AdventureModifierConfig
        { BehaviorFlagList = ["Debuff"] };
    GameData.SummonUnitDataData[99012] = new SummonUnitDataExcel
    {
        ID = 99012,
        ConfigInfo = new SummonUnitConfigInfo
        {
            TriggerConfig = new SummonUnitTriggerConfigInfo
            {
                CustomTriggers =
                [
                    new UnitCustomTriggerConfigInfo { OnTriggerEnter = [new AddMazeBuff { ID = FreezeBuff }] }
                ]
            }
        }
    };

    Check("a TimeLock buff is kept off the caster",
        SceneSkillManager.IsEnemyTimeStopBuff(Buff(FreezeBuff, "Regression_TimeLock", "SummonUnit")));
    Check("a field-trigger buff without a modifier definition is kept off the caster",
        SceneSkillManager.IsEnemyTimeStopBuff(Buff(FreezeBuff, "Regression_Missing", "SummonUnit")));
    Check("a field-trigger buff whose modifier does not stop time is still backfilled",
        !SceneSkillManager.IsEnemyTimeStopBuff(Buff(FreezeBuff, "Regression_Debuff", "SummonUnit")));
    Check("a battle buff without a modifier definition is still backfilled",
        !SceneSkillManager.IsEnemyTimeStopBuff(Buff(FreezeBuff, "Regression_Missing", "AddBattleBuff")));
    Check("a summon buff that no trigger delivers is still backfilled",
        !SceneSkillManager.IsEnemyTimeStopBuff(Buff(990103, "Regression_Missing", "SummonUnit")));
}

Console.WriteLine($"Technique regression checks: {checks}, failures: {failures.Count}");
foreach (var failure in failures) Console.WriteLine("FAILED: " + failure);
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
