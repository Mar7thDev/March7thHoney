using March7thHoney.GameServer.Game.Player;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;

/// <summary>Calyx battles of several attempts: what a request may start, what it costs and what it pays.</summary>
internal static class CalyxAttemptsRegression
{
    public static async Task Run(KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        const int Calyx = 1001;
        var player = new PlayerInstance(60831);
        await player.InitializeAsync();
        var connection = new ProbeConnection(peer) { Player = player };
        player.Connection = connection;
        try
        {
            await capture(async () => await player.TryEnterScene(1000101, 0, false));
            var battles = player.BattleManager ?? throw new InvalidOperationException();
            player.Data.Stamina = 10;
            // 429496730 attempts at 10 stamina each wrap around to a cost of 4.
            check("an attempt count whose cost overflows starts nothing",
                await battles.StartCocoonStage(Calyx, 429496730, 0) == null && player.BattleInstance == null &&
                player.Data.Stamina == 10);
        }
        finally
        {
            player.Connection = null;
        }
    }
}
