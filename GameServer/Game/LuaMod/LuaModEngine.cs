using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Lua;
using Lua.Standard;
using March7thHoney.Data;
using March7thHoney.Data.Avatar;
using March7thHoney.Database;
using March7thHoney.Database.Avatar;
using March7thHoney.Enums.Avatar;
using March7thHoney.GameServer.Game.Battle;
using March7thHoney.GameServer.Game.Lineup;
using March7thHoney.GameServer.Server;
using March7thHoney.GameServer.Server.Packet.Send.PlayerSync;
using March7thHoney.Internationalization;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.LuaMod;

/// <summary>
///     The Lua layer for gameplay mods. Every folder under Config/Mods holds a server script (mod.lua) and any number
///     of client scripts (*.client.lua). Server scripts register event handlers, commands, enhancement forms and
///     ExRanks; client scripts are pushed after login on top of runtime.client.lua, which undoes a mod's changes
///     before it loads the mod again. <see cref="ReloadAsync" /> therefore replaces everything without a restart.
/// </summary>
/// <remarks>A LuaState is not thread-safe, so every entry into Lua goes through <see cref="Gate" />.</remarks>
public static class LuaModEngine
{
    // The forms script needs the runtime, so the order matters.
    private static readonly string[] RuntimeFiles = ["runtime.client.lua", "forms.client.lua"];
    private const string ReadyReport = "ready";

    // The first resend comes after five seconds and every further one after twice the time, but at the latest after half
    // a minute: a client that loads slowly takes no script until it is done, and then waits for the next resend. After
    // about five minutes in all, a client that has not answered cannot reach the report address.
    public const int MaxModResends = 12;
    private static readonly TimeSpan FirstResendDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan LongestResendDelay = TimeSpan.FromSeconds(30);

    // How long a requested fight holds the resends back. The client asks for the stage as soon as it gets the signal,
    // so an older request met a client without the scripts, which needs them all the more.
    private static readonly TimeSpan FightStartTime = TimeSpan.FromSeconds(10);

    /// <summary>
    ///     The levels and the health <c>player:fight</c> accepts: the level curve of ordinary stages ends at 100, and the
    ///     client counts health in fixed-point numbers that overflow at about two billion.
    /// </summary>
    public const int MaxFightLevel = 100;
    public const int MaxFightHp = 1_000_000_000;

    private static readonly ConcurrentDictionary<string, int> ReportTokens = new();
    private static readonly Logger Logger = new("LuaMod");
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly AsyncLocal<bool> InsideLua = new();

    private static Registry _current = new();

    public static string Root => Path.GetFullPath(Path.Combine(ConfigManager.Config.Path.ConfigPath, "Mods"));
    public static IReadOnlyList<LuaMod> Mods => _current.Mods;
    public static IReadOnlyCollection<string> Commands => _current.Commands.Keys;

    private sealed class Registry
    {
        public LuaState State { get; } = LuaState.Create();
        public List<LuaMod> Mods { get; } = [];
        public Dictionary<string, List<(LuaMod Mod, LuaFunction Handler)>> Events { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, (LuaMod Mod, LuaFunction Handler)> Commands { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<(int Avatar, int Form), LuaEnhancement> Enhancements { get; } = [];
        public Dictionary<int, LuaExRank> ExRanks { get; } = [];
    }

    /// <summary>
    ///     Loads every mod into a fresh Lua state and swaps it in. A mod that fails to load is left out and its error is
    ///     returned; the others still load.
    /// </summary>
    public static async Task<List<string>> ReloadAsync()
    {
        var errors = new List<string>();
        var next = new Registry();
        next.State.OpenStandardLibraries();
        if (Directory.Exists(Root))
            foreach (var folder in Directory.GetDirectories(Root).Order(StringComparer.Ordinal))
            {
                var mod = new LuaMod(Path.GetFileName(folder), folder);
                mod.ClientFiles.AddRange(Directory.GetFiles(folder, "*.client.lua").Order(StringComparer.Ordinal));
                var script = Path.Combine(folder, "mod.lua");
                try
                {
                    if (File.Exists(script))
                    {
                        BindModApi(next, mod);
                        await next.State.DoStringAsync(await File.ReadAllTextAsync(script), mod.Id + "/mod.lua");
                    }

                    next.Mods.Add(mod);
                }
                catch (Exception error) when (IsModError(error))
                {
                    errors.Add($"{mod.Id}: {error.Message}");
                    Logger.Error($"Mod {mod.Id} failed to load.", error);
                    RemoveMod(next, mod);
                }
            }

        await Gate.WaitAsync();
        try
        {
            UnregisterForms(_current);
            _current = next;
            RegisterForms(next);
        }
        finally
        {
            Gate.Release();
        }

        Logger.Info($"Loaded {next.Mods.Count} Lua mods: {string.Join(", ", next.Mods.Select(mod => mod.Id))}");
        return errors;
    }

    // The interpreter's exceptions share no base type, and a mod's error must never end a login or a battle.
    private static bool IsModError(Exception error) => error is not OperationCanceledException;

    private static void RemoveMod(Registry registry, LuaMod mod)
    {
        foreach (var handlers in registry.Events.Values) handlers.RemoveAll(entry => entry.Mod == mod);
        foreach (var name in registry.Commands.Where(p => p.Value.Mod == mod).Select(p => p.Key).ToList())
            registry.Commands.Remove(name);
        foreach (var key in registry.Enhancements.Where(p => p.Value.ModId == mod.Id).Select(p => p.Key).ToList())
            registry.Enhancements.Remove(key);
        foreach (var key in registry.ExRanks.Where(p => p.Value.ModId == mod.Id).Select(p => p.Key).ToList())
            registry.ExRanks.Remove(key);
    }

    #region Lua API

    private static void BindModApi(Registry registry, LuaMod mod)
    {
        var env = registry.State.Environment;
        env["mod"] = Function((context, _) =>
        {
            var info = context.GetArgument<LuaTable>(0);
            if (info["name"].TryRead<string>(out var name)) mod.Name = name;
            if (info["desc"].TryRead<string>(out var desc)) mod.Description = desc;
            return new ValueTask<int>(context.Return());
        });
        env["on"] = Function((context, _) =>
        {
            var name = context.GetArgument<string>(0);
            if (!registry.Events.TryGetValue(name, out var handlers)) registry.Events[name] = handlers = [];
            handlers.Add((mod, context.GetArgument<LuaFunction>(1)));
            return new ValueTask<int>(context.Return());
        });
        env["command"] = Function((context, _) =>
        {
            registry.Commands[context.GetArgument<string>(0)] = (mod, context.GetArgument<LuaFunction>(1));
            return new ValueTask<int>(context.Return());
        });
        env["enhancement"] = Function((context, _) =>
        {
            var definition = context.GetArgument<LuaTable>(0);
            var form = new LuaEnhancement(mod.Id, ReadInt(definition, "avatar"), ReadInt(definition, "id", 1), definition);
            registry.Enhancements[(form.AvatarId, form.EnhancedId)] = form;
            return new ValueTask<int>(context.Return());
        });
        env["exrank"] = Function((context, _) =>
        {
            var definition = context.GetArgument<LuaTable>(0);
            var rank = new LuaExRank(mod.Id, ReadInt(definition, "id"), ReadInt(definition, "avatar"), definition);
            registry.ExRanks[rank.Id] = rank;
            return new ValueTask<int>(context.Return());
        });
        env["log"] = Function((context, _) =>
        {
            Logger.Info($"[{mod.Id}] {context.GetArgument(0)}");
            return new ValueTask<int>(context.Return());
        });
        env["monster_name"] = Function((context, _) =>
        {
            var id = context.GetArgument<int>(0);
            return new ValueTask<int>(GameData.MonsterConfigData.ContainsKey(id)
                ? context.Return(id.ToString(CultureInfo.InvariantCulture))
                : context.Return(LuaValue.Nil));
        });
    }

    private static LuaTable WrapPlayer(LuaMod mod, PlayerInstance player, Func<string, ValueTask>? reply)
    {
        var table = new LuaTable();
        table["uid"] = player.Uid;
        table["name"] = player.Data.Name ?? "";
        // player:client("file.client.lua", args) runs a script of this mod on the player's client.
        table["client"] = Function(async (context, _) =>
        {
            var args = context.ArgumentCount > 2 ? context.GetArgument(2) : LuaValue.Nil;
            await PushScriptAsync(player, mod, context.GetArgument<string>(1), args);
            return context.Return();
        });
        // player:signal(name, args) calls the handler a client script registered with M7.on.
        table["signal"] = Function(async (context, _) =>
        {
            var args = context.ArgumentCount > 2 ? context.GetArgument(2) : LuaValue.Nil;
            await PushTextAsync(player, $"M7.emit({Quote(context.GetArgument<string>(1))},{Serialize(args)})");
            return context.Return();
        });
        table["message"] = Function(async (context, _) =>
        {
            var text = context.GetArgument(1).ToString();
            if (reply != null) await reply(text);
            else await PushTextAsync(player, $"M7.hint({Quote(text)})");
            return context.Return();
        });
        table["save"] = Function((context, _) =>
        {
            var values = player.LuaModData!.Values;
            var key = $"{mod.Id}/{context.GetArgument<string>(1)}";
            var value = context.ArgumentCount > 2 ? context.GetArgument(2) : LuaValue.Nil;
            if (value.Type == LuaValueType.Nil) values.Remove(key);
            else values[key] = value.ToString();
            return new ValueTask<int>(context.Return());
        });
        table["load"] = Function((context, _) => new ValueTask<int>(
            player.LuaModData!.Values.TryGetValue($"{mod.Id}/{context.GetArgument<string>(1)}", out var value)
                ? context.Return(value)
                : context.Return(LuaValue.Nil)));
        // player:enhanced(avatar) / player:exranks(avatar): the forms the player has switched on.
        table["enhanced"] = Function((context, _) =>
        {
            var id = context.GetArgument<int>(1);
            return new ValueTask<int>(context.Return(
                player.AvatarManager?.GetFormalAvatar(id)?.GetPathInfo(id)?.EnhanceId ?? 0));
        });
        table["has_exrank"] = Function((context, _) =>
        {
            var id = context.GetArgument<int>(1);
            return new ValueTask<int>(context.Return(HasExRank(player, id)));
        });
        table["lineup"] = Function((context, _) =>
        {
            var list = new LuaTable();
            var index = 0;
            foreach (var slot in player.LineupManager?.GetCurLineup()?.BaseAvatars ?? [])
                list[++index] = slot.BaseAvatarId;
            return new ValueTask<int>(context.Return(list));
        });
        table["fight"] = Function((context, _) =>
        {
            var (fight, problem) = ReadFight(mod, player, context.GetArgument<LuaTable>(1));
            if (fight == null) return new ValueTask<int>(context.Return(false, problem));
            player.BattleManager!.PendingLuaFight = fight;
            return new ValueTask<int>(context.Return(true));
        });
        return table;
    }

    /// <summary>
    ///     Whether a mod may start a fight where the player is. Runs and challenges settle every battle won inside them,
    ///     so a fight there would clear a room or a stage.
    /// </summary>
    public static bool CanFightHere(PlayerInstance player) =>
        player.SceneInstance is { IsOverworld: true } && player.ChallengeManager?.ChallengeInstance == null &&
        player.RaidManager?.Data.CurRaidId is null or 0;

    private static (LuaFight? Fight, string Problem) ReadFight(LuaMod mod, PlayerInstance player, LuaTable request)
    {
        if (player.BattleInstance != null) return (null, I18NManager.Translate("Game.Command.Mod.FightInBattle"));
        if (!CanFightHere(player)) return (null, I18NManager.Translate("Game.Command.Mod.FightOverworldOnly"));
        if (!TryReadLimited(request, "level", MaxFightLevel, out var level))
            return (null, I18NManager.Translate("Game.Command.Mod.FightLevelRange", MaxFightLevel.ToString()));
        if (!TryReadLimited(request, "hp", MaxFightHp, out var hp))
            return (null, I18NManager.Translate("Game.Command.Mod.FightHpRange", MaxFightHp.ToString()));
        var waves = new List<List<int>>();
        if (request["waves"].TryRead<LuaTable>(out var waveTable))
            foreach (var wave in ReadArray(waveTable))
                if (wave.TryRead<LuaTable>(out var monsters))
                    waves.Add(ReadArray(monsters).Select(id => id.Read<int>()).ToList());
        foreach (var id in waves.SelectMany(ids => ids))
            if (!GameData.MonsterConfigData.ContainsKey(id))
                return (null, I18NManager.Translate("Game.Command.Mod.FightUnknownMonster", id.ToString()));
        var avatars = request["avatars"].TryRead<LuaTable>(out var avatarTable)
            ? ReadArray(avatarTable).Select(id => id.Read<int>()).ToList()
            : [];
        foreach (var id in avatars)
            if (player.AvatarManager?.GetFormalAvatar(id) == null)
                return (null, I18NManager.Translate("Game.Command.Mod.FightMissingAvatar", id.ToString()));
        return (new LuaFight
        {
            ModId = mod.Id, EventId = ReadInt(request, "event"), Waves = waves, AvatarIds = avatars,
            Tag = request["tag"].TryRead<string>(out var tag) ? tag : null, Level = level, Hp = (uint)hp
        }, "");
    }

    // An absent value leaves 0, which keeps the value of the stage; a present one is a whole number from 1 to max.
    private static bool TryReadLimited(LuaTable table, string key, int max, out int value)
    {
        value = 0;
        if (table[key].Type == LuaValueType.Nil) return true;
        if (!table[key].TryRead<double>(out var number) || number < 1 || number > max || number != Math.Floor(number))
            return false;
        value = (int)number;
        return true;
    }

    private static LuaTable WrapBattle(LuaMod mod, BattleInstance battle)
    {
        var table = new LuaTable();
        if (battle.LuaFight is { Tag: { } tag } fight && fight.ModId == mod.Id) table["tag"] = tag;
        table["stage"] = battle.StageId;
        table["event"] = battle.EventId;
        table["set"] = Function((context, _) =>
        {
            var changes = context.GetArgument<LuaTable>(1);
            if (changes["level"].TryRead<int>(out var level)) battle.CustomLevel = level;
            if (changes["hp"].TryRead<int>(out var hp)) battle.CustomHp = (uint)hp;
            if (changes["rounds"].TryRead<int>(out var rounds)) battle.RoundLimit = rounds;
            if (changes["waves"].TryRead<LuaTable>(out var waves))
                battle.CustomWaves = ReadArray(waves).Select(wave =>
                    ReadArray(wave.Read<LuaTable>()).Select(id => id.Read<int>()).ToList()).ToList();
            if (changes["buffs"].TryRead<LuaTable>(out var buffs))
                foreach (var id in ReadArray(buffs))
                    battle.Buffs.Add(new MazeBuff(id.Read<int>(), 1, -1) { WaveFlag = -1 });
            return new ValueTask<int>(context.Return());
        });
        return table;
    }

    private static LuaFunction Function(Func<LuaFunctionExecutionContext, CancellationToken, ValueTask<int>> body) =>
        new(body);

    private static int ReadInt(LuaTable table, string key, int? fallback = null) =>
        table[key].TryRead<int>(out var value) ? value
        : fallback ?? throw new InvalidOperationException($"missing number '{key}'");

    private static IEnumerable<LuaValue> ReadArray(LuaTable table)
    {
        for (var index = 1; index <= table.ArrayLength; index++) yield return table[index];
    }

    #endregion

    #region Events and commands

    /// <summary>Calls every handler of an event. An error in one mod is logged and does not stop the others.</summary>
    private static async Task RaiseAsync(string name, PlayerInstance player, Func<LuaMod, LuaValue[]> args)
    {
        if (!_current.Events.TryGetValue(name, out var handlers) || handlers.Count == 0) return;
        await EnterAsync(async () =>
        {
            foreach (var (mod, handler) in handlers.ToArray())
                try
                {
                    await _current.State.CallAsync(handler, [WrapPlayer(mod, player, null), .. args(mod)]);
                }
                catch (Exception error) when (IsModError(error))
                {
                    Logger.Error($"Mod {mod.Id} failed in '{name}'.", error);
                }
        });
    }

    // A handler can trigger another event while it runs (for example by changing an avatar), so a call that is
    // already inside Lua must not wait for the gate it holds.
    private static async Task EnterAsync(Func<Task> body)
    {
        if (InsideLua.Value)
        {
            await body();
            return;
        }

        await Gate.WaitAsync();
        InsideLua.Value = true;
        try
        {
            await body();
        }
        finally
        {
            InsideLua.Value = false;
            Gate.Release();
        }
    }

    public static Task OnBattleStartAsync(PlayerInstance player, BattleInstance battle)
    {
        // The player went into another battle instead of the fight a mod asked for.
        if (player.BattleManager is { } battles) battles.PendingLuaFight = null;
        return RaiseAsync("battle_start", player, mod => [WrapBattle(mod, battle)]);
    }

    public static Task OnBattleEndAsync(PlayerInstance player, BattleInstance battle, PVEBattleResultCsReq result) =>
        RaiseAsync("battle_end", player,
            mod => [WrapBattle(mod, battle), result.EndStatus switch
            {
                BattleEndStatus.BattleEndWin => true,
                BattleEndStatus.BattleEndQuit => LuaValue.Nil,
                _ => false
            }]);

    public static Task OnEnhancedAsync(PlayerInstance player, int avatarId, int enhancedId) =>
        RaiseAsync("enhanced", player, _ => [avatarId, enhancedId]);

    public static Task OnExRankAsync(PlayerInstance player, int avatarId) =>
        RaiseAsync("exrank", player, _ => [avatarId]);

    /// <summary>Runs a mod command; false when no mod registered the name.</summary>
    public static async Task<bool> RunCommandAsync(string name, PlayerInstance player, IReadOnlyList<string> args,
        Func<string, ValueTask> reply)
    {
        if (!_current.Commands.TryGetValue(name, out var entry)) return false;
        await EnterAsync(async () =>
        {
            var list = new LuaTable();
            for (var index = 0; index < args.Count; index++)
                list[index + 1] = double.TryParse(args[index], NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                    ? number
                    : args[index];
            try
            {
                await _current.State.CallAsync(entry.Handler, [WrapPlayer(entry.Mod, player, reply), list]);
            }
            catch (Exception error) when (IsModError(error))
            {
                Logger.Error($"Mod {entry.Mod.Id} failed in command '{name}'.", error);
                await reply($"{entry.Mod.Id}: {error.Message}");
            }
        });
        return true;
    }

    #endregion

    #region Client reports

    private static string IssueReportToken(int uid)
    {
        foreach (var old in ReportTokens.Where(entry => entry.Value == uid).Select(entry => entry.Key).ToList())
            ReportTokens.TryRemove(old, out _);
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        ReportTokens[token] = uid;
        return token;
    }

    /// <summary>
    ///     Takes a report of the client: the end of the scripts, or a script error, which is logged. False when the
    ///     token is not one of a logged-in player.
    /// </summary>
    public static async Task<bool> AcceptReportAsync(string token, string script, string text)
    {
        if (!ReportTokens.TryGetValue(token, out var uid)) return false;
        if (script == ReadyReport)
        {
            await OnClientReadyAsync(uid);
            return true;
        }

        Logger.Warn($"Client script {script.ReplaceLineEndings(" ")} of player {uid}: {text.ReplaceLineEndings(" | ")}");
        return true;
    }

    #endregion

    #region Client scripts

    /// <summary>Sends the client runtime and every mod's client scripts, then raises "login".</summary>
    /// <remarks>
    ///     A client that was just started ignores scripts for a while after its login. The last script therefore
    ///     answers through the report route, and <see cref="ResendUnconfirmedAsync" /> sends everything again until it
    ///     does or has been asked often enough.
    /// </remarks>
    public static Task SendClientModsAsync(PlayerInstance player)
    {
        if (player.Connection is { } connection) connection.ClientLua.ModResends = 0;
        return PushClientModsAsync(player);
    }

    private static string ReportUrl => ConfigManager.Config.HttpServer.GetDisplayAddress() + "/lua/report";

    private static async Task PushClientModsAsync(PlayerInstance player)
    {
        if (ResetRemovedForms(player) is { Count: > 0 } reset) await player.SendPacket(new PacketPlayerSyncScNotify(reset));
        if (_current.Mods.Count == 0 || player.Connection is not { } connection) return;
        connection.ClientLua.ModsSentAt = DateTime.UtcNow;
        // Each script is its own packet: the client's receive window rejects one large bundle.
        foreach (var file in RuntimeFiles)
            await PushTextAsync(player, await File.ReadAllTextAsync(Path.Combine(Root, file)));
        var setup = new StringBuilder()
            .Append("M7.report_url=").AppendLine(Quote(ReportUrl))
            .Append("M7.report_token=").AppendLine(Quote(IssueReportToken(player.Uid)));
        foreach (var form in _current.Enhancements.Values)
            setup.AppendLine($"M7.define_enhancement({Quote(form.ModId)},{Serialize(form.Definition)})");
        foreach (var rank in _current.ExRanks.Values)
            setup.AppendLine($"M7.define_exrank({Quote(rank.ModId)},{Serialize(rank.Definition)})");
        await PushTextAsync(player, setup.ToString());
        foreach (var mod in _current.Mods)
        foreach (var file in mod.ClientFiles)
            await PushScriptAsync(player, mod, Path.GetFileName(file), LuaValue.Nil);
        await RaiseAsync("login", player, _ => []);
        await PushTextAsync(player, $"M7.report({Quote(ReadyReport)},'')");
    }

    /// <summary>
    ///     Sends the scripts again while the client has not confirmed them, each time after a longer wait, and gives up
    ///     after <see cref="MaxModResends" /> times.
    /// </summary>
    public static async Task ResendUnconfirmedAsync(PlayerInstance player)
    {
        if (player.Connection?.ClientLua is not { HasModForms: false, ModsSentAt: { } sent } session ||
            DateTime.UtcNow - sent <= ResendDelay(session.ModResends) || IsInModFight(player)) return;
        if (session.ModResends >= MaxModResends)
        {
            session.ModsSentAt = null;
            Logger.Warn($"The client of player {player.Uid} never confirmed the mod scripts, so its mod forms stay " +
                        $"hidden. Check that clients can reach {ReportUrl} (HttpServer.PublicBaseUrl).");
            return;
        }

        session.ModResends++;
        await PushClientModsAsync(player);
    }

    private static TimeSpan ResendDelay(int resends)
    {
        var delay = FirstResendDelay * (1 << resends);
        return delay < LongestResendDelay ? delay : LongestResendDelay;
    }

    // Loading the runtime again unloads every mod, and with it the rules of a fight that is running or about to start.
    private static bool IsInModFight(PlayerInstance player) =>
        player.BattleInstance?.LuaFight != null || player.BattleManager?.PendingLuaFight is { } fight &&
        DateTime.UtcNow - fight.RequestedAt < FightStartTime;

    // Only now can the client show the characters that use a form or an ExRank of a mod.
    private static async Task OnClientReadyAsync(int uid)
    {
        if (Listener.GetActiveConnection(uid) is not { Player: { } player } connection) return;
        connection.ClientLua.HasModForms = true;
        var avatars = player.AvatarManager?.GetOwnedAvatars().Where(UsesModForm).ToList() ?? [];
        if (avatars.Count > 0) await player.SendPacket(new PacketPlayerSyncScNotify(avatars));
    }

    private static async Task PushScriptAsync(PlayerInstance player, LuaMod mod, string file, LuaValue args)
    {
        var path = mod.ClientFiles.FirstOrDefault(name =>
                       Path.GetFileName(name).Equals(file, StringComparison.OrdinalIgnoreCase))
                   ?? throw new InvalidOperationException($"no client script '{file}'");
        var source = await File.ReadAllTextAsync(path);
        await PushTextAsync(player,
            $"M7.load({Quote(mod.Id + "/" + file)},function(M7,args)\n{source}\nend,{Serialize(args)})");
    }

    private static async Task PushTextAsync(PlayerInstance player, string lua)
    {
        if (player.Connection is { } connection) await connection.ClientLua.SendAsync(Encoding.UTF8.GetBytes(lua));
    }

    private static string Quote(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"")
        .Replace("\r", "\\r").Replace("\n", "\\n") + "\"";

    /// <summary>Writes a Lua value as a Luau literal; functions and userdata cannot cross to the client.</summary>
    internal static string Serialize(LuaValue value)
    {
        switch (value.Type)
        {
            case LuaValueType.Nil: return "nil";
            case LuaValueType.Boolean: return value.Read<bool>() ? "true" : "false";
            case LuaValueType.Number: return value.Read<double>().ToString("R", CultureInfo.InvariantCulture);
            case LuaValueType.String: return Quote(value.Read<string>());
            case LuaValueType.Table: break;
            default: throw new InvalidOperationException($"cannot send a {value.Type} to the client");
        }

        var text = new StringBuilder("{");
        foreach (var (key, item) in value.Read<LuaTable>())
            text.Append('[').Append(Serialize(key)).Append("]=").Append(Serialize(item)).Append(',');
        return text.Append('}').ToString();
    }

    #endregion

    #region Enhancement forms and ExRanks

    public static bool IsCustomEnhancement(int avatarId, int enhancedId) =>
        _current.Enhancements.ContainsKey((avatarId, enhancedId));

    /// <summary>Reports a character the way a client without the forms and ExRanks of the mods can show it.</summary>
    public static void HideForms(AvatarPathData path)
    {
        if (IsCustomEnhancement((int)path.AvatarId, (int)path.UnkEnhancedId)) path.UnkEnhancedId = 0;
        foreach (var rank in path.IGDEHGIKFJA.Where(id => _current.ExRanks.ContainsKey((int)id)).ToList())
            path.IGDEHGIKFJA.Remove(rank);
    }

    private static bool UsesModForm(FormalAvatarInfo avatar) =>
        avatar.PathInfos.Values.Any(path => IsCustomEnhancement(path.PathId, path.EnhanceId) ||
                                            avatar.GetActivatedExRanks(path.PathId)
                                                .Any(id => _current.ExRanks.ContainsKey((int)id)));

    /// <summary>
    ///     Returns the characters to their base form whose saved form belongs to a mod that is gone; neither side has
    ///     data for such a form.
    /// </summary>
    public static List<FormalAvatarInfo> ResetRemovedForms(PlayerInstance player)
    {
        List<FormalAvatarInfo> changed = [];
        foreach (var avatar in player.AvatarManager?.GetOwnedAvatars() ?? [])
        foreach (var path in avatar.PathInfos.Values)
        {
            if (path.EnhanceId == 0 || !GameData.AvatarConfigData.TryGetValue(path.PathId, out var config) ||
                config.SkillTree.Count == 0 || config.SkillTree.ContainsKey(path.EnhanceId)) continue;
            path.EnhanceId = 0;
            changed.Add(avatar);
        }

        if (changed.Count > 0) DatabaseHelper.MarkDirty(player.Uid);
        return changed;
    }

    public static bool HasExRank(PlayerInstance player, int id) =>
        _current.ExRanks.TryGetValue(id, out var rank) && player.AvatarManager?.GetFormalAvatar(rank.AvatarId) is { } avatar &&
        player.AvatarManager.Data.ExRankIds.GetValueOrDefault(avatar.BaseAvatarId)?.Contains(id) == true;

    // A custom form keeps the character's own traces, so its tree is the base tree under the new form number. The
    // client half points the same form at the same trace ids.
    private static void RegisterForms(Registry registry)
    {
        foreach (var form in registry.Enhancements.Values)
        {
            if (!GameData.AvatarConfigData.TryGetValue(form.AvatarId, out var config)) continue;
            if (config.SkillTree.GetValueOrDefault(0) is { } tree) config.SkillTree.TryAdd(form.EnhancedId, tree);
            if (config.DefaultSkillTree.GetValueOrDefault(0) is { } defaults)
                config.DefaultSkillTree.TryAdd(form.EnhancedId, defaults);
        }

        AvatarExRankMaterials.SetModDefinitions(registry.ExRanks.Values.Select(rank =>
            new AvatarExRankDefinition(rank.Id, rank.AvatarId, ReadInt(rank.Definition, "material", 0), 1, [])));
    }

    private static void UnregisterForms(Registry registry)
    {
        foreach (var form in registry.Enhancements.Values)
        {
            if (!GameData.AvatarConfigData.TryGetValue(form.AvatarId, out var config)) continue;
            if (ReferenceEquals(config.SkillTree.GetValueOrDefault(form.EnhancedId), config.SkillTree.GetValueOrDefault(0)))
                config.SkillTree.Remove(form.EnhancedId);
            if (ReferenceEquals(config.DefaultSkillTree.GetValueOrDefault(form.EnhancedId),
                    config.DefaultSkillTree.GetValueOrDefault(0)))
                config.DefaultSkillTree.Remove(form.EnhancedId);
        }
    }

    /// <summary>Carries the learned traces over when a player switches to or from a custom form.</summary>
    internal static void CopyTraces(PathInfo path, int from, int to)
    {
        if (!path.EnhanceInfos.TryGetValue(from, out var source)) return;
        path.EnhanceInfos[to] = new EnhanceInfo(to) { SkillTree = new Dictionary<int, int>(source.SkillTree) };
    }

    #endregion

    /// <summary>Applies a pending <c>player:fight</c> to the battle that its event started.</summary>
    public static void ApplyFight(PlayerInstance player, BattleInstance battle, LuaFight fight)
    {
        battle.LuaFight = fight;
        if (fight.Waves.Count > 0) battle.CustomWaves = fight.Waves;
        if (fight.Level > 0) battle.CustomLevel = fight.Level;
        battle.CustomHp = fight.Hp;
        if (fight.AvatarIds.Count == 0) return;
        battle.ActivityLineupOverride = fight.AvatarIds
            .Select(id => player.AvatarManager!.GetFormalAvatar(id)).OfType<FormalAvatarInfo>()
            .Select(avatar => new AvatarLineupData(avatar, AvatarType.AvatarFormalType)).ToList();
    }
}
