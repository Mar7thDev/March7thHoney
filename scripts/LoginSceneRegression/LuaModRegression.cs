using March7thHoney.Data;
using March7thHoney.Enums.Scene;
using March7thHoney.GameServer.Game.LuaMod;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Internationalization;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using March7thHoney.Util;

/// <summary>
///     The bundled Lua mods on a server for everybody: where a fight may start, what a request leaves behind, and how
///     often a client that does not answer gets the scripts again.
/// </summary>
internal static class LuaModRegression
{
    // Event and boss of Config/Mods/arena/mod.lua.
    private const int ArenaEvent = 103203;
    private const int Cocolia = 1004010;

    public static async Task Run(string repository, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        if (!GameData.StageConfigData.ContainsKey(ArenaEvent) || !GameData.MonsterConfigData.ContainsKey(Cocolia))
        {
            Console.WriteLine("SKIP Lua mod fights require the arena stage and its boss in the resource cache.");
            return;
        }

        var config = ConfigManager.Config;
        var (configPath, publicBaseUrl) = (config.Path.ConfigPath, config.HttpServer.PublicBaseUrl);
        var player = new PlayerInstance(650171);
        try
        {
            config.Path.ConfigPath = Path.Combine(repository, "Config");
            config.HttpServer.PublicBaseUrl = "https://sr.example.test:12351/";
            check("the bundled Lua mods load without an error", (await LuaModEngine.ReloadAsync()).Count == 0);

            await player.InitializeAsync();
            var connection = new ProbeConnection(peer) { Player = player };
            player.Connection = connection;
            var battles = player.BattleManager ?? throw new InvalidOperationException("Missing battle manager.");
            await capture(async () => await player.AvatarManager!.AddAvatar(1001, false, false));
            await capture(async () => await player.EnterScene(PlayerInstance.DefaultSpawnEntryId, 0, false));
            var scene = player.SceneInstance ?? throw new InvalidOperationException("Missing scene.");
            var overworld = scene.GameModeType;

            async Task<string> Mod(string name, params string[] args)
            {
                var replies = new List<string>();
                await capture(() => LuaModEngine.RunCommandAsync(name, player, args, text =>
                {
                    replies.Add(text);
                    return ValueTask.CompletedTask;
                }));
                return string.Join("\n", replies);
            }
            Task<string> Boss(params string[] options) => Mod("boss", [$"{Cocolia}", "vs", "1001", .. options]);
            async Task<bool> Refused(string reason, params string[] options) =>
                await Boss(options) == I18NManager.Translate(reason) && battles.PendingLuaFight == null;
            async Task<uint> EnterStage(int eventId)
            {
                var frames = await capture(async () => await battles.StartStage(eventId));
                return SceneEnterStageScRsp.Parser.ParseFrom(
                    frames.Single(frame => frame.Id == CmdIds.SceneEnterStageScRsp).Body).Retcode;
            }
            string Lua(IEnumerable<(ushort Id, byte[] Body)> frames) => string.Join('\n', frames
                .Where(frame => frame.Id == CmdIds.ClientDownloadDataScNotify)
                .Select(frame => ClientDownloadDataScNotify.Parser.ParseFrom(frame.Body).DownloadData.Data.ToStringUtf8()));
            LuaFight Request(TimeSpan age) =>
                new() { ModId = "arena", EventId = ArenaEvent, RequestedAt = DateTime.UtcNow - age };
            async Task<bool> Announced() => Lua(await capture(() => LuaModEngine.OnBattleEndAsync(player,
                    player.BattleInstance ?? throw new InvalidOperationException("Missing battle."),
                    new PVEBattleResultCsReq { EndStatus = BattleEndStatus.BattleEndWin })))
                .Contains("arena_result", StringComparison.Ordinal);

            // Runs and challenges settle every battle won inside them.
            GameModeTypeEnum[] open = [GameModeTypeEnum.Town, GameModeTypeEnum.Maze, GameModeTypeEnum.Train, GameModeTypeEnum.TownRoom];
            var leaks = new List<GameModeTypeEnum>();
            foreach (var mode in Enum.GetValues<GameModeTypeEnum>().Except(open))
            {
                scene.GameModeType = mode;
                if (!await Refused("Game.Command.Mod.FightOverworldOnly")) leaks.Add(mode);
                battles.PendingLuaFight = null;
            }
            scene.GameModeType = overworld;
            check($"a mod fight is refused in every scene that is not the overworld (accepted: {string.Join(", ", leaks)})",
                leaks.Count == 0);
            player.RaidManager!.Data.CurRaidId = 1;
            check("a mod fight is refused while a raid is running", await Refused("Game.Command.Mod.FightOverworldOnly"));
            player.RaidManager.Data.CurRaidId = 0;

            string Range(string reason, int max) => I18NManager.Translate(reason, max.ToString());
            var levelRange = Range("Game.Command.Mod.FightLevelRange", LuaModEngine.MaxFightLevel);
            var hpRange = Range("Game.Command.Mod.FightHpRange", LuaModEngine.MaxFightHp);
            var limits = true;
            foreach (var option in new[] { "lv=0", "lv=-5", "lv=101", "lv=80.5", "lv=abc", "lv=", "lv=99999999999999999999" })
                limits &= await Boss(option) == levelRange && battles.PendingLuaFight == null;
            foreach (var option in new[] { "hp=0", "hp=-1", "hp=1000000001", "hp=99999999999999999999" })
                limits &= await Boss(option) == hpRange && battles.PendingLuaFight == null;
            check("a level or health outside the limits is refused with the accepted range", limits);
            check("the highest level and health are accepted",
                await Boss($"lv={LuaModEngine.MaxFightLevel}", $"hp={LuaModEngine.MaxFightHp}") == "" &&
                battles.PendingLuaFight is { Level: LuaModEngine.MaxFightLevel, Hp: LuaModEngine.MaxFightHp });

            check("an unknown monster or avatar is refused, 0 included",
                await Mod("boss", "0") == Range("Game.Command.Mod.FightUnknownMonster", 0) &&
                await Mod("boss", $"{Cocolia}", "vs", "0") == Range("Game.Command.Mod.FightMissingAvatar", 0) &&
                await Mod("avatars", "1001", "vs", "0") == Range("Game.Command.Mod.FightMissingAvatar", 0));

            check("a stage that does not start drops the request",
                await EnterStage(1) != 0 && player.BattleInstance == null && battles.PendingLuaFight == null);
            await Boss();
            scene.GameModeType = GameModeTypeEnum.TournRogue;
            var movedAway = await EnterStage(ArenaEvent);
            scene.GameModeType = overworld;
            check("a fight asked for in the overworld does not start in a run entered since",
                movedAway != 0 && player.BattleInstance == null && battles.PendingLuaFight == null);
            battles.PendingLuaFight = Request(TimeSpan.FromMinutes(2));
            check("a request older than a minute does not take over the event's own battle",
                await EnterStage(ArenaEvent) == 0 && player.BattleInstance is { LuaFight: null });
            player.BattleInstance = null;
            check("the event's own battle is an ordinary one after a fight that did not start",
                await EnterStage(ArenaEvent) == 0 &&
                player.BattleInstance is { LuaFight: null, CustomWaves: null, CustomLevel: 0 } && !await Announced());
            check("a mod fight is refused during a battle", await Refused("Game.Command.Mod.FightInBattle"));
            player.BattleInstance = null;

            // The scripts and the address they answer to.
            var session = connection.ClientLua;
            var login = Lua(await capture(() => LuaModEngine.SendClientModsAsync(player)));
            check("the client scripts report to the public base URL",
                login.Contains("M7.report_url=\"https://sr.example.test:12351/lua/report\"", StringComparison.Ordinal));
            async Task<bool> Resent(TimeSpan since)
            {
                session.ModsSentAt = DateTime.UtcNow - since;
                return Lua(await capture(() => LuaModEngine.ResendUnconfirmedAsync(player))).Length > 0;
            }
            var hour = TimeSpan.FromHours(1);

            check("an accepted request starts the mod's fight with its boss, level and health",
                await Boss("lv=60", "hp=5000000") == "" && !await Resent(hour) && await EnterStage(ArenaEvent) == 0 &&
                player.BattleInstance is { LuaFight.Tag: "boss", CustomLevel: 60, CustomHp: 5_000_000 } fight &&
                fight.CustomWaves?.Single().Single() == Cocolia && battles.PendingLuaFight == null);
            check("the scripts are not sent again during a mod fight", !await Resent(hour) && session.ModResends == 0);
            check("the winner of a mod fight is announced", await Announced());
            player.BattleInstance = null;
            await Boss();
            await EnterStage(ArenaEvent);
            await Mod("stop");
            check("a fight left with /mod stop has no winner", !await Announced());
            player.BattleInstance = null;

            check("the scripts are sent again after five seconds and then after twice the time",
                !await Resent(TimeSpan.FromSeconds(4)) && await Resent(TimeSpan.FromSeconds(6)) &&
                !await Resent(TimeSpan.FromSeconds(9)) && await Resent(TimeSpan.FromSeconds(11)));
            check("a client that is still loading never waits longer than half a minute for the next resend",
                await Resent(TimeSpan.FromSeconds(21)) && !await Resent(TimeSpan.FromSeconds(29)) &&
                await Resent(TimeSpan.FromSeconds(31)) && await Resent(TimeSpan.FromSeconds(31)));
            var resends = session.ModResends;
            while (resends <= LuaModEngine.MaxModResends && await Resent(TimeSpan.FromSeconds(31))) resends++;
            check("a client that never confirms the scripts stops getting them",
                resends == LuaModEngine.MaxModResends && session.ModsSentAt == null);
            await capture(() => LuaModEngine.SendClientModsAsync(player));
            check("a new login or reload starts the resends over", session.ModResends == 0 && await Resent(hour));
            battles.PendingLuaFight = Request(TimeSpan.FromSeconds(5));
            var held = !await Resent(hour);
            battles.PendingLuaFight = Request(TimeSpan.FromSeconds(20));
            check("a fight that a client without the scripts did not start holds the resends back only briefly",
                held && await Resent(hour));
            battles.PendingLuaFight = null;
            session.HasModForms = true;
            check("a client that confirmed the scripts does not get them again", !await Resent(hour));
        }
        finally
        {
            player.Connection = null;
            (config.Path.ConfigPath, config.HttpServer.PublicBaseUrl) = (configPath, publicBaseUrl);
            await LuaModEngine.ReloadAsync(); // The other cases run without mods.
        }
    }
}
