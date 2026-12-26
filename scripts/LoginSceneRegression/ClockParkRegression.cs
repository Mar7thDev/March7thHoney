using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.ClockPark;
using March7thHoney.Database.Generated;
using March7thHoney.Database.Scene;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Scene.Entity;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using March7thHoney.Util;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;
using WaitCase = March7thHoney.Proto.MDDIKNGBPPL.EEFKMMOBNOJOneofCase;

internal static class ClockParkRegression
{
    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        int[] routes =
        [
            CmdIds.ClockParkGetInfoCsReq, CmdIds.ClockParkStartScriptCsReq, CmdIds.ClockParkGetOngoingScriptInfoCsReq,
            CmdIds.ClockParkHandleWaitOperationCsReq, CmdIds.ClockParkQuitScriptCsReq, CmdIds.ClockParkUseBuffCsReq,
            CmdIds.ClockParkUnlockTalentCsReq
        ];
        var registered = routes.All(id => HandlerManager.GetHandler(id) != null);
        check("Clockie has a registered handler for every script command", registered);
        if (!registered) return;

        var oldConfig = GameData.ClockParkConfig;
        var oldSchedule = GameData.ActivityConfig;
        var oldStates = GameData.SceneGroupStates;
        var oldQuestSetting = ConfigManager.Config.ServerOption.EnableQuest;
        Directory.CreateDirectory(Path.Combine(scratch, "Custom"));
        File.Copy(Path.Combine(repository, "Config/Custom/ClockPark.json"),
            Path.Combine(scratch, "Custom/ClockPark.json"), overwrite: true);
        var config = ResourceManager.LoadCustomFile<ClockParkConfig>("ClockPark", "ClockPark") ??
                     throw new InvalidOperationException("Missing ClockPark configuration");
        var player = new PlayerInstance(60834);
        var reachedEnd = false;
        try
        {
            ConfigManager.Config.ServerOption.EnableQuest = true;
            GameData.ClockParkConfig = config;
            File.Copy(Path.Combine(repository, "Config/Custom/SceneGroupStates.json"),
                Path.Combine(scratch, "Custom/SceneGroupStates.json"), overwrite: true);
            GameData.SceneGroupStates = ResourceManager.LoadCustomFile<SceneGroupStateConfig>(
                "Scene Group States", "SceneGroupStates") ?? throw new InvalidOperationException("Missing group states");
            GameData.ActivityConfig = JsonConvert.DeserializeObject<ActivityConfig>(
                File.ReadAllText(Path.Combine(repository, "Config/Custom/ActivityConfig.json"))) ?? new ActivityConfig();
            await player.InitializeAsync();
            var connection = new ProbeConnection(peer) { Player = player };
            player.Connection = connection;
            var missions = player.MissionManager ?? throw new InvalidOperationException("Missing missions");
            var inventory = player.InventoryManager ?? throw new InvalidOperationException("Missing inventory");
            var quests = player.QuestManager ?? throw new InvalidOperationException("Missing quests");
            missions.Data.EnableMissionOverride = true;
            List<(ushort Id, byte[] Body)> frames = [];
            async Task<T> Send<T>(int command, IMessage request, int response, MessageParser<T> parser) where T : IMessage<T>
            {
                var handler = HandlerManager.GetHandler(command) ?? throw new InvalidOperationException($"Missing {command}");
                frames = await capture(() => handler.OnHandle(connection, [], request.ToByteArray()));
                return parser.ParseFrom(frames.Single(frame => frame.Id == response).Body);
            }

            Task<ClockParkGetInfoScRsp> Info() => Send(CmdIds.ClockParkGetInfoCsReq, new ClockParkGetInfoCsReq(),
                CmdIds.ClockParkGetInfoScRsp, ClockParkGetInfoScRsp.Parser);
            Task<ClockParkStartScriptScRsp> Start(uint id) => Send(CmdIds.ClockParkStartScriptCsReq,
                new ClockParkStartScriptCsReq { ScriptId = id }, CmdIds.ClockParkStartScriptScRsp,
                ClockParkStartScriptScRsp.Parser);
            Task<ClockParkGetOngoingScriptInfoScRsp> Ongoing() => Send(CmdIds.ClockParkGetOngoingScriptInfoCsReq,
                new ClockParkGetOngoingScriptInfoCsReq(), CmdIds.ClockParkGetOngoingScriptInfoScRsp,
                ClockParkGetOngoingScriptInfoScRsp.Parser);
            Task<ClockParkQuitScriptScRsp> Quit(uint id, bool abandon) => Send(CmdIds.ClockParkQuitScriptCsReq,
                new ClockParkQuitScriptCsReq { CNHLAAHDPGA = id, MHICFGAPPNB = abandon }, CmdIds.ClockParkQuitScriptScRsp,
                ClockParkQuitScriptScRsp.Parser);
            Task<ClockParkHandleWaitOperationScRsp> Act(ClockParkHandleWaitOperationCsReq req) =>
                Send(CmdIds.ClockParkHandleWaitOperationCsReq, req, CmdIds.ClockParkHandleWaitOperationScRsp,
                    ClockParkHandleWaitOperationScRsp.Parser);
            Task<TakeQuestRewardScRsp> Claim(uint id) => Send(CmdIds.TakeQuestRewardCsReq,
                new EMHALMBFHKG { ODJIJFJCHHB = { id } }, CmdIds.TakeQuestRewardScRsp, TakeQuestRewardScRsp.Parser);
            Task<GetSceneMapInfoScRsp> Map() => Send(CmdIds.GetSceneMapInfoCsReq,
                new GetSceneMapInfoCsReq { SceneIdentifiers = { new SceneIdentifier { FloorId = 20321001 } } },
                CmdIds.GetSceneMapInfoScRsp, GetSceneMapInfoScRsp.Parser);
            Task<AcceptMainMissionScRsp> Accept(uint id) => Send(CmdIds.AcceptMainMissionCsReq,
                new AcceptMainMissionCsReq { MainMissionId = id }, CmdIds.AcceptMainMissionScRsp,
                AcceptMainMissionScRsp.Parser);
            Task<FinishTalkMissionScRsp> Talk(uint id) => Send(CmdIds.FinishTalkMissionCsReq,
                new FinishTalkMissionCsReq { SubMissionId = id, TalkStr = $"Mission_{id}" },
                CmdIds.FinishTalkMissionScRsp, FinishTalkMissionScRsp.Parser);
            Task<FinishTalkMissionScRsp> Choice(uint id, uint index, uint value) =>
                Send(CmdIds.FinishTalkMissionCsReq, new FinishTalkMissionCsReq
                {
                    SubMissionId = id, TalkStr = $"Mission_{id}",
                    CustomValueList = { new MissionCustomValue { Index = index, CustomValue = value } }
                }, CmdIds.FinishTalkMissionScRsp, FinishTalkMissionScRsp.Parser);
            Task<LeaveRaidScRsp> Leave(uint raid) => Send(CmdIds.LeaveRaidCsReq, new LeaveRaidCsReq { RaidId = raid },
                CmdIds.LeaveRaidScRsp, LeaveRaidScRsp.Parser);
            Task<EnterSceneScRsp> Travel(uint id) => Send(CmdIds.EnterSceneCsReq, new EnterSceneCsReq { EntryId = id },
                CmdIds.EnterSceneScRsp, EnterSceneScRsp.Parser);
            async Task<bool> Interact(int group, uint interact, uint state)
            {
                var prop = player.SceneInstance?.GetEntitiesInGroup<EntityProp>(group)
                    .FirstOrDefault(entity => entity.InstId == 300001);
                if (prop == null) return false;
                var reply = await Send(CmdIds.InteractPropCsReq,
                    new InteractPropCsReq { PropEntityId = (uint)prop.EntityId, InteractId2 = interact },
                    CmdIds.InteractPropScRsp, InteractPropScRsp.Parser);
                return reply.Retcode == 0 && reply.PropState == state;
            }
            Task<StartRaidScRsp> Raid(uint id, uint difficulty = 0) => Send(CmdIds.StartRaidCsReq,
                new StartRaidCsReq
                {
                    RaidId = id, WorldLevel = difficulty, AvatarIdentifierList = { new AvatarIdentifier { Id = 1001 } }
                }, CmdIds.StartRaidScRsp, StartRaidScRsp.Parser);
            Task<GroupStateChangeScRsp> Change(uint entry, uint group, uint from, uint to) =>
                Send(CmdIds.GroupStateChangeCsReq, new GroupStateChangeCsReq
                {
                    GroupStateInfo = new GroupStateInfo
                        { EntryId = entry, GroupId = group, GMEHAMCHJBK = from, GroupState = to }
                }, CmdIds.GroupStateChangeScRsp, GroupStateChangeScRsp.Parser);
            bool Running(int id) => missions.GetSubMissionStatus(id) == MissionPhaseEnum.Accept;
            bool Done(int id) => missions.GetSubMissionStatus(id) == MissionPhaseEnum.Finish;
            GIPBHLBFDAH? Result() => frames.Where(f => f.Id == CmdIds.ClockParkFinishScriptScNotify)
                .Select(f => ClockParkFinishScriptScNotify.Parser.ParseFrom(f.Body).NLEOMLNOKCC).SingleOrDefault();

            check("the permanent Clockie module has its story, rounds and effect references",
                GameData.ActivityConfig.ScheduleData.Any(row => row.ActivityId == 5001202 && row.PanelId == 50012) &&
                config.Scripts[1].UnlockSub == 802210101 && config.Chapters[101].Check == 111 &&
                config.Cards.Values.All(card => card.Actions.All(action =>
                    action.Effects.Concat(action.Success).All(config.Effects.ContainsKey))));
            player.Data.Level = 20;
            check("the panel level and the mission opener each gate starting the first script",
                (await Start(1)).Retcode != 0);
            player.Data.Level = 21;
            check("a missing guide objective cannot create a run", (await Start(1)).Retcode != 0 &&
                (await Info()).CDGICHDIIHH == 0 && (await Ongoing()).Retcode != 0);
            var roster = player.AvatarManager ?? throw new InvalidOperationException("Missing roster.");
            await capture(async () =>
            {
                if (roster.GetFormalAvatar(1001) == null) await roster.AddAvatar(1001, false, false);
                missions.Data.SetMainMissionStatus(1033101, MissionPhaseEnum.Finish);
                await player.TryEnterScene(2032101, 0, false);
                await missions.AcceptMainMission(8022101);
                await missions.AcceptMainMission(8022109);
            });
            check("the special mission is locked without its item and a raid cannot be taken as a town mission",
                (await Accept(8022115)).Retcode != 0 && !Running(802211501) &&
                (await Accept(8022121)).Retcode != 0 && !Running(802212101));
            check("the closing mission cannot be accepted from the guide to bypass its story prerequisites",
                (await Accept(8022104)).Retcode != 0 && !Running(802210401));
            check("a locked ending cannot claim its quest reward", (await Claim(6022106)).Retcode != 0);
            var lockedRaid = await Raid(44305001);
            check("the first filming challenge cannot start before 40 percent progress",
                lockedRaid.Retcode != 0 && player.SceneInstance?.FloorId == 20321001);
            if (lockedRaid.Retcode == 0) return;
            await Talk(802210101);
            await Talk(802210102);
            check("the filming site conversations activate its map marker and the first script goal",
                Running(802210103) && player.SceneInstance?.GetFloorSavedValue("ActivityMapinfoOpen") == 1);
            check("starting Clockie exposes the playing script and rejects a second start",
                (await Start(1)) is { ScriptId: 1, Retcode: 0 } && (await Info()).CDGICHDIIHH == 1 &&
                (await Start(1)).Retcode == (uint)Retcode.RetClockParkHasOngoingScript);
            var start = await Ongoing();
            check("opening the first chapter starts in the story state",
                start is { ScriptId: 1, DCAHJELNJNP: 101, HGDLJDAFHLI.ICPMABKBLCD: not null } &&
                !string.IsNullOrEmpty(start.IMJFLCKFJGF));
            var story = new ClockParkHandleWaitOperationCsReq
            {
                ScriptId = 1, JGPHDBDHKKO = start.HGDLJDAFHLI.JGPHDBDHKKO, IKNEKEJEGLM = new NKOCCGLHOML()
            };
            check("a repeated story acknowledgement cannot play a dice round",
                (await Act(story)).Retcode == 0 && (await Act(story)).Retcode != 0);
            var first = await Ongoing();
            var hand = first.HGDLJDAFHLI.FDNLIPKGBLM.CENIOBBIJMF.Clone();
            hand.LONFKFCFDND[0].KCNEKEGGAGG.Add(99);
            var bad = new ClockParkHandleWaitOperationCsReq
            {
                ScriptId = 1, JGPHDBDHKKO = first.HGDLJDAFHLI.JGPHDBDHKKO,
                JFAJEBGKPEH = new KJAIAGDNPGC { CENIOBBIJMF = hand }
            };
            check("an invented die is rejected without advancing or redrawing the hand",
                (await Act(bad)).Retcode == (uint)Retcode.RetClockParkDicePlacementError && first.Equals(await Ongoing()));
            check("a wrong script cannot quit the current run and leaving without abandonment preserves it",
                (await Quit(2, true)).Retcode != 0 && (await Quit(1, false)).Retcode == 0 &&
                first.Equals(await Ongoing()));
            DatabaseHelper.Instance?.SaveDatabase();
            await using var db = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}");
            await db.OpenAsync();
            PlayerClockParkData Load() => EntityStores.Map[typeof(PlayerClockParkData)].LoadAll(db)
                .OfType<PlayerClockParkData>().Single(row => row.Uid == player.Uid);
            var saved = Load().Progress.Run;
            check("an unfinished script keeps its transaction, card ids and exact dice in SQLite",
                saved?.Transaction == first.IMJFLCKFJGF &&
                saved.Cards.SequenceEqual(first.HGDLJDAFHLI.FDNLIPKGBLM.CENIOBBIJMF.LONFKFCFDND.Select(c => c.CardId)) &&
                saved.Dice.SequenceEqual(first.HGDLJDAFHLI.FDNLIPKGBLM.CENIOBBIJMF.KCNEKEGGAGG));

            var rewardBefore = inventory.GetRemovableCount(140484);
            var ending = await Play(1);
            check("the first ending awards its one-time item and continues the mission through ClockParkProgress",
                ending is { ScriptId: 1, DCAHJELNJNP: 103, Progress: 2000, HGPKMHFPMBJ: false } &&
                inventory.GetRemovableCount(140484) == rewardBefore + 1 &&
                missions.GetSubMissionStatus(802210103) == MissionPhaseEnum.Finish &&
                missions.GetSubMissionStatus(802210104) == MissionPhaseEnum.Accept);
            if (ending == null) return;
            await Start(1);
            var repeat = await Play(1);
            check("replaying an ending cannot award either its item or its progress again",
                repeat is { Progress: 2000, Reward.ItemList_.Count: 0 } &&
                inventory.GetRemovableCount(140484) == rewardBefore + 1);
            var jade = player.Data.Hcoin;
            var paid = await Claim(6022106);
            check("the first ending can claim its quest reward exactly once",
                paid.Retcode == 0 && paid.Reward.ItemList_.Any(item => item.ItemId == 1 && item.Num == 100) &&
                (await Claim(6022106)).Retcode != 0 && player.Data.Hcoin == jade + 100);
            await Talk(802210104);
            check("the first ending opens the special mission through the actual accept request",
                (await Accept(8022111)).Retcode == 0 && Running(802211101) &&
                (await Start(2)).Retcode != 0);
            await Talk(802211101);
            check("the special mission opens script two and its 40 percent goal",
                Done(802210801) && Running(802210201));
            foreach (var script in new uint[] { 2, 3, 4, 5 })
            {
                var before = await Start(script);
                var normal = before.Retcode == 0 ? await Play(script) : null;
                check($"Clockie script {script} completes the standard path",
                    normal != null && config.Chapters[normal.DCAHJELNJNP].Ending == "TrueEnding" &&
                    normal.Progress == script * 2000);
                if (normal == null) return;
                if (script == 3)
                    check("the third ending delivers both mission items in its settlement and inventory",
                        normal.DCAHJELNJNP == 305 &&
                        normal.Reward.ItemList_.Select(item => (item.ItemId, item.Num))
                            .SequenceEqual([(140486u, 1u), (140487u, 1u)]) &&
                        inventory.GetRemovableCount(140486) == 1 && inventory.GetRemovableCount(140487) == 1);
                await Start(script);
                var alternate = await Play(script, true);
                check($"Clockie script {script} can replay the alternate branch without duplicate progress",
                    alternate != null && config.Chapters[alternate.DCAHJELNJNP].Ending == "FalseEnding" &&
                    alternate.Progress == script * 2000 && alternate.Reward.ItemList_.Count == 0);
                if (alternate == null) return;
                foreach (var (id, item) in config.SpecialMissionItems.Where(pair => pair.Key != 8022111 &&
                             normal.Reward.ItemList_.Any(prop => prop.ItemId == pair.Value)))
                {
                    var accepted = await Accept(id);
                    var goal = id * 100 + 1;
                    var map = (await Map()).SceneMapInfo.Single();
                    check($"the item {item} unlocks mission {id} and its on-map client interaction",
                        accepted.Retcode == 0 && Running((int)goal) && map.ClientGroupMissionInfo.SubMissionStatusList
                            .Any(step => step.Id == goal && step.Status == MissionStatus.MissionDoing));
                    await Talk(goal);
                    check($"the special mission {id} keeps its unique prop after the conversation",
                        Done((int)goal) && inventory.GetRemovableCount(item) == 1);
                }
                if (script == 2)
                {
                    await Talk(802210202);
                    var map = (await Map()).SceneMapInfo.Single();
                    check("the first filming challenge appears alone on the map after script two",
                        map.MazeGroupList.Any(g => g.GroupId == 290) &&
                        !map.MazeGroupList.Any(g => g.GroupId is 291 or 292));
                    check("script two unlocks the first challenge but leaves the other two closed",
                        Running(802212003) && (await Raid(44305002)).Retcode != 0 &&
                        (await Raid(44305003)).Retcode != 0 && (await Start(3)).Retcode != 0);
                    var loaded = await Raid(44305001);
                    var registeredState = HandlerManager.GetHandler(CmdIds.GroupStateChangeCsReq) != null;
                    check("the first challenge has a live group-state handler, a loaded TV and its mission",
                        registeredState && loaded.Scene?.SceneInfo?.FloorId == 44305001 && Running(802212101) &&
                        loaded.Scene.SceneInfo.EntityGroupList.Any(group => group.GroupId == 3 && group.State == 1));
                    if (!registeredState || loaded.Scene?.SceneInfo?.FloorId != 44305001) return;
                    if (!await StartHanu()) return;
                    check("a different entry, unknown group, stale source and invalid target cannot advance filming",
                        (await Change(44305002, 3, 1, 2)).Retcode != 0 &&
                        (await Change(44305001, 999, 1, 2)).Retcode != 0 &&
                        (await Change(44305001, 3, 0, 2)).Retcode != 0 &&
                        (await Change(44305001, 3, 1, 99)).Retcode != 0 && Running(802212101));
                    var changed = await Change(44305001, 3, 1, 2);
                    check("the TV transition is echoed and applied once, including a repeated request",
                        changed is { Retcode: 0, GroupStateInfo: { GroupId: 3, GMEHAMCHJBK: 1, GroupState: 2 } } &&
                        (await Change(44305001, 3, 1, 2)).Retcode == 0 &&
                        player.SceneInstance?.BuildEntityGroupInfo(3).State == 2 && Running(802212103));
                    if (!await FinishHanu()) return;
                    await Talk(802212004);
                    check("returning from the first challenge opens the third script", Done(802212004));
                }
                if (script == 3)
                {
                    await Talk(802210206);
                    if (!await FinishSecondChallenge(1)) return;
                    await Talk(802212404);
                    check("the completed second challenge opens the fourth script", Done(802212404));
                    var beforeReplay = player.Data.Scoin;
                    if (!await FinishSecondChallenge(2)) return;
                    check("the second challenge alternate ending cannot pay the first-clear reward again",
                        player.Data.Scoin == beforeReplay);
                }
                if (script == 4 && !await FinishEmotionStory()) return;
                if (script == 5 && !await FinishFinalChallenge()) return;
            }

            var info = await Info();
            check("normal endings cap the activity bar and the client receives the alternate endings too",
                info is { Progress: 10000, CDGICHDIIHH: 0 } &&
                info.DCGDHFJLHCN.SelectMany(x => x.CFJOGMJIHOE).Distinct()
                    .Count(id => config.Chapters[id].Ending.Length != 0) == 9);
            await Start(6);
            var loop = await Ongoing();
            await Act(Next(loop, false));
            check("endless play advances score and an abandoned script cannot settle twice",
                (await Ongoing()).NGBJMEHDKHN > 0 && (await Quit(6, true)).Retcode == 0 &&
                (await Quit(6, true)).Retcode != 0 && (await Info()).LNKAKGOCAOF > 0);
            check("the film, special mission, investigation and Anthology quests unlock the combined reward",
                quests.GetQuestStatus(6022119) == QuestStatus.QuestFinish &&
                quests.GetQuestStatus(6022126) == QuestStatus.QuestFinish &&
                (await Claim(6022126)).Reward.ItemList_.Any(item => item.ItemId == 236 && item.Num == 1));
            DatabaseHelper.Instance?.SaveDatabase();
            reachedEnd = Load().Progress is { Run: null, Endings.Count: 9, HighestScore: > 0 };

            async Task<bool> FinishSecondChallenge(uint endingChoice)
            {
                var loaded = await Raid(44305002);
                check($"the second filming challenge can enter its dialogue route (reply {loaded.Retcode})",
                    loaded.Scene?.SceneInfo?.FloorId == 44305002 && Running(802212501));
                if (!Running(802212501)) return false;
                await Talk(802212501);
                await Choice(802212502, 0, 0);
                await Talk(802212503);
                await Talk(802212504);
                await Choice(802212505, 1, 0);
                await Talk(802212506);
                await Talk(802212508);
                await Choice(802212509, 2, 0);
                await Talk(802212510);
                await Talk(802212511);
                var bird = await Interact(37, 118191, 19);
                check("the real origami bird prop unlocks the scene after the dialogue choices",
                    bird && Done(802212512) && Running(802212513));
                if (!Running(802212513)) return false;
                await Talk(802212513);
                await Choice(802212514, 3, 0);
                await Talk(802212515);
                await Choice(802212516, 4, 0);
                await Choice(802212517, 5, endingChoice);
                check($"the final choice {endingChoice} settles the film through its matching branch",
                    Done(802212517 + (int)endingChoice) && Done(802212520) &&
                    player.RaidManager?.GetRaidStatus(44305002) == RaidStatus.Finish);
                await Leave(44305002);
                var townStatus = endingChoice == 1 ? Running(802212404) : Done(802212404);
                check("leaving a completed second raid retains the clear and the correct town status",
                    player.RaidManager?.HasCleared(44305002) == true && townStatus);
                return townStatus;
            }

            async Task<bool> FinishEmotionStory()
            {
                await Talk(802210301);
                await Travel(2033201);
                await Talk(802210303);
                await Talk(802210306);
                await Send(CmdIds.FinishEmotionDialoguePerformanceCsReq,
                    new FinishEmotionDialoguePerformanceCsReq { ScriptId = 13265, DialogueId = 1326503 },
                    CmdIds.FinishEmotionDialoguePerformanceScRsp, FinishEmotionDialoguePerformanceScRsp.Parser);
                check("the emotion performance opens the film encounter while the fifth script stays locked",
                    Running(802210309) && (await Start(5)).Retcode != 0);
                if (!Running(802210309)) return false;
                await Travel(1030401);
                var fight = await Send(CmdIds.SceneEnterStageCsReq, new SceneEnterStageCsReq { EventId = 20321201 },
                    CmdIds.SceneEnterStageScRsp, SceneEnterStageScRsp.Parser);
                if (fight.BattleInfo is not { } battle)
                {
                    check($"the film encounter loads on {player.Data.FloorId} (reply {fight.Retcode})", false);
                    return false;
                }
                await Send(CmdIds.PVEBattleResultCsReq, new PVEBattleResultCsReq
                {
                    BattleId = battle.BattleId, StageId = battle.StageId, EndStatus = BattleEndStatus.BattleEndWin,
                    Stt = new BattleStatistics { RoundCnt = 1 }
                }, CmdIds.PVEBattleResultScRsp, PVEBattleResultScRsp.Parser);
                await Talk(802210310);
                await Talk(802210311);
                await Travel(2032101);
                await Talk(802210312);
                check("the real encounter result and studio return open the last film",
                    Done(802210309) && Done(802210311) && Running(802210401));
                return Running(802210401);
            }

            async Task<bool> FinishFinalChallenge()
            {
                check("the completed editing bar still needs its final studio conversation",
                    (await Raid(44305003)).Retcode != 0 && (await Start(6)).Retcode != 0);
                if (player.RaidManager?.Data.CurRaidId != 0) return false;
                foreach (var id in new uint[] { 802210402, 802210404, 802210405, 802210406, 802210408, 802210407 })
                    await Talk(id);
                check("the premiere unlocks the final challenge and rejects skipping difficulties",
                    Done(802210407) && Running(802212202) && (await Raid(44305003, 1)).Retcode != 0 &&
                    (await Raid(44305003, 2)).Retcode != 0);
                int[] groups = [109, 53, 36];
                foreach (var level in new uint[] { 0, 1, 2, 2 })
                {
                    var clear = player.RaidManager?.HasCleared(44305003, (int)level) == true;
                    var credits = player.Data.Scoin;
                    var entry = await Raid(44305003, level);
                    var main = level switch { 0 => 8022123u, 1 => 8022126u, _ => 8022127u };
                    check($"the final filming challenge level {level} loads the correct floor (reply {entry.Retcode})",
                        entry.Scene?.SceneInfo?.FloorId == 44305003 + level);
                    if (entry.Scene?.SceneInfo?.FloorId != 44305003 + level) return false;
                    foreach (var id in new uint[] { 1, 2, 3 }) await Talk(main * 100 + id);
                    if (level == 0) await Talk(802212304);
                    var opened = await Interact(groups[level], 112131, 13);
                    var first = level == 0 ? 6u : 5u;
                    check($"the authored treasure opens the level {level} closing conversation",
                        opened && Running((int)(main * 100 + first)));
                    if (!opened) return false;
                    await Talk(main * 100 + first);
                    await Talk(main * 100 + first + 1);
                    check($"the final challenge level {level} settles with the right first-clear receipt",
                        player.RaidManager?.GetRaidStatus(44305003, (int)level) == RaidStatus.Finish &&
                        player.Data.Scoin == credits + (clear ? 0 : 30000 + (int)level * 10000));
                    await Leave(44305003);
                    if (level == 0) await Talk(802212204);
                }
                return true;
            }

            async Task<bool> StartHanu()
            {
                int[] commands =
                [
                    CmdIds.StartWolfBroGameCsReq, CmdIds.GetWolfBroGameDataCsReq, CmdIds.ArchiveWolfBroGameCsReq,
                    CmdIds.RestoreWolfBroGameArchiveCsReq, CmdIds.WolfBroGameActivateBulletCsReq,
                    CmdIds.OKEFGCNNEKI, CmdIds.LBMFCJLHNAA, CmdIds.WolfBroGamePickupBulletCsReq, CmdIds.QuitWolfBroGameCsReq
                ];
                var supported = commands.All(cmd => HandlerManager.GetHandler(cmd) != null);
                check("the challenge can start Hanu, save and restore a checkpoint and use the rocket", supported);
                if (!supported) return false;
                Task<StartWolfBroGameScRsp> Begin(uint id) => Send(CmdIds.StartWolfBroGameCsReq, new StartWolfBroGameCsReq
                {
                    Id = id, IDANCEPOOEI = new GroupStateInfo { GroupId = 3, GroupState = 1 },
                    Motion = new MotionInfo { Pos = new Vector { X = 334840, Y = 31720, Z = 424950 }, Rot = new Vector() }
                }, CmdIds.StartWolfBroGameScRsp, StartWolfBroGameScRsp.Parser);
                var wrong = await Begin(11);
                var valid = await Begin(16);
                var retry = await Begin(16);
                check("only the current map can start its Hanu board and retries keep the same game",
                    wrong.Retcode != 0 && valid is { Retcode: 0, GameData.Id: 16 } &&
                    !string.IsNullOrEmpty(valid.GameData.Uuid) && valid.GameData.Equals(retry.GameData));
                return valid.Retcode == 0;
            }

            async Task<bool> FinishHanu()
            {
                var scene = player.SceneInstance ?? throw new InvalidOperationException("No challenge scene");
                foreach (var id in new uint[] { 802212102, 802212103, 802212105, 802212106, 802212108 })
                    await Talk(id);
                var firstDoor = await Change(44305001, 25, 0, 1);
                check($"the first set of boards opens the next floor (state reply {firstDoor.Retcode})",
                    firstDoor.Retcode == 0 && Running(802212109) && scene.GetFloorSavedValue("Board_Floor_1") == 0);
                if (!Running(802212109)) return false;
                foreach (var id in new uint[] { 802212109, 802212111, 802212112, 802212113, 802212115 })
                    await Talk(id);
                var secondDoor = await Change(44305001, 26, 0, 1);
                check($"the second set of boards opens the rocket floor (state reply {secondDoor.Retcode})",
                    secondDoor.Retcode == 0 && Running(802212116) && scene.GetFloorSavedValue("Board_Floor_2") == 0);
                if (!Running(802212116)) return false;
                foreach (var id in new uint[] { 802212116, 802212117, 802212118 }) await Talk(id);
                Task<WolfBroGameActivateBulletScRsp> Activate(uint group) => Send(CmdIds.WolfBroGameActivateBulletCsReq,
                    new WolfBroGameActivateBulletCsReq { GroupId = group, DAKENPDMDDJ = 300001 },
                    CmdIds.WolfBroGameActivateBulletScRsp, WolfBroGameActivateBulletScRsp.Parser);
                Task<GetWolfBroGameDataScRsp> Hanu() => Send(CmdIds.GetWolfBroGameDataCsReq,
                    new GetWolfBroGameDataCsReq { Id = 16 }, CmdIds.GetWolfBroGameDataScRsp, GetWolfBroGameDataScRsp.Parser);
                Task<WolfBroGameUseBulletScRsp> Shoot(params uint[] ids) => Send(CmdIds.OKEFGCNNEKI,
                    new OKEFGCNNEKI { AssistMonsterEntityIdList = { ids } },
                    CmdIds.WolfBroGameUseBulletScRsp, WolfBroGameUseBulletScRsp.Parser);
                Task<WolfBroGamePickupBulletScRsp> Pickup(Vector where) => Send(CmdIds.WolfBroGamePickupBulletCsReq,
                    new WolfBroGamePickupBulletCsReq { GGDCDJDBCCN = where },
                    CmdIds.WolfBroGamePickupBulletScRsp, WolfBroGamePickupBulletScRsp.Parser);
                var archive = await Send(CmdIds.ArchiveWolfBroGameCsReq, new ArchiveWolfBroGameCsReq
                {
                    Id = 16, Motion = new MotionInfo { Pos = new Vector { X = 318000, Z = 425000 }, Rot = new Vector() }
                }, CmdIds.ArchiveWolfBroGameScRsp, ArchiveWolfBroGameScRsp.Parser);
                var restored = await Send(CmdIds.RestoreWolfBroGameArchiveCsReq,
                    new RestoreWolfBroGameArchiveCsReq { Id = 16 }, CmdIds.RestoreWolfBroGameArchiveScRsp,
                    RestoreWolfBroGameArchiveScRsp.Parser);
                check("a checkpoint preserves Hanu's original position and has no ammo before the launcher",
                    archive.Retcode == 0 && restored is { Retcode: 0, GameData.BBEMIGELGJC.Motion.Pos.X: 318000 } &&
                    !restored.GameData.IsBulletActivated && (await Shoot()).Retcode != 0);
                var wrong = await Activate(3);
                var activated = await Activate(17);
                var locked = await Hanu();
                check($"the real rocket unlocks shooting and the monster goal (reply {activated.Retcode})",
                    wrong.Retcode != 0 && activated.Retcode == 0 && Running(802212119) &&
                    locked.GameData is { IsBulletActivated: true, CHCOPKAKBNO: > 0 });
                if (locked.GameData is not { IsBulletActivated: true }) return false;
                var enemies = scene.GetEntitiesInGroup<EntityMonster>(12).Where(x => x.IsAlive)
                    .Select(x => (uint)x.EntityId).ToList();
                check("only live Hanu targets can be shot, invalid hits leave ammo unchanged",
                    enemies.Count == 4 && (await Shoot(enemies[0], uint.MaxValue)).Retcode != 0 &&
                    (await Hanu()).GameData.Equals(locked.GameData));
                if (enemies.Count != 4) return false;
                var shot = await Shoot(enemies[0]);
                check("a real hit creates an ammo pickup and the other enemies still block the finale",
                    shot.Retcode == 0 && shot.GameData.PAOEJKABFEP.Count > 0 && Running(802212119));
                if (shot.GameData?.PAOEJKABFEP.FirstOrDefault() is not { } bullet) return false;
                var pickup = await Pickup(bullet);
                check("a drop is consumed exactly once",
                    pickup.Retcode == 0 && (await Pickup(bullet)).Retcode != 0 &&
                    pickup.GameData.CHCOPKAKBNO == shot.GameData.CHCOPKAKBNO + 1);
                DatabaseHelper.Instance?.SaveDatabase();
                var sceneSave = EntityStores.Map[typeof(SceneData)].LoadAll(db).OfType<SceneData>()
                    .Single(row => row.Uid == player.Uid);
                check("the challenge retains its TV, both portals, ammo and checkpoint in SQLite",
                    sceneSave.GroupStates.GetValueOrDefault(44305001) is { } groups &&
                    groups.GetValueOrDefault(3) == 2 && groups.GetValueOrDefault(25) == 1 &&
                    groups.GetValueOrDefault(26) == 1 && sceneSave.WolfBroGames.GetValueOrDefault(16u)
                        is { Current.Count: 1, Pos.X: 318000, Playing: true });
                await Shoot([.. enemies.Skip(1)]);
                check("eliminating the final Hanu group advances the scene while leaving its last talk open",
                    scene.GetFloorSavedValue("AllMonsterKilled") == 1 && Running(802212121));
                if (!Running(802212121)) return false;
                await Talk(802212121);
                check("the final conversation settles the first filming raid",
                    scene.GetFloorSavedValue("LastMissionCheck") == 1 &&
                    player.RaidManager?.HasCleared(44305001) == true);
                await Send(CmdIds.LeaveRaidCsReq, new LeaveRaidCsReq { RaidId = 44305001 },
                    CmdIds.LeaveRaidScRsp, LeaveRaidScRsp.Parser);
                check("the raid returns to the studio with its follow-up talk active",
                    player.SceneInstance?.FloorId == 20321001 && Running(802212004));
                return Running(802212004);
            }

            async Task<GIPBHLBFDAH?> Play(uint script, bool alternate = false)
            {
                for (var i = 0; i < 80; i++)
                {
                    var snapshot = await Ongoing();
                    if (snapshot.Retcode != 0) return null;
                    var req = Next(snapshot, alternate);
                    if (snapshot.DCAHJELNJNP == 305)
                    {
                        var reward = GameData.RewardDataData[8008003];
                        try
                        {
                            GameData.RewardDataData[8008003] = new()
                            {
                                RewardID = 8008003, ItemID_1 = 140486, Count_1 = 1, ItemID_2 = -1, Count_2 = 1
                            };
                            check("a missing second item keeps both the first item and the ending unclaimed",
                                (await Act(req)).Retcode == (uint)Retcode.RetClockParkConfigError &&
                                Result() == null && inventory.GetRemovableCount(140486) == 0 &&
                                snapshot.Equals(await Ongoing()));
                        }
                        finally
                        {
                            GameData.RewardDataData[8008003] = reward;
                        }
                    }
                    var answer = await Act(req);
                    if (answer.Retcode != 0)
                    {
                        check($"Clockie script {script} rejected {req.LIMEOJAMBPKCase} at chapter " +
                              $"{snapshot.DCAHJELNJNP} round {req.JGPHDBDHKKO} with {answer.Retcode}", false);
                        return null;
                    }
                    if (Result() is { } result)
                    {
                        if (!result.HGPKMHFPMBJ) return result;
                        check($"Clockie script {script} stopped at {snapshot.DCAHJELNJNP} with " +
                              $"{snapshot.JOFJEIFLGBP}", false);
                        return null;
                    }
                }

                return null;
            }

            ClockParkHandleWaitOperationCsReq Next(ClockParkGetOngoingScriptInfoScRsp frame, bool alternate)
            {
                var wait = frame.HGDLJDAFHLI;
                var req = new ClockParkHandleWaitOperationCsReq
                    { ScriptId = frame.ScriptId, JGPHDBDHKKO = wait.JGPHDBDHKKO };
                switch (wait.EEFKMMOBNOJCase)
                {
                    case WaitCase.ALFNNIIMBLM:
                        req.GIGAEFCKIAK = config.Scripts[frame.ScriptId].Start;
                        break;
                    case WaitCase.ICPMABKBLCD:
                        req.IKNEKEJEGLM = new NKOCCGLHOML();
                        break;
                    case WaitCase.BELJJJLLCBK:
                        req.MLHNHAFPLKD = new MOEMKBLCKKO();
                        break;
                    case WaitCase.BPMEBJHDOFC:
                        req.DIKEDLHGDJJ = new AIGEDICFHCE { IsWin = true, IMGLLIBJAPC = 3 };
                        break;
                    case WaitCase.DLNGPBMGMKM:
                        req.ACIOPOIJNEF = new AJNKADCOKOL { IsWin = true, IMGLLIBJAPC = 3 };
                        break;
                    case WaitCase.HGHBDACDJKP:
                        req.EJLKEGLKGDN = new IGJLLHMJKPC
                        {
                            GachaRandom = wait.HGHBDACDJKP.GachaRandom,
                            IMKGOKGKDPH = wait.HGHBDACDJKP.NDNHCFBFPMH > 0
                        };
                        break;
                    case WaitCase.FDNLIPKGBLM:
                        req.JFAJEBGKPEH = new KJAIAGDNPGC
                            { CENIOBBIJMF = Place(frame, alternate, config) };
                        break;
                    default:
                        throw new InvalidOperationException($"Unexpected Clockie wait {wait.EEFKMMOBNOJCase}");
                }

                return req;
            }
        }
        finally
        {
            player.Connection = null;
            GameData.ActivityConfig = oldSchedule;
            GameData.ClockParkConfig = oldConfig;
            GameData.SceneGroupStates = oldStates;
            ConfigManager.Config.ServerOption.EnableQuest = oldQuestSetting;
            check("the full Clockie route reaches Anthology and retains every ending and score in SQLite", reachedEnd);
        }
    }

    private static IIMHLPBEDDH Place(ClockParkGetOngoingScriptInfoScRsp frame, bool alternate, ClockParkConfig config)
    {
        var hand = frame.HGDLJDAFHLI.FDNLIPKGBLM.CENIOBBIJMF.Clone();
        var dice = hand.KCNEKEGGAGG.OrderDescending().ToList();
        hand.KCNEKEGGAGG.Clear();
        uint[] chain =
        [
            4101, 4102, 4105, 4107, 4109, 4112, 4114, 4117,
            4201, 4202, 4204, 4207, 4210, 4214, 4217, 4221,
            4301, 4302, 4304, 4307, 4309, 4312, 4314, 4317,
            4401, 4402, 4404, 4407, 4409, 4412, 4414, 4417
        ];
        foreach (var card in hand.LONFKFCFDND)
        {
            var rule = config.Cards[card.CardId];
            if (rule.Type == "Chain" && !chain.Contains(card.CardId)) continue;
            if (rule.Type == "ToChapter" && alternate) dice.Reverse();
            card.KCNEKEGGAGG.AddRange(dice.Take(rule.Slots));
            dice.RemoveRange(0, rule.Slots);
        }
        hand.KCNEKEGGAGG.AddRange(dice);
        return hand;
    }
}
