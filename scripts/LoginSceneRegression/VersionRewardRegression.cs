using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Generated;
using March7thHoney.Database.VersionReward;
using March7thHoney.GameServer.Game.Activity.VersionReward;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using March7thHoney.Util;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;

internal static class VersionRewardRegression
{
    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        var original = GameData.ActivityVersionRewardConfig;
        var oldSchedule = GameData.ActivityConfig;
        var reset = ConfigManager.Config.ServerOption.DailyResetHour;
        var player = new PlayerInstance(60814);
        await player.InitializeAsync();
        var connection = new ProbeConnection(peer) { Player = player };
        var manager = player.GetComponent<VersionRewardManager>();
        player.Connection = connection;
        async Task<T> Send<T>(int request, int response, MessageParser<T> parser) where T : IMessage<T>
        {
            var handler = HandlerManager.GetHandler(request) ?? throw new InvalidOperationException($"Missing {request}");
            var frames = await capture(() => handler.OnHandle(connection, [], []));
            return parser.ParseFrom(frames.Single(f => f.Id == response).Body);
        }
        Task<OIBAEEHOIDH> Query() => Send(CmdIds.IPJDFENFBND, CmdIds.OIBAEEHOIDH, OIBAEEHOIDH.Parser);
        Task<TakeWeeklyRewardScRsp> Weekly() =>
            Send(CmdIds.TakeWeeklyRewardCsReq, CmdIds.TakeWeeklyRewardScRsp, TakeWeeklyRewardScRsp.Parser);
        Task<TakeRepeatRewardScRsp> Repeat() =>
            Send(CmdIds.TakeRepeatRewardCsReq, CmdIds.TakeRepeatRewardScRsp, TakeRepeatRewardScRsp.Parser);
        try
        {
            T Load<T>(string file) where T : class => JsonConvert.DeserializeObject<T>(
                File.ReadAllText(Path.Combine(repository, "Config/Custom", file + ".json"))) ??
                throw new InvalidDataException(file);
            GameData.ActivityVersionRewardConfig = Load<ActivityVersionRewardConfig>("ActivityVersionReward");
            GameData.ActivityConfig = Load<ActivityConfig>("ActivityConfig");
            ConfigManager.Config.ServerOption.DailyResetHour = 0;
            var day = new DateOnly(2026, 1, 5);
            void Date(int i) => player.Data.FakeTimeDate = int.Parse(day.AddDays(i).ToString("yyyyMMdd"));
            Date(0);
            check("5.0 version rewards are in the schedule and login counts only once",
                (await Query()).MJBHFCPNLKP == 1 && (await Query()).KFLMINKOCEB == 1);
            check("no weekly payout before the threshold", (await Weekly()).JKCOAIGJMMM != 0);
            for (var i = 1; i <= 4; i++)
            {
                Date(i);
                var notify = await capture(async () => await manager.RefreshIfChanged());
                check("online refresh publishes the current weekly progress", notify.Any(f => f.Id == CmdIds.DataScNotify &&
                    DataScNotify.Parser.ParseFrom(f.Body).KFLMINKOCEB == i + 1));
            }
            Date(3);
            check("a repeated date cannot recount the week", (await Query()).KFLMINKOCEB == 5);
            var inventory = player.InventoryManager ?? throw new InvalidOperationException();
            var before = inventory.GetRemovableCount(236);
            var weekly = await Weekly();
            check("one listed reward enters inventory and stays claimed across queries",
                weekly.JKCOAIGJMMM == 0 && weekly.DJOBNPIAEJP.Single().ANOBABPHLLN == 1 &&
                inventory.GetRemovableCount(236) == before + 1 && (await Weekly()).JKCOAIGJMMM != 0 &&
                (await Query()).MAJAALIIMFK.SequenceEqual(new uint[] { 1 }));
            for (var week = 1; week <= 4; week++)
            for (var offset = 0; offset < 5; offset++)
            {
                Date(week * 7 + offset);
                manager.Refresh();
            }
            var savedReward = GameData.RewardDataData[3300003];
            GameData.RewardDataData.Remove(3300003);
            try
            {
                check("a missing middle reward leaves the first unpaid week claimable",
                    (await Weekly()).JKCOAIGJMMM != 0 && manager.Data.TakenIndexes.SequenceEqual([1]));
            }
            finally { GameData.RewardDataData[3300003] = savedReward; }
            check("listed weeks keep separate item lists", (await Weekly()).DJOBNPIAEJP
                .Select(r => r.ANOBABPHLLN).SequenceEqual(new uint[] { 2, 3, 4 }));
            var jade = player.Data.Hcoin;
            var gifts = inventory.GetRemovableCount(300061);
            var repeat = await Repeat();
            check("repeat week has its own claim and Hcoin amount",
                repeat.JKCOAIGJMMM == 0 && repeat.DJOBNPIAEJP.Single().ANOBABPHLLN == 5 &&
                player.Data.Hcoin == jade + 20 && (await Repeat()).JKCOAIGJMMM != 0 && player.Data.Hcoin == jade + 20);
            check("unavailable random pool leaves the sealed version gifts in inventory",
                inventory.GetRemovableCount(300061) == gifts + 3 && (await inventory.UseItem(300061)).Item1 != Retcode.RetSucc &&
                inventory.GetRemovableCount(300061) == gifts + 3);
            await using var db = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}");
            await db.OpenAsync();
            var stored = EntityStores.Map[typeof(PlayerVersionRewardData)].LoadAll(db).OfType<PlayerVersionRewardData>()
                .Single(x => x.Uid == player.Uid);
            check("version claim receipts survive an immediate reload", stored.TakenIndexes.SequenceEqual([1, 2, 3, 4, 5]));
            GameData.ActivityConfig.ScheduleData.RemoveAll(row => row.ActivityId == 5014801);
            check("a closed schedule advertises no version term", (await Query()).MJBHFCPNLKP == 0);
        }
        finally
        {
            player.Connection = null;
            GameData.ActivityVersionRewardConfig = original;
            GameData.ActivityConfig = oldSchedule;
            ConfigManager.Config.ServerOption.DailyResetHour = reset;
        }
    }
}
