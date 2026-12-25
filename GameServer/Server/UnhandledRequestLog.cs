using March7thHoney.Internationalization;
using March7thHoney.Kcp;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Server;

/// <summary>
///     Warns the operator about requests that have no handler. The client gets an empty answer or none, which looks
///     like a feature that silently does nothing, so without this line the server shows no sign of the gap. Each
///     request is reported once per server run.
/// </summary>
internal static class UnhandledRequestLog
{
    // A login asks for dozens of unimplemented activities within a moment; collecting them for this long gives one
    // line instead of one per request.
    private static readonly TimeSpan CollectTime = TimeSpan.FromSeconds(3);

    private static readonly Logger Logger = new("GameServer");
    private static readonly Lock Gate = new();
    private static readonly HashSet<ushort> Reported = [];
    private static readonly List<string> Pending = [];

    public static void Report(ushort opcode)
    {
        lock (Gate)
        {
            if (!Reported.Add(opcode)) return;
            Pending.Add(March7thHoneyConnection.LogMap.GetValueOrDefault(opcode, opcode.ToString()));
            if (Pending.Count > 1) return;
        }

        _ = WriteAfterCollectingAsync();
    }

    private static async Task WriteAfterCollectingAsync()
    {
        await Task.Delay(CollectTime);
        int count;
        string names;
        lock (Gate)
        {
            count = Pending.Count;
            names = string.Join(", ", Pending);
            Pending.Clear();
        }

        Logger.Warn(I18NManager.Translate("Server.Log.RequestsWithoutHandler", count.ToString(), names));
    }
}
