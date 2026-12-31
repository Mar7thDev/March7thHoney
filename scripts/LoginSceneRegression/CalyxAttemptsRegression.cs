using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.GameServer.Game.Inventory;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;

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
        async Task<T> Send<T>(int cmd, IMessage request, int reply, MessageParser<T> parser) where T : IMessage<T>
        {
            var handler = HandlerManager.GetHandler(cmd) ?? throw new InvalidDataException($"No handler for {cmd}");
            var frames = await capture(() => handler.OnHandle(connection, [], request.ToByteArray()));
            return parser.ParseFrom(frames.Single(frame => frame.Id == reply).Body);
        }
        Task<StartCocoonStageScRsp> Console(StartCocoonStageCsReq request) => Send(CmdIds.StartCocoonStageCsReq,
            request, CmdIds.StartCocoonStageScRsp, StartCocoonStageScRsp.Parser);
        // Trailblaze EXP is paid once per attempt, so it counts the rewards whatever the drop rolls give.
        async Task<long> PaidExp()
        {
            var battle = player.BattleInstance ?? throw new InvalidDataException("No calyx battle.");
            var result = await Send(CmdIds.PVEBattleResultCsReq, new PVEBattleResultCsReq
            {
                StageId = (uint)battle.StageId, BattleId = (uint)battle.BattleId,
                EndStatus = BattleEndStatus.BattleEndWin, Stt = new BattleStatistics()
            }, CmdIds.PVEBattleResultScRsp, PVEBattleResultScRsp.Parser);
            return result.DropData.ItemList_.Where(item => item.ItemId == 22).Sum(item => (long)item.Num);
        }
        try
        {
            await capture(async () => await player.TryEnterScene(1000101, 0, false));
            var battles = player.BattleManager ?? throw new InvalidOperationException();
            player.Data.Stamina = 10;
            // 429496730 attempts at 10 stamina each wrap around to a cost of 4.
            check("an attempt count whose cost overflows starts nothing",
                await battles.StartCocoonStage(Calyx, 429496730, 0) == null && player.BattleInstance == null &&
                player.Data.Stamina == 10);

            // The 4.8 client leaves wave at 0 and sends the number of attempts in HECCOBFBJFI.
            var row = GameData.CocoonConfigData[Calyx * 100];
            var perRun = InventoryManager.ClearExp(row.MappingInfoID, 0);
            player.Data.Stamina = 40;
            var guide = await Send(CmdIds.QuickStartCocoonStageCsReq,
                new QuickStartCocoonStageCsReq { CocoonId = Calyx, HECCOBFBJFI = 2 },
                CmdIds.QuickStartCocoonStageScRsp, QuickStartCocoonStageScRsp.Parser);
            check("a guide calyx request for two attempts spends and pays two",
                guide is { Retcode: 0, Wave: 2 } && perRun > 0 && await PaidExp() == perRun * 2 && player.Data.Stamina == 20);
            var both = await Console(new StartCocoonStageCsReq { CocoonId = Calyx, Wave = 1, HECCOBFBJFI = 2 });
            check("the calyx response reports the attempts that are fought and charged, not the ones requested",
                both is { Retcode: 0, Wave: 1, ChallengeCnt: 1 } && await PaidExp() == perRun && player.Data.Stamina == 10);
            check("more attempts than the stamina covers start nothing",
                (await Console(new StartCocoonStageCsReq { CocoonId = Calyx, HECCOBFBJFI = 2 })).Retcode != 0 &&
                (await Console(new StartCocoonStageCsReq { CocoonId = Calyx, HECCOBFBJFI = uint.MaxValue })).Retcode != 0 &&
                player.BattleInstance == null && player.Data.Stamina == 10);
            // Caches from before MaxChallengeCnt carry no cap.
            if (row.MaxChallengeCnt is > 0 and var cap)
            {
                player.Data.Stamina = (cap + 1) * 10;
                check("a calyx cannot be fought more often at once than its table allows",
                    (await Console(new StartCocoonStageCsReq { CocoonId = Calyx, HECCOBFBJFI = (uint)cap + 1 })).Retcode != 0 &&
                    player.BattleInstance == null && player.Data.Stamina == (cap + 1) * 10);
            }
        }
        finally
        {
            player.Connection = null;
        }
    }
}
