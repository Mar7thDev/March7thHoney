using System.Collections.Concurrent;
using System.Text;
using March7thHoney.GameServer.Server.Packet.Send.Player;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Server.ClientLua;

/// <summary>
///     The client-Lua side of one connection: pushes Lua chunks to the client and keeps the set of named scripts sent.
///     The client protocol does not acknowledge execution, so the set deliberately records server sends rather than
///     claiming the scripts ran.
/// </summary>
public sealed class ClientLuaSession(Connection connection)
{
    // The time of the last chunk per player. It outlives the connection: a client that reconnects keeps comparing
    // with the last chunk it ran.
    private static readonly ConcurrentDictionary<int, long> LastPushTimes = new();

    private readonly Lock _sentScriptsLock = new();
    private readonly HashSet<string> _sentScripts = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    ///     Whether the client has the forms and ExRanks of the Lua mods. Before that it cannot show a character that
    ///     uses one, so the login data leaves them out.
    /// </summary>
    public bool HasModForms { get; set; }

    /// <summary>
    ///     When the scripts of the Lua mods were last sent; null before the login is finished and once the server has
    ///     given up waiting for the client to confirm them.
    /// </summary>
    public DateTime? ModsSentAt { get; set; }

    /// <summary>How often the scripts were sent again because the client had not confirmed them.</summary>
    public int ModResends { get; set; }

    /// <summary>Pushes an anonymous Lua chunk; it is not recorded as a sent script.</summary>
    public Task SendAsync(byte[] lua)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var time = LastPushTimes.AddOrUpdate(connection.Player?.Uid ?? 0, now, (_, last) => Math.Max(now, last + 1));
        return connection.SendPacket(new PacketClientDownloadDataScNotify(lua, time));
    }

    /// <summary>Pushes the script at <paramref name="relativePath" /> (under the Lua folder) and records it.</summary>
    public async Task SendScriptAsync(string relativePath, byte[] lua)
    {
        await SendAsync(lua);
        RecordSentScript(relativePath);
    }

    public void RecordSentScript(string relativePath)
    {
        var normalized = relativePath.Replace("\\", "/", StringComparison.Ordinal).TrimStart('/');
        if (string.IsNullOrWhiteSpace(normalized)) return;

        lock (_sentScriptsLock)
            _sentScripts.Add(normalized);
    }

    public IReadOnlyList<string> GetSentScripts()
    {
        lock (_sentScriptsLock)
            return _sentScripts.Order(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Repaints the version overlay, for example after the player renamed themselves.</summary>
    public async Task SendWatermarkAsync()
    {
        if (connection.Player is not { } player) return;
        var lua = WatermarkLua.Build(player);
        if (lua != null) await SendAsync(Encoding.UTF8.GetBytes(lua));
    }

    /// <summary>
    ///     Sends the watermark, the network status overlay and the client UI patches as one chunk. The watermark runs
    ///     inside its own pcall so that an error raised there cannot keep the status overlay from being applied or reset.
    /// </summary>
    public async Task SendClientUiAsync()
    {
        if (connection.Player is not { } player) return;
        var watermark = WatermarkLua.Build(player);
        var signal = NetStatusLua.Build(ConfigManager.Config.ServerOption.NetStatus);
        var lua = watermark == null ? signal : $"pcall(function()\n{watermark}\nend)\n{signal}";
        // Resent with the overlay after every pause; the patches are written to be applied again safely.
        lua += "\n" + PerformanceRecallLua.Script;
        await SendAsync(Encoding.UTF8.GetBytes(lua));
    }
}
