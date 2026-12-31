using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.ChallengeChief;
using March7thHoney.Database.Generated;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.ChallengeChief;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;

internal static class ChallengeChiefRegression
{
    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        var saved = GameData.ChallengeChiefConfig;
        var config = JsonConvert.DeserializeObject<ChallengeChiefConfig>(
            File.ReadAllText(Path.Combine(repository, "Config/Custom/ChallengeChief.json"))) ??
            throw new InvalidDataException("Missing ChallengeChief.json.");
        var player = new PlayerInstance(60820);
        var friend = new PlayerInstance(60821);
        try
        {
            GameData.ChallengeChiefConfig = config;
            await player.InitializeAsync();
            await friend.InitializeAsync();
            var manager = player.GetComponent<ChallengeChiefManager>();
            var missions = player.MissionManager ?? throw new InvalidOperationException("Missing mission manager.");
            var own = player.AvatarManager ?? throw new InvalidOperationException("Missing own avatars.");
            var owner = friend.AvatarManager ?? throw new InvalidOperationException("Missing friend's avatars.");
            var friends = player.FriendManager ?? throw new InvalidOperationException("Missing friend data.");
            var other = friend.FriendManager ?? throw new InvalidOperationException("Missing friend data.");
            await own.AddAvatar(1001, false, false);
            await owner.AddAvatar(1002, false, false);
            await owner.AddAvatar(1003, false, false);
            var connection = new ProbeConnection(peer) { Player = player };
            player.Connection = connection;

            Task<List<(ushort Id, byte[] Body)>> Send(int id, IMessage? message = null)
            {
                var handler = HandlerManager.GetHandler(id) ?? throw new InvalidOperationException($"Missing handler {id}.");
                return capture(() => handler.OnHandle(connection, [], message?.ToByteArray() ?? []));
            }
            async Task<NALDCOODMNG> Query()
            {
                var frames = await Send(CmdIds.DHCCFHHMAPH);
                return NALDCOODMNG.Parser.ParseFrom(frames.Single(frame => frame.Id == CmdIds.NALDCOODMNG).Body);
            }
            async Task<(uint Code, SceneBattleInfo? Info)> Start(uint id, params AvatarIdentifier[] team)
            {
                var request = new JCBDHNHHBBO { DGAJAEMIAAI = id };
                request.IDLHCIHGLFI.AddRange(team);
                var frames = await Send(CmdIds.JCBDHNHHBBO, request);
                var ack = frames.FindIndex(frame => frame.Id == CmdIds.EBEANPDEEHD);
                var stage = frames.FindIndex(frame => frame.Id == CmdIds.SceneEnterStageScRsp);
                if (ack < 0 || stage >= 0 && stage <= ack) throw new InvalidDataException("Incorrect Ember Hunt entry order.");
                var response = EBEANPDEEHD.Parser.ParseFrom(frames[ack].Body);
                return (response.JKCOAIGJMMM, stage >= 0 ? SceneEnterStageScRsp.Parser.ParseFrom(frames[stage].Body).BattleInfo : null);
            }
            static PVEBattleResultCsReq Result(SceneBattleInfo battle, BattleEndStatus status, uint turns,
                double actionValue, uint specialProgress = 0)
            {
                var request = new PVEBattleResultCsReq
                {
                    EndStatus = status, BattleId = battle.BattleId, StageId = battle.StageId,
                    Stt = new BattleStatistics { RoundCnt = turns, TotalDelayCumulate = actionValue }
                };
                var ids = battle.BattleTargetInfo[5].BattleTargetList_;
                request.Stt.BattleTargetInfo[5] = new BattleTargetList
                {
                    BattleTargetList_ =
                    {
                        new BattleTarget { Id = ids[0].Id, Progress = 1 },
                        new BattleTarget { Id = ids[1].Id, Progress = specialProgress },
                        new BattleTarget { Id = ids[1].Id, Progress = specialProgress },
                        new BattleTarget { Id = ids[2].Id, Progress = turns },
                        new BattleTarget { Id = 99999999, Progress = 9999 }
                    }
                };
                return request;
            }
            static LHPKCLOCNOD? Settlement(List<(ushort Id, byte[] Body)> frames) =>
                frames.Where(frame => frame.Id == CmdIds.LHPKCLOCNOD)
                    .Select(frame => LHPKCLOCNOD.Parser.ParseFrom(frame.Body)).SingleOrDefault();
            async Task<SceneBattleInfo> Begin(uint boss, params AvatarIdentifier[] team)
            {
                var started = await Start(boss, team);
                return started.Info ?? throw new InvalidOperationException($"Ember Hunt start {boss}: {started.Code}");
            }

            var main = new AvatarIdentifier { AvatarType = AvatarType.AvatarFormalType, Id = 1001 };
            AvatarIdentifier Borrow(uint id) => new()
                { AvatarType = AvatarType.AvatarAssistType, Id = id, AssistUid = (uint)friend.Uid };
            player.Data.WorldLevel = 4;
            missions.Data.EnableMissionOverride = true;
            missions.Data.SetMainMissionStatus(1000505, MissionPhaseEnum.Finish);
            check("Ember Hunt allows its book before the Equilibrium 5 challenge opens",
                player.QuestManager?.FuncUnlockChecker.GetUnlockStatus(4300) == true &&
                !player.QuestManager.FuncUnlockChecker.GetUnlockStatus(1206) &&
                (await Query()).HFLOPHNBKGN.Count == 0 &&
                (await Start(601, main)).Code == (uint)Retcode.RetChallengeNotUnlock);
            player.Data.WorldLevel = 5;
            check("Ember Hunt unlock and boss stages come from the local 5.0 tables",
                player.QuestManager?.FuncUnlockChecker.GetUnlockStatus(1206) == true &&
                config.Challenges.Count == 2 && config.Challenges.All(boss =>
                    GameData.StageConfigData.ContainsKey(boss.EventId) &&
                    boss.BattleTargetList.All(id => config.GetTarget(id) != null) &&
                    boss.TargetRewardList.All(GameData.RewardDataData.ContainsKey)));
            missions.Data.EnableMissionOverride = false;
            check("Ember Hunt rejects invalid bosses, teams, borrowed avatars and duplicate slots",
                (await Start(99, main)).Code != 0 && (await Start(601)).Code != 0 &&
                (await Start(601, main, main)).Code != 0 &&
                (await Start(601, new AvatarIdentifier { AvatarType = AvatarType.AvatarTrialType, Id = 1001 })).Code != 0 &&
                (await Start(601, main, Borrow(1002))).Code != 0 && player.BattleInstance == null);
            friends.FriendData.FriendDetailList[friend.Uid] = new();
            other.FriendData.FriendDetailList[player.Uid] = new();
            owner.Data.AssistAvatars = [1002, 1003];
            check("Ember Hunt only accepts a single published support",
                (await Start(601, main, Borrow(1002), Borrow(1003))).Code != 0);
            owner.Data.AssistAvatars = [1002];
            check("Ember Hunt rejects a friend's unpublished avatar",
                (await Start(601, main, Borrow(1003))).Code != 0);
            var battle = await Begin(601, main, Borrow(1002));
            check("Ember Hunt starts the right boss, support owner and ordered targets",
                battle.StageId == 106001 && battle.BattleAvatarList.Count == 2 &&
                battle.BattleAvatarList[1].AssistUid == friend.Uid &&
                battle.BattleTargetInfo[5].BattleTargetList_.Select(t => t.Id).SequenceEqual([6006011u, 6006012u, 6006013u]) &&
                (await Query()).IODKLFENPAL == 601);
            check("an in-flight start cannot overwrite the active Ember Hunt encounter",
                (await Start(602, main)).Code == (uint)Retcode.RetInBattleNow &&
                player.BattleInstance?.BattleId == battle.BattleId);
            var stale = Result(battle, BattleEndStatus.BattleEndWin, 1, 100, 2);
            stale.BattleId++;
            check("a stale Ember Hunt result cannot take the next battle",
                Settlement(await Send(CmdIds.PVEBattleResultCsReq, stale)) == null &&
                player.BattleInstance?.BattleId == battle.BattleId && manager.Data.Challenges.Count == 0);
            var wrongHelper = Result(battle, BattleEndStatus.BattleEndWin, 1, 100, 2);
            wrongHelper.Stt.BattleAvatarList.Add(new AvatarBattleInfo
                { AvatarType = AvatarType.AvatarAssistType, AssistUid = (uint)friend.Uid + 5 });
            check("an Ember Hunt report cannot redirect the support owner",
                Settlement(await Send(CmdIds.PVEBattleResultCsReq, wrongHelper)) == null &&
                player.BattleInstance?.BattleId == battle.BattleId);
            var lost = Settlement(await Send(CmdIds.PVEBattleResultCsReq,
                Result(battle, BattleEndStatus.BattleEndLose, 1, 100, 2)));
            check("a defeat returns the result page without stars, discovery or payout",
                lost is { EKFDEEHCKDH: false } && manager.Data.Challenges.Count == 0 &&
                manager.Data.DiscoveredMonsterGroups.Count == 0);
            await Send(CmdIds.ILKKBOOJKJK);
            var upgraded = main.Clone();
            upgraded.AvatarType = AvatarType.AvatarUpgradeAvailableType;
            var quit = await Begin(601, upgraded);
            check("Ember Hunt accepts an own avatar the client offers at full level",
                quit.BattleAvatarList.Single().Id == 1001);
            await Send(CmdIds.PVEBattleResultCsReq, Result(quit, BattleEndStatus.BattleEndQuit, 0, 0));
            check("quitting an Ember Hunt clears the transient encounter", (await Query()).IODKLFENPAL == 0);

            var initial = player.Data.Hcoin;
            var first = await Begin(601, main, Borrow(1002));
            var won = Result(first, BattleEndStatus.BattleEndWin, 5, 455);
            // A copy of a target in the generic quests bucket cannot upgrade the boss's mechanic objective.
            won.Stt.BattleTargetInfo[2] = new BattleTargetList
            {
                BattleTargetList_ = { new BattleTarget { Id = 6006012, Progress = 2 } }
            };
            var firstFrames = await Send(CmdIds.PVEBattleResultCsReq, won);
            var record = Settlement(firstFrames);
            check("a five-round clear earns only the defeat target despite the numeric comparison in the table",
                record is { EKFDEEHCKDH: true, DGAJAEMIAAI: 601 } &&
                record.IDCGICECPHO.KGJINKOJGMI.SequenceEqual([6006011u]) &&
                player.Data.Hcoin == initial + 20 &&
                firstFrames.FindIndex(f => f.Id == CmdIds.LHPKCLOCNOD) < firstFrames.FindIndex(f => f.Id == CmdIds.PVEBattleResultScRsp));
            await Send(CmdIds.PVEBattleResultCsReq, won);
            await Send(CmdIds.ILKKBOOJKJK);
            check("replaying settlement or leaving cannot duplicate the star reward",
                player.Data.Hcoin == initial + 20 && (await Query()).IODKLFENPAL == 0);

            var second = await Begin(601, main);
            var secondFrames = await Send(CmdIds.PVEBattleResultCsReq,
                Result(second, BattleEndStatus.BattleEndWin, 2, 182.5, 2));
            check("a faster clear keeps all earned targets and pays only the two new rewards",
                Settlement(secondFrames)?.IDCGICECPHO is
                    { KGJINKOJGMI.Count: 3, MEBBLBMFJMP: 2, LIHEPONEGOB: 182.5, KHBJOAHCCCE.Count: 1 } &&
                manager.Data.Challenges[601].RewardedTargets.Count == 3 &&
                manager.Data.DiscoveredMonsterGroups.SequenceEqual([6013010]) &&
                player.Data.Hcoin == initial + 60 && secondFrames.All(frame => frame.Id != CmdIds.BadgeInfoScNotify));
            await Send(CmdIds.ILKKBOOJKJK);
            var replay = await Begin(601, main);
            await Send(CmdIds.PVEBattleResultCsReq, Result(replay, BattleEndStatus.BattleEndWin, 4, 300, 1));
            check("a weaker Ember Hunt replay preserves the best team and time",
                manager.Data.Challenges[601] is { ConsumedActionValue: 182.5, ConsumedRoundCount: 2 } &&
                player.Data.Hcoin == initial + 60);
            await Send(CmdIds.ILKKBOOJKJK);

            var broken = await Begin(602, main);
            var missing = GameData.RewardDataData[102502];
            GameData.RewardDataData.Remove(102502);
            List<(ushort Id, byte[] Body)> brokenFrames;
            try
            {
                brokenFrames = await Send(CmdIds.PVEBattleResultCsReq,
                    Result(broken, BattleEndStatus.BattleEndWin, 3, 180, 2));
            }
            finally
            {
                GameData.RewardDataData[102502] = missing;
            }
            check("an incomplete reward table keeps achievements retryable and pays nothing partially",
                manager.Data.Challenges[602] is { AchievedTargets.Count: 3, RewardedTargets.Count: 0 } &&
                player.Data.Hcoin == initial + 60 &&
                Settlement(brokenFrames)?.ENGHMIAMPLG?.ItemList_.Count == 0);
            await Send(CmdIds.ILKKBOOJKJK);
            var retry = await Begin(602, main);
            await Send(CmdIds.PVEBattleResultCsReq, Result(retry, BattleEndStatus.BattleEndWin, 4, 220));
            var final = await Query();
            check("the next clear retries unpaid stars and keeps the earlier best result",
                player.Data.Hcoin == initial + 120 && manager.Data.Challenges[602].RewardedTargets.Count == 3 &&
                final.HFLOPHNBKGN.Single(x => x.DGAJAEMIAAI == 602).LIHEPONEGOB == 180 &&
                final.LGPIIBOEMOG.ToHashSet().SetEquals([6013010u, 5024020u]));
            var badge = brokenFrames.Where(f => f.Id == CmdIds.BadgeInfoScNotify)
                .Select(f => BadgeInfoScNotify.Parser.ParseFrom(f.Body)).SingleOrDefault();
            var badgeQuery = await Send(CmdIds.EJBNBFIIBGM);
            var badges = GetBadgeInfoScRsp.Parser.ParseFrom(badgeQuery.Single(f => f.Id == CmdIds.GetBadgeInfoScRsp).Body);
            check("the six-star permanent badge appears in both the unlock notify and subsequent handbook query",
                badge?.AIANIJCIBGE.CPMCCCODGAB is [{ EIKLMFPMJJD: 230903, ExpireTime: uint.MaxValue }] &&
                badges.AIANIJCIBGE.Equals(badge.AIANIJCIBGE));

            var database = DatabaseHelper.Instance ?? throw new InvalidOperationException("Missing temporary database.");
            database.SaveUidData(player.Uid);
            await using var sqlite = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}");
            await sqlite.OpenAsync();
            var stored = EntityStores.Map[typeof(PlayerChallengeChiefData)].LoadAll(sqlite)
                .OfType<PlayerChallengeChiefData>().Single(row => row.Uid == player.Uid);
            check("Ember Hunt progression is durable and the support owner receives no challenge records",
                stored.Challenges.Count == 2 && stored.Challenges.Values.All(row => row.RewardedTargets.Count == 3) &&
                stored.DiscoveredMonsterGroups.Count == 2 &&
                friend.GetComponent<ChallengeChiefManager>().Data.Challenges.Count == 0);
        }
        finally
        {
            GameData.ChallengeChiefConfig = saved;
            player.Connection = null;
            player.BattleInstance = null;
        }
    }
}
