using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Generated;
using March7thHoney.Database.LimaoNews;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using Microsoft.Data.Sqlite;

internal static class LimaoNewsRegression
{
    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        int[] commands =
        [
            CmdIds.LimaoNewsGetDataCsReq, CmdIds.LimaoNewsSetMainPageFlagCsReq, CmdIds.LimaoNewsTrackSurveyCsReq,
            CmdIds.JKLDNBFNOGA, CmdIds.LimaoNewsCompleteOfficeSurveyListCsReq, CmdIds.LimaoNewsSubmitPostCsReq,
            CmdIds.LimaoNewsSubmitIssueCsReq, CmdIds.JOGEHJJCHNM, CmdIds.OKDICCOLPLG,
            CmdIds.LimaoNewsFinishClientEventCsReq, CmdIds.LimaoNewsFinishClientMessageCsReq,
            CmdIds.LimaoNewsFinishClientReplyCsReq
        ];
        var routed = commands.All(cmd => HandlerManager.GetHandler(cmd) != null);
        check("Limao News routes data, publication, survey, vote and client progress requests", routed);
        if (!routed) return;

        var savedConfig = GameData.LimaoNewsConfig;
        Directory.CreateDirectory(Path.Combine(scratch, "Custom"));
        File.Copy(Path.Combine(repository, "Config/Custom/LimaoNews.json"),
            Path.Combine(scratch, "Custom/LimaoNews.json"), overwrite: true);
        var config = ResourceManager.LoadCustomFile<LimaoNewsConfig>("LimaoNews", "LimaoNews");
        check("Limao News links the survey to the office condition and the post to its reward",
            config?.Surveys.GetValueOrDefault(402002u) is { Show: 2400004, Finish: 2400003 } &&
            config.Posts.GetValueOrDefault(112u) is { Submit: 2400003, Reward: 8015005 } &&
            config.Conditions[2400004].Targets.Contains(1054007));
        if (config == null) return;
        GameData.LimaoNewsConfig = config;
        var player = new PlayerInstance(60831);
        try
        {
            await player.InitializeAsync();
            var connection = new ProbeConnection(peer) { Player = player };
            player.Connection = connection;
            var missions = player.MissionManager ?? throw new InvalidOperationException("Missing mission manager");
            missions.Data.EnableMissionOverride = true;
            var inventory = player.InventoryManager ?? throw new InvalidOperationException("Missing inventory manager");
            long Credit() => inventory.GetRemovableCount(267001);
            List<(ushort Id, byte[] Body)> frames = [];
            async Task<T> Send<T>(int id, IMessage req, int response, MessageParser<T> parser) where T : IMessage<T>
            {
                var handler = HandlerManager.GetHandler(id) ?? throw new InvalidOperationException($"Missing {id}");
                frames = await capture(() => handler.OnHandle(connection, [], req.ToByteArray()));
                return parser.ParseFrom(frames.Single(f => f.Id == response).Body);
            }

            IEnumerable<OCEAHPDAPFC> Changes() => frames.Where(f => f.Id == CmdIds.LimaoNewsDataChangeScNotify)
                .SelectMany(f => LimaoNewsDataChangeScNotify.Parser.ParseFrom(f.Body).DGNGMJMPFGK);
            Task<LimaoNewsGetDataScRsp> Query() => Send(CmdIds.LimaoNewsGetDataCsReq, new LimaoNewsGetDataCsReq(),
                CmdIds.LimaoNewsGetDataScRsp, LimaoNewsGetDataScRsp.Parser);
            Task<LimaoNewsSetMainPageFlagScRsp> Enter() => Send(CmdIds.LimaoNewsSetMainPageFlagCsReq,
                new LimaoNewsSetMainPageFlagCsReq(), CmdIds.LimaoNewsSetMainPageFlagScRsp,
                LimaoNewsSetMainPageFlagScRsp.Parser);
            Task<LimaoNewsTrackSurveyScRsp> Track(uint id) => Send(CmdIds.LimaoNewsTrackSurveyCsReq,
                new LimaoNewsTrackSurveyCsReq { KPKJALDCMIK = id }, CmdIds.LimaoNewsTrackSurveyScRsp,
                LimaoNewsTrackSurveyScRsp.Parser);
            Task<LimaoNewsSubmitPostScRsp> Post(uint id) => Send(CmdIds.LimaoNewsSubmitPostCsReq,
                new LimaoNewsSubmitPostCsReq { CBGODLHCLPK = id }, CmdIds.LimaoNewsSubmitPostScRsp,
                LimaoNewsSubmitPostScRsp.Parser);
            Task<LimaoNewsSubmitIssueScRsp> Issue(uint id) => Send(CmdIds.LimaoNewsSubmitIssueCsReq,
                new LimaoNewsSubmitIssueCsReq { LFPABLEIKKE = id }, CmdIds.LimaoNewsSubmitIssueScRsp,
                LimaoNewsSubmitIssueScRsp.Parser);
            Task<LimaoNewsFinishClientEventScRsp> Event(uint id, uint param = 0) => Send(
                CmdIds.LimaoNewsFinishClientEventCsReq, new LimaoNewsFinishClientEventCsReq { EventId = id, Param = param },
                CmdIds.LimaoNewsFinishClientEventScRsp, LimaoNewsFinishClientEventScRsp.Parser);
            Task<LimaoNewsFinishClientReplyScRsp> Reply(uint comment) => Send(CmdIds.LimaoNewsFinishClientReplyCsReq,
                new LimaoNewsFinishClientReplyCsReq { CBGODLHCLPK = 111, BOGIJENAEHJ = comment },
                CmdIds.LimaoNewsFinishClientReplyScRsp, LimaoNewsFinishClientReplyScRsp.Parser);

            var initial = await Query();
            check("the news data query cannot complete first entry or issue rewards",
                !initial.HIHOBEPGLEJ && initial.OILCNNHJKLE != null && (await Enter()).Retcode != 0 &&
                (await Post(112)).Retcode != 0 && (await Issue(1)).Retcode != 0);
            missions.Data.SetMainMissionStatus(1054000, MissionPhaseEnum.Accept);
            missions.Data.SetSubMissionStatus(105400017, MissionPhaseEnum.Accept);
            check("opening the news page completes the tutorial, writes its floor value and starts the next talk",
                (await Enter()).Retcode == 0 &&
                missions.GetSubMissionStatus(105400017) == MissionPhaseEnum.Finish &&
                missions.GetSubMissionStatus(105400006) == MissionPhaseEnum.Accept &&
                player.SceneData?.GetFloorSavedValue(20503001, "FSV_OfficeOpen") == 1 &&
                (await Enter()).Retcode == 0 && (await Query()).HIHOBEPGLEJ);
            var message = await Send(CmdIds.LimaoNewsFinishClientMessageCsReq,
                new LimaoNewsFinishClientMessageCsReq { NNDNCAEGDFI = 1000201 },
                CmdIds.LimaoNewsFinishClientMessageScRsp, LimaoNewsFinishClientMessageScRsp.Parser);
            check("a message in the active event graph moves from pending to the saved archive",
                message is { Retcode: 0, NNDNCAEGDFI: 1000201 } &&
                Changes().Any(c => c.ANLLBMHLFFC?.CEDDGAMLKJK == 1000201) &&
                !(await Query()).KBMHPOBLMKH.Contains(1000201) &&
                (await Query()).KFCEKGMDPKP.Any(m => m.CEDDGAMLKJK == 1000201));

            check("hidden and unknown surveys cannot be tracked",
                (await Track(402002)).Retcode != 0 && (await Track(uint.MaxValue)).Retcode != 0);
            missions.Data.SetMainMissionStatus(1054007, MissionPhaseEnum.Finish);
            var open = await Query();
            check("the chapter unlocks surveys and automatic posts, without publishing their manual successors",
                open.BEBLBBEEIGH.Contains(2400004) &&
                open.LBBGCNIJMJC.Any(s => s is { KPKJALDCMIK: 402002, IIADKFFPKGP: 3 }) &&
                open.JLADELFEHNO.Any(p => p is { CBGODLHCLPK: 111, BBMCAHOMEFN: true, LJHGIFGINOL: 1 }) &&
                open.JLADELFEHNO.All(p => p.CBGODLHCLPK != 112));
            check("tracking updates the recommendation and survives the next query",
                (await Track(402002)) is { Retcode: 0, KPKJALDCMIK: 402002 } && (await Query()).JDGKFGONCJI == 402002);

            var filtered = await Send(CmdIds.JKLDNBFNOGA,
                new DPAJAECBCPA { IAEAJKJDCHO = { 2 }, HBEHCHBCBPG = { 1 },
                    CMNOBDCMGHE = { LimaoNewsOfficeSurveyState.Pending } },
                CmdIds.LimaoNewsOfficeSurveyWithFilterScRsp, LimaoNewsOfficeSurveyWithFilterScRsp.Parser);
            var filteredRows = Changes().Single(c => c.HDMEPMHHOLP != null).HDMEPMHHOLP.LMLLNJBLPGC;
            check("a survey filter intersects type, location and state",
                filtered.Retcode == 0 && filteredRows.Any(s => s.KPKJALDCMIK == 402002) &&
                filteredRows.All(s => config.Surveys[s.KPKJALDCMIK] is { Location: 1, Type: 2 }));
            var unfiltered = await Send(CmdIds.LimaoNewsCompleteOfficeSurveyListCsReq,
                new LimaoNewsCompleteOfficeSurveyListCsReq(), CmdIds.LimaoNewsCompleteOfficeSurveyListScRsp,
                LimaoNewsCompleteOfficeSurveyListScRsp.Parser);
            check("complete survey list restores visible rows without completing their objectives",
                unfiltered.Retcode == 0 &&
                Changes().Single(c => c.HDMEPMHHOLP != null).HDMEPMHHOLP.LMLLNJBLPGC.Count == open.LBBGCNIJMJC.Count &&
                (await Post(112)).Retcode != 0);

            check("only the configured comment can answer a published post",
                (await Reply(111001)).Retcode != 0 && (await Reply(111009)).Retcode == 0 &&
                Changes().Any(c => c.OCJCOOLMCGD == 2400012) && (await Reply(111009)).Retcode != 0);
            missions.Data.SetMainMissionStatus(3050080, MissionPhaseEnum.Accept);
            missions.Data.SetSubMissionStatus(305008001, MissionPhaseEnum.Accept);
            check("office events reject unknown ids and unconfigured choices",
                (await Event(uint.MaxValue)).Retcode != 0 && (await Event(10101, 99)).Retcode != 0);
            check("a completed office event contributes its exact condition and unlocks the first issue",
                (await Event(10101)).Retcode == 0 && Changes().Any(c => c.OCJCOOLMCGD == 2400030) &&
                missions.GetSubMissionStatus(305008001) == MissionPhaseEnum.Finish &&
                missions.GetSubMissionStatus(305008002) == MissionPhaseEnum.Accept &&
                (await Query()).JEFNJEJFPGK.Any(e => e is { FDGJLMMEAOF: 10101, HasPassed: true }));
            check("replaying an event cannot finish its successor or change its decision",
                (await Event(10101)).Retcode == 0 && (await Event(10101, 1)).Retcode != 0 &&
                missions.GetSubMissionStatus(305008002) == MissionPhaseEnum.Accept);

            missions.Data.SetMainMissionStatus(2054004, MissionPhaseEnum.Finish);
            var before = Credit();
            check("a completed survey drops out of the tracker and cannot be tracked again",
                (await Query()).JDGKFGONCJI == 0 && (await Track(402002)).Retcode != 0);
            var rewardId = config.Posts[112].Reward;
            config.Posts[112].Reward = int.MaxValue;
            check("a missing reward does not count the publication or change the balance",
                (await Post(112)).Retcode != 0 && Credit() == before &&
                (await Query()).JLADELFEHNO.All(row => row.CBGODLHCLPK != 112));
            config.Posts[112].Reward = rewardId;
            var published = await Post(112);
            check("a manual post has an author, a sort order and a single reward",
                published is { Retcode: 0, AMFEFIDDMDA: { CBGODLHCLPK: 112, BMGBBEMHLIG: 3,
                    MDJMBGPLCDD: > 0, BBMCAHOMEFN: true } } &&
                (await Post(112)).Retcode != 0 && (await Post(111)).Retcode != 0 && Credit() == before + 5);
            var like = await Send(CmdIds.JOGEHJJCHNM, new LFGKIJMBKJG { CBGODLHCLPK = 112, KBLBFGANMPJ = true },
                CmdIds.LimaoNewsUpvotePostScRsp, LimaoNewsUpvotePostScRsp.Parser);
            check("a post vote is reflected in the next full snapshot",
                like is { Retcode: 0, CBGODLHCLPK: 112, KBLBFGANMPJ: true } &&
                (await Query()).JLADELFEHNO.Single(p => p.CBGODLHCLPK == 112).KBLBFGANMPJ);
            check("issue publication checks story and previous issue gates and pays once",
                (await Issue(2)).Retcode != 0 && (await Issue(1)).Retcode == 0 &&
                (await Issue(1)).Retcode != 0 && Credit() == before + 15);
            var vote = await Send(CmdIds.OKDICCOLPLG, new PLADCLDJGKK { BEOHGAADKPH = 201, KBLBFGANMPJ = true },
                CmdIds.LimaoNewsUpvoteInterviewScRsp, LimaoNewsUpvoteInterviewScRsp.Parser);
            check("an interview vote belongs to its published issue",
                vote is { Retcode: 0, BEOHGAADKPH: 201, KBLBFGANMPJ: true } &&
                (await Query()).IDMHGCAIBNK.Single(i => i.LFPABLEIKKE == 1).EHFHDELPGLN
                    .Single(i => i.BEOHGAADKPH == 201).KBLBFGANMPJ);
            var badMessage = await Send(CmdIds.LimaoNewsFinishClientMessageCsReq,
                new LimaoNewsFinishClientMessageCsReq { NNDNCAEGDFI = 1000003, AKEFNAJMCCM = { uint.MaxValue } },
                CmdIds.LimaoNewsFinishClientMessageScRsp, LimaoNewsFinishClientMessageScRsp.Parser);
            check("message choices from another graph cannot complete a message", badMessage.Retcode != 0 &&
                !(await Query()).BEBLBBEEIGH.Contains(2400070));

            missions.Data.SetSubMissionStatus(205400932, MissionPhaseEnum.Finish);
            var second = new LimaoNewsSubmitPostCsReq { CBGODLHCLPK = 122 }.ToByteArray();
            var submit = HandlerManager.GetHandler(CmdIds.LimaoNewsSubmitPostCsReq) ??
                         throw new InvalidOperationException("Missing publication handler");
            var racing = await capture(() => Task.WhenAll(submit.OnHandle(connection, [], second),
                submit.OnHandle(connection, [], second)));
            var replies = racing.Where(packet => packet.Id == CmdIds.LimaoNewsSubmitPostScRsp)
                .Select(packet => LimaoNewsSubmitPostScRsp.Parser.ParseFrom(packet.Body)).ToList();
            check("repeated parallel publications share a single reward and feed entry",
                replies.Count == 2 && replies.Count(reply => reply.Retcode == 0) == 1 && Credit() == before + 20 &&
                (await Query()).JLADELFEHNO.Count(row => row.CBGODLHCLPK == 122) == 1);

            DatabaseHelper.Instance?.SaveDatabase();
            await using var db = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}");
            await db.OpenAsync();
            var stored = EntityStores.Map[typeof(PlayerLimaoNewsData)].LoadAll(db).OfType<PlayerLimaoNewsData>()
                .Single(data => data.Uid == player.Uid);
            check("the published issue, votes, office event and main page survive a database flush",
                stored.EnteredMainPage && stored.PublishedPosts.Contains(112) && stored.PublishedIssues.Contains(1) &&
                stored.UpvotedInterviews.Contains(201) && stored.UpvotedPosts.Contains(112) &&
                stored.CompletedEvents.ContainsKey(10101) && stored.RepliedPosts.Contains(111));
        }
        finally
        {
            player.Connection = null;
            GameData.LimaoNewsConfig = savedConfig;
        }
    }
}
