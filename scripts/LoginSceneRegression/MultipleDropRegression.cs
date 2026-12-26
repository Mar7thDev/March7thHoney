using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Activity;
using March7thHoney.Database.Generated;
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
