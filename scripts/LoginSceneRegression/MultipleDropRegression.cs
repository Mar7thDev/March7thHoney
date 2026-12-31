using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Activity;
using March7thHoney.Database.Generated;
using March7thHoney.GameServer.Game.Inventory;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;

internal static class MultipleDropRegression
{
    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        var old = GameData.ActivityConfig;
        var player = new PlayerInstance(60815);
        await player.InitializeAsync();
        var connection = new ProbeConnection(peer) { Player = player };
        player.Connection = connection;
        async Task<List<(ushort Id, byte[] Body)>> Send(int cmd, IMessage request)
        {
            var handler = HandlerManager.GetHandler(cmd) ?? throw new InvalidDataException($"No handler for {cmd}");
            return await capture(() => handler.OnHandle(connection, [], request.ToByteArray()));
        }
        async Task<GetMultipleDropInfoScRsp> Query()
        {
            var frames = await Send(CmdIds.GetMultipleDropInfoCsReq, new GetMultipleDropInfoCsReq());
            return GetMultipleDropInfoScRsp.Parser.ParseFrom(frames.Single(f => f.Id == CmdIds.GetMultipleDropInfoScRsp).Body);
        }
        async Task<CocoonSweepScRsp> Sweep()
        {
            var frames = await Send(CmdIds.CocoonSweepCsReq, new CocoonSweepCsReq { CocoonId = 1001, WorldLevel = 0 });
            return CocoonSweepScRsp.Parser.ParseFrom(frames.Single(f => f.Id == CmdIds.CocoonSweepScRsp).Body);
        }
        try
        {
            GameData.ActivityConfig = JsonConvert.DeserializeObject<ActivityConfig>(
                File.ReadAllText(Path.Combine(repository, "Config/Custom/ActivityConfig.json"))) ?? new ActivityConfig();
            var initial = await Query();
            uint Remain(GetMultipleDropInfoScRsp rsp, uint id) => rsp.MOPAGKNEMOD.Single(d => d.Id == id).CLLFACKFNBO;
            check("bonus drop requests expose the event rows and remaining attempts",
                Remain(initial, 10001) == 84 && Remain(initial, 30001) == 21);
            player.Data.Stamina = 20;
            var sweep = await Sweep();
            check("a two-run calyx sweep rolls base and bonus loot and consumes two attempts",
                sweep.Retcode == 0 && sweep.NCEFJFOHGBI == 2 && sweep.DropData.ItemList_.Count > 0 &&
                sweep.MultipleDropData.ItemList_.Count > 0 && player.Data.Stamina == 0 &&
                Remain(await Query(), 10001) == 82);
            check("a failed sweep cannot consume bonus attempts", (await Sweep()).Retcode != 0 &&
                Remain(await Query(), 10001) == 82);
            await capture(async () => await player.TryEnterScene(1000101, 0, false));
            player.Data.Stamina = 40;
            var battles = player.BattleManager ?? throw new InvalidOperationException();
            async Task<PVEBattleResultScRsp> Battle(BattleEndStatus status)
            {
                var battle = await battles.StartCocoonStage(1001, 2, 0) ?? throw new InvalidDataException("Missing calyx");
                var frames = await Send(CmdIds.PVEBattleResultCsReq, new PVEBattleResultCsReq
                {
                    StageId = (uint)battle.StageId, BattleId = (uint)battle.BattleId, EndStatus = status,
                    Stt = new BattleStatistics()
                });
                return PVEBattleResultScRsp.Parser.ParseFrom(frames.Single(f => f.Id == CmdIds.PVEBattleResultScRsp).Body);
            }
            var lost = await Battle(BattleEndStatus.BattleEndLose);
            check("defeat cannot consume a double drop", lost.MultipleDropData.ItemList_.Count == 0 &&
                Remain(await Query(), 10001) == 82);
            var won = await Battle(BattleEndStatus.BattleEndWin);
            check("battle and sweep share a quota and a separate bonus item list",
                won.MultipleDropData.ItemList_.Count > 0 && Remain(await Query(), 10001) == 80 &&
                Remain(await Query(), 30001) == 21);
            DatabaseHelper.Instance!.SaveDatabase();
            await using var db = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}");
            await db.OpenAsync();
            var stored = EntityStores.Map[typeof(ActivityData)].LoadAll(db).OfType<ActivityData>()
                .Single(x => x.Uid == player.Uid);
            check("a database reload retains spent attempts", stored.MultipleDropCounts[10001].Used == 4);
            GameData.ActivityConfig.ScheduleData.RemoveAll(row => row.ActivityId == 1010801);

            // The 4.8+ client leaves wave at 0 and sends the number of attempts in HECCOBFBJFI. Trailblaze EXP is paid
            // once per attempt, so it counts the rewards whatever the drop rolls give.
            async Task<uint> PaidExp()
            {
                var battle = player.BattleInstance ?? throw new InvalidDataException("No calyx battle.");
                var frames = await Send(CmdIds.PVEBattleResultCsReq, new PVEBattleResultCsReq
                {
                    StageId = (uint)battle.StageId, BattleId = (uint)battle.BattleId,
                    EndStatus = BattleEndStatus.BattleEndWin, Stt = new BattleStatistics()
                });
                return (uint)PVEBattleResultScRsp.Parser.ParseFrom(
                        frames.Single(f => f.Id == CmdIds.PVEBattleResultScRsp).Body).DropData.ItemList_
                    .Where(item => item.ItemId == 22).Sum(item => (long)item.Num);
            }
            var perRun = (uint)InventoryManager.ClearExp(GameData.CocoonConfigData[1001 * 100].MappingInfoID, 0);
            player.Data.Stamina = 40;
            var guideFrames = await Send(CmdIds.QuickStartCocoonStageCsReq,
                new QuickStartCocoonStageCsReq { CocoonId = 1001, HECCOBFBJFI = 2 });
            var guide = QuickStartCocoonStageScRsp.Parser.ParseFrom(
                guideFrames.Single(f => f.Id == CmdIds.QuickStartCocoonStageScRsp).Body);
            check("a guide calyx request for two attempts spends and pays two",
                guide is { Retcode: 0, Wave: 2 } && perRun > 0 && await PaidExp() == perRun * 2 && player.Data.Stamina == 20);
            async Task<StartCocoonStageScRsp> Console(StartCocoonStageCsReq request)
            {
                var frames = await Send(CmdIds.StartCocoonStageCsReq, request);
                return StartCocoonStageScRsp.Parser.ParseFrom(frames.Single(f => f.Id == CmdIds.StartCocoonStageScRsp).Body);
            }
            var both = await Console(new StartCocoonStageCsReq { CocoonId = 1001, Wave = 1, HECCOBFBJFI = 2 });
            check("the calyx response reports the attempts that are fought and charged, not the ones requested",
                both is { Retcode: 0, Wave: 1, ChallengeCnt: 1 } && await PaidExp() == perRun && player.Data.Stamina == 10);
            check("more attempts than the stamina covers start nothing",
                (await Console(new StartCocoonStageCsReq { CocoonId = 1001, HECCOBFBJFI = 2 })).Retcode != 0 &&
                (await Console(new StartCocoonStageCsReq { CocoonId = 1001, HECCOBFBJFI = uint.MaxValue })).Retcode != 0 &&
                player.BattleInstance == null && player.Data.Stamina == 10);
            // Caches from before MaxChallengeCnt carry no cap.
            if (GameData.CocoonConfigData[1001 * 100].MaxChallengeCnt is > 0 and var cap)
            {
                player.Data.Stamina = (cap + 1) * 10;
                check("a calyx cannot be fought more often at once than its table allows",
                    (await Console(new StartCocoonStageCsReq { CocoonId = 1001, HECCOBFBJFI = (uint)cap + 1 })).Retcode != 0 &&
                    player.BattleInstance == null && player.Data.Stamina == (cap + 1) * 10);
            }

            player.Data.Stamina = 10;
            check("an unscheduled calyx has only base loot", (await Sweep()).MultipleDropData.ItemList_.Count == 0 &&
                (await Query()).MOPAGKNEMOD.All(row => row.Id != 10001));
        }
        finally
        {
            player.Connection = null;
            GameData.ActivityConfig = old;
        }
    }
}
