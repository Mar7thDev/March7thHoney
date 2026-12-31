using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.BoxingClub;
using March7thHoney.Database.Generated;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.BoxingClub;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Scene.Entity;
using March7thHoney.Enums.Scene;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using March7thHoney.Util;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;

internal static class BoxingClubRegression
{
    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        var schedule = GameData.ActivityConfig;
        var enableQuest = ConfigManager.Config.ServerOption.EnableQuest;
        var player = new PlayerInstance(640003);
        var connection = new ProbeConnection(peer) { Player = player };
        Task<List<(ushort Id, byte[] Body)>> Send(int cmd, IMessage body)
        {
            var handler = HandlerManager.GetHandler(cmd) ?? throw new InvalidDataException($"Missing handler for {cmd}.");
            return capture(() => handler.OnHandle(connection, [], body.ToByteArray()));
        }
        async Task<T> Request<T>(int cmd, IMessage body, int response, MessageParser<T> parser) where T : IMessage<T>
        {
            var frames = await Send(cmd, body);
            return parser.ParseFrom(frames.Single(frame => frame.Id == response).Body);
        }
        Task<FinishTalkMissionScRsp> Talk(uint task) => Request(CmdIds.FinishTalkMissionCsReq,
            new FinishTalkMissionCsReq { SubMissionId = task, TalkStr = $"Mission_{task}" },
            CmdIds.FinishTalkMissionScRsp, FinishTalkMissionScRsp.Parser);

        Task<SceneEnterStageScRsp> Secret(uint id = 412000) => Request(CmdIds.SceneEnterStageCsReq,
            new SceneEnterStageCsReq { EventId = id }, CmdIds.SceneEnterStageScRsp, SceneEnterStageScRsp.Parser);
        Task<GetBoxingClubInfoScRsp> Query() => Request(CmdIds.GetBoxingClubInfoCsReq,
            new GetBoxingClubInfoCsReq(), CmdIds.GetBoxingClubInfoScRsp, GetBoxingClubInfoScRsp.Parser);
        async Task<CIEEKOEECHB> State(uint id) => (await Query()).ChallengeList.Single(row => row.ChallengeId == id);
        static AKLDICEFCIL Member(uint id, AvatarType type = AvatarType.AvatarFormalType) =>
            new() { AvatarId = id, AvatarType = type };
        static AKLDICEFCIL Trial(uint id) => Member(id, AvatarType.AvatarTrialType);
        Task<MatchBoxingClubOpponentScRsp> Match(uint id, params AKLDICEFCIL[] team)
        {
            var body = new MatchBoxingClubOpponentCsReq { ChallengeId = id };
            body.OOJOMKDMBBM.AddRange(team);
            return Request(CmdIds.MatchBoxingClubOpponentCsReq, body, CmdIds.MatchBoxingClubOpponentScRsp,
                MatchBoxingClubOpponentScRsp.Parser);
        }
        Task<ChooseBoxingClubResonanceScRsp> Core(uint id, uint buff) => Request(
            CmdIds.ChooseBoxingClubResonanceCsReq,
            new ChooseBoxingClubResonanceCsReq { ChallengeId = id, HODLKBMKMCF = buff },
            CmdIds.ChooseBoxingClubResonanceScRsp, ChooseBoxingClubResonanceScRsp.Parser);
        Task<SetBoxingClubResonanceScRsp> SetTeam(uint id, params AKLDICEFCIL[] team)
        {
            var body = new SetBoxingClubResonanceCsReq { ChallengeId = id };
            body.OOJOMKDMBBM.AddRange(team);
            return Request(CmdIds.SetBoxingClubResonanceCsReq, body, CmdIds.SetBoxingClubResonanceScRsp,
                SetBoxingClubResonanceScRsp.Parser);
        }
        Task<ChooseBoxingClubStageOptionalBuffScRsp> Select(uint id, uint buff) =>
            Request(CmdIds.ChooseBoxingClubStageOptionalBuffCsReq,
                new ChooseBoxingClubStageOptionalBuffCsReq { ChallengeId = id, MFKAOHKPIPE = buff },
                CmdIds.ChooseBoxingClubStageOptionalBuffScRsp, ChooseBoxingClubStageOptionalBuffScRsp.Parser);
        Task<StartBoxingClubBattleScRsp> Start(uint id) => Request(CmdIds.StartBoxingClubBattleCsReq,
            new StartBoxingClubBattleCsReq { ChallengeId = id },
            CmdIds.StartBoxingClubBattleScRsp, StartBoxingClubBattleScRsp.Parser);
        Task<GiveUpBoxingClubChallengeScRsp> GiveUp(uint id) => Request(CmdIds.GiveUpBoxingClubChallengeCsReq,
            new GiveUpBoxingClubChallengeCsReq { ChallengeId = id },
            CmdIds.GiveUpBoxingClubChallengeScRsp, GiveUpBoxingClubChallengeScRsp.Parser);
        static PVEBattleResultCsReq Result(SceneBattleInfo battle, uint rounds = 1,
            BattleEndStatus status = BattleEndStatus.BattleEndWin) => new()
        {
            BattleId = battle.BattleId, StageId = battle.StageId, EndStatus = status,
            Stt = new BattleStatistics { RoundCnt = rounds }
        };
        Task<List<(ushort Id, byte[] Body)>> Finish(PVEBattleResultCsReq report) =>
            Send(CmdIds.PVEBattleResultCsReq, report);
        static bool Refused(List<(ushort Id, byte[] Body)> frames) => frames.Any(frame =>
            frame.Id == CmdIds.PVEBattleResultScRsp && PVEBattleResultScRsp.Parser.ParseFrom(frame.Body).Retcode != 0);
        static BoxingClubRewardScNotify? Prize(List<(ushort Id, byte[] Body)> frames) => frames
            .Where(frame => frame.Id == CmdIds.BoxingClubRewardScNotify)
            .Select(frame => BoxingClubRewardScNotify.Parser.ParseFrom(frame.Body)).SingleOrDefault();
        static CIEEKOEECHB? Changed(List<(ushort Id, byte[] Body)> frames) => frames
            .Where(frame => frame.Id == CmdIds.BoxingClubChallengeUpdateScNotify)
            .Select(frame => BoxingClubChallengeUpdateScNotify.Parser.ParseFrom(frame.Body).OCDLPDDMCLP).SingleOrDefault();
        async Task<SceneBattleInfo> Enter(uint id) => (await Start(id)).BattleInfo ??
            throw new InvalidDataException($"The configured opponent in Fight Club {id} did not start.");

        try
        {
            ConfigManager.Config.ServerOption.EnableQuest = true;
            GameData.ActivityConfig = JsonConvert.DeserializeObject<ActivityConfig>(
                File.ReadAllText(Path.Combine(repository, "Config/Custom/ActivityConfig.json"))) ??
                throw new InvalidDataException("Missing activity schedule.");
            await player.InitializeAsync();
            player.Connection = connection;
            player.Data.Level = 21;
            player.Data.WorldLevel = 3;
            var missions = player.MissionManager ?? throw new InvalidOperationException("Missing missions.");
            missions.Data.EnableMissionOverride = true;
            var scheduleInfo = await Request(CmdIds.GetActivityScheduleConfigCsReq,
                new GetActivityScheduleConfigCsReq(), CmdIds.GetActivityScheduleConfigScRsp,
                GetActivityScheduleConfigScRsp.Parser);
            check("both permanent Fight Club panels are scheduled without the old timed trials",
                scheduleInfo.ScheduleData.Any(row => row.PanelId == 50000 && row.ActivityId == 5000002) &&
                scheduleInfo.ScheduleData.Any(row => row.PanelId == 40003 && row.ActivityId == 4000301) &&
                scheduleInfo.ScheduleData.All(row => row.ActivityId is not (5000001 or 4000308)));

            // Start after the Jarilo-VI chapter gate. Play both Ring and Stage missions and
            // Gladiator through their actual message, battle, item and dialogue requests.
            foreach (var id in new[] { 1010302, 1010602, 1010700, 1011001 })
                missions.Data.FinishedMainMissionIds.SafeAdd(id);
            Task Travel(int entry) => capture(async () => await player.TryEnterScene(entry, 0, false));
            async Task<bool> StoryFight(uint eventId, int step)
            {
                if (missions.GetSubMissionStatus(step) != MissionPhaseEnum.Accept) return false;
                var start = await Request(CmdIds.SceneEnterStageCsReq, new SceneEnterStageCsReq { EventId = eventId },
                    CmdIds.SceneEnterStageScRsp, SceneEnterStageScRsp.Parser);
                if (start.BattleInfo == null) return false;
                var report = await Finish(Result(start.BattleInfo));
                return !Refused(report) && missions.GetSubMissionStatus(step) == MissionPhaseEnum.Finish;
            }
            await Travel(1010201);
            await capture(async () => await missions.AcceptMainMission(2010701));
            await capture(async () => await missions.StartRunningMessageSections());
            await Send(CmdIds.FinishSectionIdCsReq, new FinishSectionIdCsReq { SectionId = 1110000 });
            await Talk(201070101);
            await Travel(1010204);
            var introduction = await StoryFight(20122205, 201070102);
            await Talk(201070103);
            await Travel(1010201);
            await Talk(201070104);
            check("Ring and Stage I reaches its original fight from the phone and returns to Boulder Town",
                introduction && missions.GetMainMissionStatus(2010701) == MissionPhaseEnum.Finish);
            await capture(async () => await missions.AcceptMainMission(2010708));
            await Talk(201070801);
            await Travel(201220103);
            var scene = (await Request(CmdIds.GetCurSceneInfoCsReq, new GetCurSceneInfoCsReq(),
                CmdIds.GetCurSceneInfoScRsp, GetCurSceneInfoScRsp.Parser)).Scene;
            var target = scene.EntityGroupList.Where(row => row.GroupId == 35).SelectMany(row => row.EntityList)
                .FirstOrDefault(entity => entity.InstId == 200001 && entity.NpcMonster != null);
            if (target != null)
            {
                var cast = await Request(CmdIds.SceneCastSkillCsReq, new SceneCastSkillCsReq
                {
                    AttackedByEntityId = scene.LeaderEntityId, CastEntityId = 973,
                    AssistMonsterEntityIdList = { target.EntityId },
                    SkillExtraTags = { SkillExtraTag.SceneCastSkillProjectileHit, SkillExtraTag.SceneCastSkillProjectileLifetimeFinish }
                }, CmdIds.SceneCastSkillScRsp, SceneCastSkillScRsp.Parser);
                if (cast.BattleInfo != null) await Finish(Result(cast.BattleInfo));
            }
            var handIn = new FinishCosumeItemMissionCsReq
            {
                SubMissionId = 201070804, ItemList = new ItemList { ItemList_ = { new Item { ItemId = 140068, Num = 1 } } }
            };
            check("the Ring and Stage II encounter awards the required hand-in item from its real monster",
                target != null && missions.GetSubMissionStatus(201070802) == MissionPhaseEnum.Finish &&
                player.InventoryManager?.GetRemovableCount(140068) == 1);
            await Talk(201070803);
            await Travel(1010201);
            var handed = await Request(CmdIds.FinishCosumeItemMissionCsReq, handIn, CmdIds.FinishCosumeItemMissionScRsp,
                FinishCosumeItemMissionScRsp.Parser);
            await Talk(201070805);
            check("Ring and Stage II consumes the quest item and enables Gladiator",
                handed.Retcode == 0 && player.InventoryManager?.GetRemovableCount(140068) == 0 &&
                missions.GetMainMissionStatus(2010708) == MissionPhaseEnum.Finish);
            await Travel(1010204);
            await capture(async () => await missions.AcceptMainMission(2010720));
            await Talk(201072012);
            var gladiator = true;
            for (var i = 0; i < 5; i++)
            {
                gladiator &= await StoryFight((uint)(20122211 + i), 201072003 + 2 * i);
                await Talk((uint)(201072002 + 2 * i));
            }
            check("all Gladiator story rounds lead to the permanent league",
                gladiator && missions.GetMainMissionStatus(2010720) == MissionPhaseEnum.Finish);
            if (missions.GetMainMissionStatus(2010720) != MissionPhaseEnum.Finish) return;
            await Travel(1010204);
            await capture(async () => await missions.AcceptMainMission(2010730));
            var map = (await Request(CmdIds.GetSceneMapInfoCsReq,
                new GetSceneMapInfoCsReq { SceneIdentifiers = { new SceneIdentifier { FloorId = 10102004 } } },
                CmdIds.GetSceneMapInfoScRsp, GetSceneMapInfoScRsp.Parser)).SceneMapInfo.Single();
            check("the permanent league reaches Dr. Dig's client group and initial Fight Club dialogue",
                player.SceneInstance?.FloorId == 10102004 &&
                player.SceneInstance.FloorInfo?.Groups.GetValueOrDefault(24) is { LoadSide: GroupLoadSideEnum.Client } group &&
                group.NPCList.Any(npc => npc.ID == 400001 && npc.NPCID == 11102) &&
                map.MazeGroupList.Any(row => row.GroupId == 24) &&
                map.ClientGroupMissionInfo.FinishedMainMissionIdList.Contains(2010720) &&
                missions.GetSubMissionStatus(201073001) == MissionPhaseEnum.Accept);
            await Talk(201073001);
            check("Dr. Dig's initial dialogue finishes before returning to his contest list",
                missions.GetSubMissionStatus(201073001) == MissionPhaseEnum.Finish);

            missions.Data.FinishedMainMissionIds.SafeAdd(1011503);
            await capture(async () => await missions.AcceptMainMission(8015202));
            await capture(async () => await missions.StartRunningMessageSections());
            check("the exhibition starts with the scheduled invitation from message group 13011",
                missions.GetSubMissionStatus(801520201) == MissionPhaseEnum.Accept &&
                player.MessageManager?.GetMessageSectionData(1301100)?.Status == MessageSectionStatus.MessageSectionDoing);
            await Send(CmdIds.FinishSectionIdCsReq, new FinishSectionIdCsReq { SectionId = 1301100 });
            await capture(async () => await missions.HandleFinishType(MissionFinishTypeEnum.SubMissionFinishCnt));
            if (missions.GetSubMissionStatus(801520203) != MissionPhaseEnum.Accept) await Talk(801520204);
            await Talk(801520203);
            check("the invitation and Fight Club conversation unlock the exhibition",
                missions.GetMainMissionStatus(8015202) == MissionPhaseEnum.Finish);

            var commands = new[] { CmdIds.GetBoxingClubInfoCsReq, CmdIds.MatchBoxingClubOpponentCsReq,
                CmdIds.ChooseBoxingClubResonanceCsReq, CmdIds.SetBoxingClubResonanceCsReq,
                CmdIds.ChooseBoxingClubStageOptionalBuffCsReq, CmdIds.StartBoxingClubBattleCsReq,
                CmdIds.GiveUpBoxingClubChallengeCsReq };
            var ready = commands.All(id => HandlerManager.GetHandler(id) != null) &&
                        MissionManager.FinishTypeHandlers.ContainsKey(MissionFinishTypeEnum.BoxingClubAccomplish);
            check("Fight Club registers both event flows and story objectives", ready);
            if (!ready) return;
            var avatars = player.AvatarManager ?? throw new InvalidDataException("Missing roster.");
            await capture(async () => await avatars.AddAvatar(1001, false, false));
            var own = Member(1001);
            var trial = Trial(3071302);
            var normal = player.LineupManager?.GetCurLineup() ?? throw new InvalidOperationException("No team.");
            var before = normal.BaseAvatars?.Select(slot => slot.BaseAvatarId).ToArray() ?? [];
            var previousTrials = avatars.Data.TrialAvatars.Select(slot => slot.SpecialAvatarId).ToArray();
            var quests = player.QuestManager ?? throw new InvalidDataException("Missing quests.");
            bool Done(int id) => quests.GetQuestStatus(id) is QuestStatus.QuestFinish or QuestStatus.QuestClose;
            foreach (var task in new[] { 2010731, 2010732, 2010733, 2010734, 2010735, 8015201, 8015203 })
                await capture(async () => await missions.AcceptMainMission(task));
            check("Fight Club publishes the current divisions, opponents, trial entries and world tiers",
                (await Query()).ChallengeList.Select(item => item.ChallengeId)
                    .SequenceEqual(Enumerable.Range(1, 12).Select(i => (uint)i)) &&
                BoxingClubRules.Challenges.All(row =>
                    row.Rounds.All(step => Enumerable.Range(0, 7).All(world =>
                        GameData.PlaneEventData.TryGetValue(step.EventId * 10 + world, out var plane) &&
                        GameData.StageConfigData.ContainsKey(plane.StageID))) &&
                    row.Trials.All(id => GameData.SpecialAvatarData.ContainsKey(id * 10 + player.Data.WorldLevel))));
            player.Data.Level = 20;
            check("neither tab accepts an under-level challenger",
                (await Match(1, own)).Retcode != 0 && (await Core(6, 3101091)).Retcode != 0);
            player.Data.Level = 21;
            check("locked, absent and invalid Fight Club requests cannot stage a battle",
                (await Match(2, own)).Retcode != 0 && (await Match(1)).Retcode != 0 &&
                (await Match(1, Member(uint.MaxValue))).Retcode != 0 && (await Match(1, own, own)).Retcode != 0 &&
                (await Match(1, Trial(3051204))).Retcode != 0 && (await Match(1, trial)).Retcode != 0 &&
                (await Start(1)).Retcode != 0 && (await Core(7, 3101051)).Retcode != 0 &&
                (await Core(6, 3101051)).Retcode != 0 && (await SetTeam(6, trial)).Retcode != 0 &&
                (await Core(uint.MaxValue, 3101091)).Retcode != 0 && player.BattleInstance == null);
            var draw = await Match(1, own);
            check("the first league draw locks the typed roster and the configured weighted group",
                draw.Retcode == 0 && draw.OCDLPDDMCLP is { IFHHFBIJOFC: 10, StageIndex: 0 } &&
                draw.OCDLPDDMCLP.OOJOMKDMBBM.Single() is { AvatarId: 1001, AvatarType: AvatarType.AvatarFormalType } &&
                (await Match(1, own)).Retcode != 0);
            var first = await Enter(1);
            check("world level selects the league stage and fresh resources without touching normal lineups",
                first.StageId == 3040040 + player.Data.WorldLevel && first.RoundsLimit == 20 &&
                first.BuffList.Any(buff => buff.Id == 3100037) &&
                first.BattleAvatarList.Single() is { Hp: 10000, Id: 1001, SpBar.CurSp: > 0 } &&
                (await Start(1)).Retcode != 0 && (await GiveUp(1)).Retcode != 0);
            var invalid = Result(first);
            invalid.BattleId++;
            check("a stale battle or excessive cycle count cannot advance an active draw",
                Refused(await Finish(invalid)) && Refused(await Finish(Result(first, 21))) &&
                player.BattleInstance != null && (await State(1)).StageIndex == 0);
            await Finish(Result(first, 0, BattleEndStatus.BattleEndQuit));
            check("quitting preserves the opponent and has no prize",
                (await State(1)) is { IFHHFBIJOFC: 10, StageIndex: 0, MLOGJKEOCPP: false });
            var loss = await Finish(Result(await Enter(1), 2, BattleEndStatus.BattleEndLose));
            check("losing discards the draw without best rounds, first clear or quest credit",
                Prize(loss) is { IsWin: false, Reward.ItemList_.Count: 0 } &&
                (await State(1)) is { IFHHFBIJOFC: 0, LFFBKJBJJDD: 0, MLOGJKEOCPP: false } &&
                missions.GetSubMissionStatus(201073101) != MissionPhaseEnum.Finish);

            var credits = player.Data.Scoin;
            var jade = player.Data.Hcoin;
            await Match(1, own);
            var round = await Enter(1);
            var cleared = Result(round, 0);
            var changed = Changed(await Finish(cleared));
            check("the league charges at least one cycle and rejects a replay",
                changed is { StageIndex: 1, EAFICCLCLLA: 1 } && Refused(await Finish(cleared)) &&
                (await State(1)).StageIndex == 1);
            var next = await Enter(1);
            check("a defeated opponent grants its buff only in later fights",
                next.StageId == 3040020 + player.Data.WorldLevel && next.BuffList.Any(buff => buff.Id == 3100041) &&
                next.BuffList.All(buff => buff.Id != 3100042));
            await Finish(Result(next, 2));
            await Finish(Result(await Enter(1), 2));
            var final = await Enter(1);
            var reward = GameData.RewardDataData[139011];
            GameData.RewardDataData.Remove(139011);
            try
            {
                check("missing first-pass reward data leaves the final result retryable",
                    Refused(await Finish(Result(final, 2))) && player.Data.Hcoin == jade &&
                    (await State(1)) is { StageIndex: 3, MLOGJKEOCPP: false });
            }
            finally { GameData.RewardDataData[139011] = reward; }
            var won = Prize(await Finish(Result(final, 2)));
            check("the first division commits its reward once and unlocks the next opponent",
                won is { IsWin: true, ChallengeId: 1, EAFICCLCLLA: 7 } &&
                won.Reward.ItemList_.Any(item => item.ItemId == 1 && item.Num == 20) &&
                player.Data.Hcoin == jade + 20 && player.Data.Scoin == credits + 10000 &&
                (await State(1)) is { IFHHFBIJOFC: 0, LFFBKJBJJDD: 7, MLOGJKEOCPP: true } &&
                (await Match(2, Member(1001, AvatarType.AvatarUpgradeAvailableType))).Retcode == 0);
            check("only the cleared league story step advances while the retired time trial stays unpaid",
                missions.GetSubMissionStatus(201073101) == MissionPhaseEnum.Finish &&
                missions.GetSubMissionStatus(201073201) != MissionPhaseEnum.Finish && !Done(6000060) &&
                (await quests.TakeQuestReward(6000060)).Item1 != Retcode.RetSucc);
            check("giving up an unstarted draw is idempotent and keeps previous division records",
                (await GiveUp(2)).Retcode == 0 && (await GiveUp(2)).Retcode != 0 &&
                (await State(1)).LFFBKJBJJDD == 7);

            var routes = true;
            foreach (var row in BoxingClubRules.Challenges.Where(row => !row.Exhibition))
            {
                var id = (uint)row.Id;
                var beforeJade = player.Data.Hcoin;
                routes &= (await Match(id, own)).Retcode == 0;
                foreach (var step in row.Rounds)
                {
                    var stage = await Enter(id);
                    routes &= stage.StageId == step.EventId * 10 + player.Data.WorldLevel;
                    await Finish(Result(stage));
                }
                routes &= (await State(id)).LFFBKJBJJDD == 4 && player.Data.Hcoin == beforeJade + (id == 1 ? 0 : 20);
            }
            check("every division clears in sequence and a faster replay improves only the record", routes);
            await Talk(201073502);
            check("the heavyweight clear enables Dr. Dig's post-match dialogue",
                missions.GetSubMissionStatus(201073502) == MissionPhaseEnum.Finish);

            var selected = await Core(6, 3101091);
            check("the core technique determines the stage group before the exhibition roster is set",
                selected.OCDLPDDMCLP is { IFHHFBIJOFC: 58, HODLKBMKMCF: 3101091, StageIndex: 0 } &&
                (await Start(6)).Retcode != 0 && (await Select(6, 3101092)).Retcode != 0 &&
                (await SetTeam(6, Trial(3071212))).Retcode != 0 &&
                (await SetTeam(6, trial, trial)).Retcode != 0);
            var prepared = await SetTeam(6, trial, own);
            var exhibition = await Enter(6);
            check("the exhibition uses its selected trials, owned characters and initial technique",
                prepared.Retcode == 0 && exhibition.StageId == 4123110 + player.Data.WorldLevel &&
                exhibition.BattleAvatarList.Select(avatar => avatar.Id).SequenceEqual([3071302u, 1001u]) &&
                exhibition.BattleAvatarList[0].AvatarType == AvatarType.AvatarTrialType &&
                exhibition.BuffList.Any(buff => buff.Id == 3101091));
            await Finish(Result(exhibition));
            check("the next bout requires its own offered technique and keeps the roster locked",
                (await SetTeam(6, own)).Retcode != 0 && (await Start(6)).Retcode != 0 &&
                (await Select(6, 3101095)).Retcode != 0 && (await Select(6, 3101092)).Retcode == 0 &&
                (await Select(6, 3101093)).Retcode != 0);
            var db = DatabaseHelper.Instance ?? throw new InvalidDataException("Missing temporary database.");
            db.SaveUidData(player.Uid);
            async Task<PlayerBoxingClubData> Stored()
            {
                await using var sql = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}");
                await sql.OpenAsync();
                return EntityStores.Map[typeof(PlayerBoxingClubData)].LoadAll(sql).OfType<PlayerBoxingClubData>()
                    .Single(row => row.Uid == player.Uid);
            }
            var persisted = (await Stored()).Challenges[6].Current;
            check("an interrupted exhibition stores the opponent, roster, cycles and selected techniques",
                persisted is { StageIndex: 1, Rounds: 1, RosterLocked: true } &&
                persisted.Team.SequenceEqual([3071302, 1001]) && persisted.OptionalBuffs.SequenceEqual([3101092]));
            var teamBefore = avatars.GetOwnedAvatars().Select(avatar => avatar.BaseAvatarId).ToArray();
            player.Connection = null;
            player = new PlayerInstance(player.Data);
            await player.InitializeAsync();
            connection.Player = player;
            player.Connection = connection;
            missions = player.MissionManager ?? throw new InvalidDataException("Missing restored missions.");
            quests = player.QuestManager ?? throw new InvalidDataException("Missing restored quests.");
            await capture(async () => await player.TryEnterScene(1010204, 0, false));
            var restored = await State(6);
            var resumed = await Enter(6);
            check("the resumed exhibition carries the core and chosen buff into the correct opponent",
                restored.StageIndex == 1 && restored.EJEFDFEFOMH.SequenceEqual([3101092u]) &&
                resumed.StageId == 4123120 + player.Data.WorldLevel && resumed.BuffList.Select(buff => buff.Id).ToHashSet()
                    .IsSupersetOf([3101091u, 3101092u]));
            await Finish(Result(resumed));
            await Select(6, 3101095);
            var firstWin = Prize(await Finish(Result(await Enter(6), 4)));
            check("a six-cycle exhibition improves the applicable permanent thresholds without a timed reward",
                firstWin is { IsWin: true, EAFICCLCLLA: 6, Reward.ItemList_.Count: 0 } && Done(6000405) &&
                Done(6000422) && Done(6000429) && !Done(6000415) && !Done(6000372) &&
                (await quests.TakeQuestOptionalReward(6000372, 0)).Item1 != Retcode.RetSucc);

            var tooEarly = await Secret();
            check("a direct request cannot bypass the final exhibition and sandbag puzzle",
                tooEarly.Retcode != 0 && player.BattleInstance == null &&
                player.SceneInstance?.Entities.Values.OfType<EntityProp>().All(prop => prop.GroupId != 27) == true);
            if (tooEarly.BattleInfo != null)
                await Finish(Result(tooEarly.BattleInfo, 0, BattleEndStatus.BattleEndQuit));
            var exhibitionRoutes = true;
            foreach (var row in BoxingClubRules.Challenges.Where(row => row.Exhibition))
            {
                var id = (uint)row.Id;
                exhibitionRoutes &= (await Core(id, (uint)row.CoreBuff)).Retcode == 0 &&
                    (await SetTeam(id, Trial((uint)row.Trials[0]), Trial((uint)row.Trials[1]))).Retcode == 0;
                foreach (var step in row.Rounds)
                {
                    if (step.Options is { Length: > 0 } choices)
                        exhibitionRoutes &= (await Select(id, (uint)choices[0])).Retcode == 0;
                    var stage = await Enter(id);
                    exhibitionRoutes &= stage.StageId == step.EventId * 10 + player.Data.WorldLevel;
                    await Finish(Result(stage));
                }
                exhibitionRoutes &= (await State(id)).LFFBKJBJJDD == 3;
            }
            check("the seven schools unlock in order and contribute to the permanent challenge milestones",
                exhibitionRoutes && Done(6000398) && Done(6000412) && Done(6000413) && Done(6000414) && !Done(6000397));
            var beforePrize = player.Data.Hcoin;
            var request = new EMHALMBFHKG { ODJIJFJCHHB = { 6000398 } };
            var permanent = await Request(CmdIds.TakeQuestRewardCsReq, request, CmdIds.TakeQuestRewardScRsp,
                TakeQuestRewardScRsp.Parser);
            var repeat = await Request(CmdIds.TakeQuestRewardCsReq, request, CmdIds.TakeQuestRewardScRsp,
                TakeQuestRewardScRsp.Parser);
            check("the permanent all-schools reward enters inventory only once",
                permanent.Retcode == 0 && repeat.Retcode != 0 && player.Data.Hcoin == beforePrize + 50);
            check("the last school triggers the follow-up story, including the hidden ring switch",
                missions.GetSubMissionStatus(801520101) == MissionPhaseEnum.Finish &&
                missions.GetSubMissionStatus(801520301) == MissionPhaseEnum.Finish);
            var inventory = player.InventoryManager ?? throw new InvalidDataException("Missing inventory.");
            var oldPrize = inventory.Data.MaterialItems.FirstOrDefault(item => item.ItemId == 140363)?.Count ?? 0;
            await Talk(801520302);
            await Talk(801520302);
            check("Dr. Dig's mystery prize is granted once by his follow-up dialogue",
                missions.GetSubMissionStatus(801520302) == MissionPhaseEnum.Finish &&
                inventory.Data.MaterialItems.FirstOrDefault(item => item.ItemId == 140363)?.Count == oldPrize + 1);
            var bag = (await Request(CmdIds.GetSceneMapInfoCsReq,
                new GetSceneMapInfoCsReq { SceneIdentifiers = { new SceneIdentifier { FloorId = 10102004 } } },
                CmdIds.GetSceneMapInfoScRsp, GetSceneMapInfoScRsp.Parser)).SceneMapInfo.Single();
            check("the final exhibition exposes the punching bag and its live interaction on the same visit",
                bag.FloorSavedValueMap.TryGetValue("BoxClub2Hide", out var open) && open == 1 &&
                player.SceneInstance?.Entities.Values.OfType<EntityProp>()
                    .Any(prop => prop.GroupId == 27 && prop.InstId == 300001) == true &&
                missions.GetSubMissionStatus(801520102) == MissionPhaseEnum.Accept);
            await Talk(801520103);
            var expectedStage = 4120000u + (uint)(player.LineupManager?.StageResolveWorldLevel() ?? player.Data.WorldLevel);
            var wrong = await Secret(expectedStage);
            check("an incorrect sandbag sequence cannot start the hidden fight by its raw stage ID",
                wrong.Retcode != 0 && missions.GetSubMissionStatus(801520102) == MissionPhaseEnum.Accept);
            if (wrong.BattleInfo != null) await Finish(Result(wrong.BattleInfo, 0, BattleEndStatus.BattleEndQuit));
            await Talk(801520102);
            var secret = await Secret();
            check("the correct sandbag dialogue enters the world-scaled hidden opponent",
                secret.Retcode == 0 && secret.BattleInfo?.StageId == expectedStage &&
                missions.GetSubMissionStatus(801520104) == MissionPhaseEnum.Accept);
            if (secret.BattleInfo != null)
            {
                await Finish(Result(secret.BattleInfo, 1, BattleEndStatus.BattleEndLose));
                check("losing the sandbag battle leaves the story objective active",
                    missions.GetSubMissionStatus(801520104) == MissionPhaseEnum.Accept);
                var retry = await Secret();
                if (retry.BattleInfo != null) await Finish(Result(retry.BattleInfo));
                await Talk(801520105);
                check("the hidden victory and final conversation close the sandbag story",
                    missions.GetSubMissionStatus(801520104) == MissionPhaseEnum.Finish &&
                    missions.GetMainMissionStatus(8015201) == MissionPhaseEnum.Finish);
            }
            check("Fight Club battles leave the world team and persistent trial roster intact",
                player.LineupManager?.GetCurLineup()?.BaseAvatars?.Select(slot => slot.BaseAvatarId)
                    .SequenceEqual(before) == true &&
                player.AvatarManager?.GetOwnedAvatars().Select(avatar => avatar.BaseAvatarId)
                    .SequenceEqual(teamBefore) == true &&
                avatars.Data.TrialAvatars.Select(avatar => avatar.SpecialAvatarId).SequenceEqual(previousTrials));
            db.SaveUidData(player.Uid);
            var saved = await Stored();
            check("the completed league and exhibition save only their permanent clear records",
                BoxingClubRules.Challenges.All(row => saved.Challenges.GetValueOrDefault(row.Id) is
                    { Current: null, FirstClearTaken: true, BestRounds: > 0 }));
        }
        finally
        {
            player.Connection = null;
            ConfigManager.Config.ServerOption.EnableQuest = enableQuest;
            GameData.ActivityConfig = schedule;
        }
    }
}
