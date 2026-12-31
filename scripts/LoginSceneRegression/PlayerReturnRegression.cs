using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Data.Excel;
using March7thHoney.Database;
using March7thHoney.Database.Activity;
using March7thHoney.Database.Generated;
using March7thHoney.Database.Inventory;
using March7thHoney.Database.PlayerReturn;
using March7thHoney.GameServer.Game.Activity.PlayerReturn;
using March7thHoney.GameServer.Game.BattlePass;
using March7thHoney.GameServer.Game.Friend;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using March7thHoney.Util;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;

internal static class PlayerReturnRegression
{
    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        var schedule = GameData.ActivityConfig;
        var config = ConfigManager.Config.ServerOption;
        var previous = (config.DailyResetHour, config.EnableQuest);
        var loadPass = GameData.BattlePassConfigData.Count == 0 && GameData.BattlePassLevelData.Count == 0 &&
                       GameData.BattlePassWeekConfigData.Count == 0;
        var player = new PlayerInstance(610202);
        var connection = new ProbeConnection(peer);
        var start = new DateOnly(2026, 1, 5);

        void Date(int offset) => player.Data.FakeTimeDate = int.Parse(start.AddDays(offset).ToString("yyyyMMdd"));
        async Task<T> Send<T>(int request, int reply, MessageParser<T> parser, IMessage? body = null)
            where T : IMessage<T>
        {
            var handler = HandlerManager.GetHandler(request) ?? throw new InvalidOperationException($"Missing {request}.");
            var frames = await capture(() => handler.OnHandle(connection, [], body?.ToByteArray() ?? []));
            return parser.ParseFrom(frames.Single(frame => frame.Id == reply).Body);
        }
        Task<PlayerReturnInfoQueryScRsp> Query() => Send(CmdIds.PlayerReturnInfoQueryCsReq,
            CmdIds.PlayerReturnInfoQueryScRsp, PlayerReturnInfoQueryScRsp.Parser);
        Task<PlayerReturnTakeRewardScRsp> Gift() => Send(CmdIds.PlayerReturnTakeRewardCsReq,
            CmdIds.PlayerReturnTakeRewardScRsp, PlayerReturnTakeRewardScRsp.Parser);
        Task<PlayerReturnSignScRsp> Sign(params KEHOGIENDKC[] entries)
        {
            var request = new PlayerReturnSignCsReq();
            request.AALGEFBLHEA.AddRange(entries);
            return Send(CmdIds.PlayerReturnSignCsReq, CmdIds.PlayerReturnSignScRsp, PlayerReturnSignScRsp.Parser, request);
        }
        static KEHOGIENDKC Day(uint day, uint choice = 0) => new()
        {
            AIBJEFAPGMN = day, DACCGMCONBP = choice, AuthkeyVer = (MMLAPDEBFJM)(choice == 0 ? 1 : 2)
        };

        Task<GetAllLineupDataScRsp> Teams() => Send(CmdIds.GetAllLineupDataCsReq, CmdIds.GetAllLineupDataScRsp,
            GetAllLineupDataScRsp.Parser);
        Task<SwitchLineupIndexScRsp> SwitchReturn() => Send(CmdIds.SwitchLineupIndexCsReq,
            CmdIds.SwitchLineupIndexScRsp, SwitchLineupIndexScRsp.Parser, new SwitchLineupIndexCsReq { Index = 1000 });
        Task<ReplaceLineupScRsp> Replace(uint index, uint first, uint second,
            AvatarType secondType = AvatarType.AvatarReturnAssistType) => Send(CmdIds.ReplaceLineupCsReq,
            CmdIds.ReplaceLineupScRsp, ReplaceLineupScRsp.Parser, new ReplaceLineupCsReq
            {
                Index = index,
                LineupSlotList =
                {
                    new LineupSlotData { Id = first, Slot = 0, AvatarType = AvatarType.AvatarReturnAssistType },
                    new LineupSlotData { Id = second, Slot = 1, AvatarType = secondType }
                }
            });
        Task<KFFEEDHEOOH> ChooseGroup(uint group) => Send(CmdIds.CEINLELLFLF, CmdIds.KFFEEDHEOOH,
            KFFEEDHEOOH.Parser, new CEINLELLFLF { ACDPGFLDFHK = group });
        Task<GetMultipleDropInfoScRsp> Drops() =>
            Send(CmdIds.GetMultipleDropInfoCsReq, CmdIds.GetMultipleDropInfoScRsp, GetMultipleDropInfoScRsp.Parser);
        Task<GetPlayerReturnMultiDropInfoScRsp> ReturnDrops() => Send(CmdIds.GetPlayerReturnMultiDropInfoCsReq,
            CmdIds.GetPlayerReturnMultiDropInfoScRsp, GetPlayerReturnMultiDropInfoScRsp.Parser);
        Task<TakeReturnExtraHcoinRewardScRsp> Extra() => Send(CmdIds.TakeReturnExtraHcoinRewardCsReq,
            CmdIds.TakeReturnExtraHcoinRewardScRsp, TakeReturnExtraHcoinRewardScRsp.Parser);
        async Task Relog(int inactive, bool realLogin = false)
        {
            player.Connection = null;
            player.Data.LastActiveTime = inactive == 0 ? 0 : Extensions.GetUnixSec() - inactive * 86400L;
            player = new PlayerInstance(player.Data);
            await player.OnGetToken();
            connection.Player = player;
            player.Connection = connection;
            if (realLogin) await capture(async () => await player.OnLogin());
            else await player.GetComponent<PlayerReturnManager>().OnLogin();
        }

        try
        {
            GameData.ActivityConfig = JsonConvert.DeserializeObject<ActivityConfig>(
                File.ReadAllText(Path.Combine(repository, "Config/Custom/ActivityConfig.json"))) ??
                throw new InvalidDataException("Missing activity schedule.");
            // LoginSceneRegression loads the binary snapshot directly. Production startup also reads
            // the optional pass tables from the selected raw resources after loading a cache.
            if (loadPass)
            {
                ResourceManager.LoadSingleExcelResource(typeof(BattlePassConfigExcel));
                ResourceManager.LoadSingleExcelResource(typeof(BattlePassLevelExcel));
                ResourceManager.LoadSingleExcelResource(typeof(BattlePassWeekConfigExcel));
            }
            config.DailyResetHour = 0;
            config.EnableQuest = true;
            Date(0);
            await player.InitializeAsync();
            connection.Player = player;
            player.Connection = connection;
            var scheduleInfo = await Send(CmdIds.GetActivityScheduleConfigCsReq,
                CmdIds.GetActivityScheduleConfigScRsp, GetActivityScheduleConfigScRsp.Parser);
            check("Starlit Homecoming uses the current module without reviving the old event",
                scheduleInfo.ScheduleData.Any(row => row.ActivityId == 1020201) &&
                scheduleInfo.ScheduleData.All(row => row.ActivityId != 1001901));
            var ready = new[] { CmdIds.PlayerReturnInfoQueryCsReq, CmdIds.PlayerReturnTakeRewardCsReq,
                CmdIds.PlayerReturnSignCsReq, CmdIds.PlayerReturnTakePointRewardCsReq,
                CmdIds.GetPlayerReturnMultiDropInfoCsReq, CmdIds.TakeReturnExtraHcoinRewardCsReq }
                .All(id => HandlerManager.GetHandler(id) != null);
            check("the return module answers the login, gift, sign, points, bonus and extra Jade requests", ready);
            if (!ready) return;
            check("a fresh account has no return window and cannot claim rewards",
                (await Query()).NAJPHJOFGBB is { Status: (PJIMOBKFDNP)0 } &&
                (await Gift()).Retcode != 0 && (await Sign(Day(1))).Retcode != 0);
            var missions = player.MissionManager ?? throw new InvalidDataException("No mission manager.");
            missions.Data.EnableMissionOverride = false;
            player.Data.Level = 10;
            await Relog(90);
            check("disabled mission checks do not fabricate the return story prerequisite",
                (await Query()).NAJPHJOFGBB.PDHOMKKMEME == 0);
            missions.Data.FinishedMainMissionIds.Add(1010403);
            player.Data.Level = 9;
            await Relog(90);
            check("the return campaign requires Trailblaze Level 10", (await Query()).NAJPHJOFGBB.PDHOMKKMEME == 0);
            player.Data.Level = 10;
            await Relog(0);
            check("a missing previous activity time cannot count as offline", (await Query()).NAJPHJOFGBB.PDHOMKKMEME == 0);
            await Relog(13);
            check("an active account receives no return drop or Jade allowance",
                (await ReturnDrops()).FAFFFJGJHHC.Count == 0 && (await Extra()).Retcode != 0);
            await capture(async () => await player.TryEnterScene(1000101, 0, false));
            await Relog(14, true);
            var first = await Query();
            var info = first.NAJPHJOFGBB;
            check("the login request exposes period 32 with one actual sign-in and a 21-day window",
                first.Retcode == 0 && first.HDGPODMDLBL == 1 && (int)info.Status == 1 &&
                info.PDHOMKKMEME == 32 && info.KAMECNCKNAB == 1 && info.StartTime > 0 &&
                info.FinishTime - info.StartTime == 21 * 86400L &&
                (await Query()).NAJPHJOFGBB.KAMECNCKNAB == 1 && (await Extra()).Retcode != 0);
            var normalTeam = (await Teams()).CurIndex;
            var rosterBefore = player.AvatarManager?.GetOwnedAvatars().Select(avatar => avatar.BaseAvatarId).ToArray() ?? [];
            var canSelect = info.NFFOAHMFCMD && HandlerManager.GetHandler(CmdIds.CEINLELLFLF) != null;
            check("the 4.8.51 return campaign offers the configured assistance groups", canSelect);
            if (canSelect)
            {
                check("the selected pair is validated against PlayerReturnAssist and survives the next query",
                    (await ChooseGroup(99)).Retcode != 0 &&
                    (await ChooseGroup(1)) is { Retcode: 0, ACDPGFLDFHK: 1 } &&
                    (await Query()).NAJPHJOFGBB.ACDPGFLDFHK == 1);
                check("return loans cannot leak into a regular team or mix assistance groups",
                    (await Replace(normalTeam, 3721403, 3721409)).Retcode != 0 &&
                    (await Replace(1000, 3721403, 3721401)).Retcode != 0 &&
                    (await SwitchReturn()).Retcode != 0 && (await Teams()).CurIndex == normalTeam);
                var built = await Replace(1000, 3721403, 3721409);
                var switched = await SwitchReturn();
                var team = await Teams();
                check("the dedicated return team carries trial IDs and type 9 without granting the characters",
                    built.Retcode == 0 && switched.Retcode == 0 && team.CurIndex == 1000 &&
                    team.LineupList.Single(row => row.Index == 1000).AvatarList
                        .Where(slot => slot.AvatarType == AvatarType.AvatarReturnAssistType)
                        .Select(slot => slot.Id).SequenceEqual([3721403u, 3721409u]) &&
                    player.AvatarManager?.GetOwnedAvatars().Select(avatar => avatar.BaseAvatarId)
                        .SequenceEqual(rosterBefore) == true);
                var unrelated = new PlayerInstance(610203);
                var assist = AssistRewardService.Get(unrelated.Uid);
                var beforeUnits = assist.TotalAssists;
                await AssistRewardService.CreditBattle(player, new PVEBattleResultCsReq
                {
                    EndStatus = BattleEndStatus.BattleEndWin,
                    Stt = new BattleStatistics
                    {
                        BattleAvatarList =
                        {
                            new AvatarBattleInfo
                            {
                                AvatarType = AvatarType.AvatarReturnAssistType, Id = 3721403,
                                AssistUid = (uint)unrelated.Uid
                            }
                        }
                    }
                }, []);
                check("a return loan has no friend owner even when the result includes an unrelated UID",
                    assist.TotalAssists == beforeUnits);
                check("an own avatar the client offers at full level can join the return team",
                    (await Replace(1000, 3721403, (uint)rosterBefore.FirstOrDefault(),
                        AvatarType.AvatarUpgradeAvailableType)).Retcode == 0);
                check("switching groups retires the old team and restores the previous regular lineup",
                    (await ChooseGroup(2)).Retcode == 0 && (await Teams()).CurIndex == normalTeam &&
                    (await Replace(1000, 3721403, 3721409)).Retcode != 0 &&
                    (await Replace(1000, 3721401, 3721414)).Retcode == 0 &&
                    (await SwitchReturn()).Retcode == 0);
            }
            var quests = player.QuestManager ?? throw new InvalidDataException("No return quests.");
            var inventory = player.InventoryManager ?? throw new InvalidDataException("No return inventory.");
            check("the return login starts only the configured power quests",
                Enumerable.Range(7000023, 3).All(id => quests.GetQuestStatus(id) == QuestStatus.QuestDoing));
            var stale = await Send(CmdIds.PlayerReturnTakePointRewardCsReq,
                CmdIds.PlayerReturnTakePointRewardScRsp, PlayerReturnTakePointRewardScRsp.Parser,
                new PlayerReturnTakePointRewardCsReq { DACCGMCONBP = 11, GMKKBFHOMCM = 1 });
            check("a previous period point reward is unavailable when KeyPointID is empty",
                stale.Retcode != 0 && info.MNMJCNOLIII == 0 && info.KMMNJBAEMAB.Count == 0);

            var credits = player.Data.Scoin;
            var tears = inventory.GetRemovableCount(110101);
            var package = GameData.RewardDataData[160007];
            GameData.RewardDataData.Remove(160007);
            try
            {
                check("a missing second return package leaves the gift and balance untouched",
                    (await Gift()).Retcode != 0 && !(await Query()).NAJPHJOFGBB.IsTakenReward &&
                    player.Data.Scoin == credits && inventory.GetRemovableCount(110101) == tears);
            }
            finally { GameData.RewardDataData[160007] = package; }
            var gift = await Gift();
            check("the complete return gift commits once with its inventory grant",
                gift.Retcode == 0 && gift.GPFMEDKPEAJ.ItemList_.Any(item => item.ItemId == 110610 && item.Num == 6) &&
                (await Gift()).Retcode != 0 && (await Query()).NAJPHJOFGBB.IsTakenReward &&
                player.Data.Scoin == credits + 120000 && inventory.GetRemovableCount(110101) == tears + 100);

            var jade = player.Data.Hcoin;
            check("future and duplicate days cannot partially credit a sign-in batch",
                (await Sign(Day(1), Day(2))).Retcode != 0 && (await Sign(Day(1), Day(1))).Retcode != 0 &&
                player.Data.Hcoin == jade && (await Query()).NAJPHJOFGBB.KCHPDJINNLH.Count == 0);
            var dayOne = await Sign(Day(1));
            check("the first return sign-in has its own receipt and cannot repeat",
                dayOne.Retcode == 0 && dayOne.AALGEFBLHEA.Single().AIBJEFAPGMN == 1 &&
                dayOne.GPFMEDKPEAJ.Single().ItemList_.Any(item => item.ItemId == 235 && item.Num == 600) &&
                (await Sign(Day(1))).Retcode != 0 && player.Data.Hcoin == jade + 200);
            Date(3);
            var second = await Query();
            check("a gap advances elapsed days but counts only the next actual login",
                second.HDGPODMDLBL == 4 && second.NAJPHJOFGBB.KAMECNCKNAB == 2 &&
                (await Sign(Day(3))).Retcode != 0);
            var cones = inventory.Data.EquipmentItems.Count;
            check("a forged optional reward and invalid sign type leave day two claimable",
                (await Sign(Day(2), Day(2, 160005))).Retcode != 0 &&
                (await Sign(new KEHOGIENDKC { AIBJEFAPGMN = 2 })).Retcode != 0 &&
                inventory.Data.EquipmentItems.Count == cones && player.Data.Hcoin == jade + 200);
            check("day two allows the selected light cone to be deferred",
                (await Sign(Day(2))).Retcode == 0 && (await Query()).NAJPHJOFGBB.ELKOPDBOMAD.Count == 0);
            Date(4);
            var chosen = await Sign(Day(3), Day(2, 1000029));
            var updated = (await Query()).NAJPHJOFGBB;
            check("a deferred light cone and the next sign day share an ordered atomic receipt",
                chosen.Retcode == 0 && chosen.GPFMEDKPEAJ.Count == 2 &&
                chosen.GPFMEDKPEAJ[1].ItemList_.Single() is { ItemId: 21064, UniqueId: > 0, Rank: 1, Level: 1 } &&
                (await Sign(Day(2, 1000021))).Retcode != 0 && updated.ELKOPDBOMAD.SequenceEqual([2u]) &&
                updated.KCHPDJINNLH.SequenceEqual([1u, 2u, 3u]) &&
                inventory.Data.EquipmentItems.Count == cones + 1 && player.Data.Hcoin == jade + 600);

            var activity = player.ActivityManager ?? throw new InvalidDataException("No activity manager.");
            var bonus = GameData.ActivityConfig.ScheduleData.Single(row => row.ActivityId == 1010801);
            activity.Data.MultipleDropCounts[10001] = new MultipleDropCount { Start = bonus.BeginTime, Used = 83 };
            var pools = (await ReturnDrops()).FAFFFJGJHHC;
            check("the personal calyx and relic pools have separate total and consumed counts",
                pools.Any(row => row.PanelId == 20002 && row.TotalCount == 42 && row.KFBIODICKGC == 0) &&
                pools.Any(row => row.PanelId == 20003 && row.TotalCount == 4 && row.NEKCONMFFFE == 4));
            static uint Remaining(GetMultipleDropInfoScRsp data, uint row) =>
                data.MOPAGKNEMOD.SingleOrDefault(entry => entry.Id == row)?.CLLFACKFNBO ?? uint.MaxValue;
            Task<CocoonSweepScRsp> Sweep() => Send(CmdIds.CocoonSweepCsReq,
                CmdIds.CocoonSweepScRsp, CocoonSweepScRsp.Parser, new CocoonSweepCsReq { CocoonId = 1001 });
            player.Data.Stamina = 20;
            var swept = await Sweep();
            var afterSweep = await Drops();
            check("a sweep spends the last version drop before the first personal drop and charges power",
                swept.Retcode == 0 && swept.MultipleDropData.ItemList_.Count > 0 &&
                Remaining(afterSweep, 10001) == 0 && Remaining(afterSweep, 20002) == 41 &&
                Remaining(afterSweep, 20003) == 4 && quests.GetQuestProgress(7000023) == 20);
            check("a rejected return sweep has no grant or quota cost",
                (await Sweep()).Retcode != 0 && Remaining(await Drops(), 20002) == 41);
            player.Data.Stamina = 100;
            async Task<PVEBattleResultScRsp> Battle(BattleEndStatus status)
            {
                var result = await Send(CmdIds.StartCocoonStageCsReq, CmdIds.StartCocoonStageScRsp,
                    StartCocoonStageScRsp.Parser, new StartCocoonStageCsReq { CocoonId = 1001, Wave = 2 });
                var stage = result.BattleInfo ?? throw new InvalidDataException("Missing calyx.");
                if (canSelect)
                    check("the battle itself uses the active return pair and locks the selection through settlement",
                        stage.BattleAvatarList.Where(a => a.AvatarType == AvatarType.AvatarReturnAssistType)
                            .Select(a => a.Id).SequenceEqual([3721401u, 3721414u]) &&
                        (await ChooseGroup(3)).Retcode != 0);
                return await Send(CmdIds.PVEBattleResultCsReq, CmdIds.PVEBattleResultScRsp, PVEBattleResultScRsp.Parser,
                    new PVEBattleResultCsReq
                    {
                        StageId = (uint)stage.StageId, BattleId = (uint)stage.BattleId, EndStatus = status,
                        Stt = new BattleStatistics()
                    });
            }
            var defeat = await Battle(BattleEndStatus.BattleEndLose);
            check("a lost calyx battle leaves the return quota intact",
                defeat.MultipleDropData.ItemList_.Count == 0 && Remaining(await Drops(), 20002) == 41);
            var victory = await Battle(BattleEndStatus.BattleEndWin);
            check("a two-run victory and sweep draw from the same return allowance",
                victory.MultipleDropData.ItemList_.Count > 0 && Remaining(await Drops(), 20002) == 39);
            player.Data.Stamina = 80;
            await Sweep();
            var progress = await Send(CmdIds.GetQuestDataCsReq, CmdIds.GetQuestDataScRsp, GetQuestDataScRsp.Parser);
            check("the server publishes real Trailblaze Power progress on all active return quests",
                progress.QuestList.Any(q => q.Id == 7000023 && q.Status == QuestStatus.QuestFinish && q.Progress == 120) &&
                progress.QuestList.Any(q => q.Id == 7000024 && q.Status == QuestStatus.QuestDoing && q.Progress == 120));

            var pass = player.GetComponent<BattlePassManager>();
            if (pass.Available)
            {
                var originalExp = pass.ToProto().Exp;
                quests.ResetQuestState(2000201, QuestStatus.QuestFinish);
                quests.ResetQuestState(2000202, QuestStatus.QuestFinish);
                var normal = await Send(CmdIds.TakeQuestRewardCsReq, CmdIds.TakeQuestRewardScRsp,
                    TakeQuestRewardScRsp.Parser, new EMHALMBFHKG { ODJIJFJCHHB = { 2000201 } });
                var optional = await Send(CmdIds.TakeQuestOptionalRewardCsReq, CmdIds.TakeQuestOptionalRewardScRsp,
                    TakeQuestOptionalRewardScRsp.Parser, new TakeQuestOptionalRewardCsReq { QuestId = 2000202 });
                check("both pass quest claim handlers award the return bonus and direct grants do not",
                    normal.Reward.ItemList_.Any(item => item.ItemId == 52 && item.Num == 3150) &&
                    optional.Reward.ItemList_.Any(item => item.ItemId == 52 && item.Num == 3150) &&
                    pass.ToProto().Exp == originalExp + 6300 && await pass.AddExp(100) &&
                    pass.ToProto().Exp == originalExp + 6400);
            }
            else Console.WriteLine("SKIP return pass bonus requires an active pass.");

            var db = DatabaseHelper.Instance ?? throw new InvalidOperationException("Missing temporary database.");
            db.SaveUidData(player.Uid);
            await using (var sql = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}"))
            {
                await sql.OpenAsync();
                var stored = EntityStores.Map[typeof(PlayerReturnData)].LoadAll(sql).OfType<PlayerReturnData>()
                    .Single(row => row.Uid == player.Uid).Current;
                var equipment = EntityStores.Map[typeof(InventoryData)].LoadAll(sql).OfType<InventoryData>()
                    .Single(row => row.Uid == player.Uid).EquipmentItems;
                check("SQLite stores the gift, sign days, selected cone and spent quota together",
                    stored is { GiftTaken: true, CalyxUsed: 11, RelicUsed: 0 } &&
                    stored.SignedDays.SequenceEqual([1u, 2u, 3u]) && stored.OptionalDays.SequenceEqual([2u]) &&
                    equipment.Any(item => item.ItemId == 21064));
            }
            await Relog(1);
            var restored = (await Query()).NAJPHJOFGBB;
            check("relogin restores the same return session without a new receipt",
                restored.StartTime == info.StartTime && restored.KAMECNCKNAB == 3 && restored.IsTakenReward &&
                (await Gift()).Retcode != 0 && (await Sign(Day(2, 1000029))).Retcode != 0 &&
                Remaining(await Drops(), 20002) == 31);
            if (canSelect)
                check("the selected return pair reloads with the dedicated team",
                    restored.ACDPGFLDFHK == 2 && (await Teams()).CurIndex == 1000);
            Date(21);
            var expiry = await capture(async () => await player.GetComponent<PlayerReturnManager>().RefreshIfChanged());
            if (canSelect)
                check("an online expiry syncs the restored team without waiting for a new login",
                    expiry.Any(frame => frame.Id == CmdIds.SyncLineupNotify &&
                        SyncLineupNotify.Parser.ParseFrom(frame.Body).Lineup.Index == normalTeam));
            check("expiry prevents further grants and removes the personal pools",
                (int)(await Query()).NAJPHJOFGBB.Status == 0 && (await Gift()).Retcode != 0 &&
                (await ReturnDrops()).FAFFFJGJHHC.Count == 0 &&
                player.QuestManager?.GetQuestStatus(7000024) == QuestStatus.QuestNone);
            if (canSelect)
                check("expired loans are removed and the original team remains playable",
                    (await SwitchReturn()).Retcode != 0 && (await ChooseGroup(2)).Retcode != 0 &&
                    (await Teams()).CurIndex == normalTeam && (await Teams()).LineupList.All(row => row.Index != 1000));
            Date(39);
            await Relog(14);
            check("the previous start still enforces the forty-day cooldown",
                (int)(await Query()).NAJPHJOFGBB.Status == 0);
            Date(95);
            await Relog(90);
            var next = (await Query()).NAJPHJOFGBB;
            check("the next qualified login resets only the new session and offers the long-absence reward",
                next.OCPLGILCPPN && next.StartTime > info.FinishTime && !next.IsTakenReward &&
                next.KCHPDJINNLH.Count == 0 && next.ELKOPDBOMAD.Count == 0 &&
                Remaining(await Drops(), 20002) == 42 && player.QuestManager?.GetQuestProgress(7000024) == 0);
            var initial = await Extra();
            check("only a long absence unlocks the first Fuel claim and its receipt",
                initial.Retcode == 0 && initial.CFCNIPLEKON == 1 &&
                initial.Reward.ItemList_.Any(item => item.ItemId == 201 && item.Num == 1) &&
                (await Extra()).Retcode != 0);
            await Sign(Day(1));
            var nextInventory = player.InventoryManager ?? throw new InvalidDataException("Missing inventory.");
            var beforeEarned = player.Data.Hcoin;
            var earn = await capture(async () => await nextInventory.HandleReward(201));
            check("the return sign-in never funds its own bonus and an ordinary Jade reward updates once",
                earn.Any(frame => frame.Id == CmdIds.PlayerReturnExtraHcoinProgressScNotify &&
                    PlayerReturnExtraHcoinProgressScNotify.Parser.ParseFrom(frame.Body).HBPKGODMJNK == 1) &&
                (await Query()).NAJPHJOFGBB.HBPKGODMJNK == 1 && (await Extra()).Retcode != 0);
            await capture(async () => await nextInventory.AddItem(1, 299, false));
            var bonusJade = await Extra();
            var afterEarned = (await Query()).NAJPHJOFGBB;
            check("the long-absence Jade track credits earned thresholds once without recursive progress",
                bonusJade.Retcode == 0 && bonusJade.CFCNIPLEKON == 3 &&
                bonusJade.Reward.ItemList_.Any(item => item.ItemId == 1 && item.Num == 300) &&
                afterEarned.HBPKGODMJNK == 300 && afterEarned.CFCNIPLEKON == 3 &&
                player.Data.Hcoin == beforeEarned + 600 && (await Extra()).Retcode != 0);
        }
        finally
        {
            player.Connection = null;
            if (loadPass)
            {
                GameData.BattlePassConfigData.Clear();
                GameData.BattlePassLevelData.Clear();
                GameData.BattlePassWeekConfigData.Clear();
            }
            GameData.ActivityConfig = schedule;
            (config.DailyResetHour, config.EnableQuest) = previous;
        }
    }
}
