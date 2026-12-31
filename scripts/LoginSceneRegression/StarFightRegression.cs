using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Generated;
using March7thHoney.Database.StarFight;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.StarFight;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Enums.Scene;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using March7thHoney.Util;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;
using ActivityScheduleData = March7thHoney.Data.Custom.ActivityScheduleData;

internal static class StarFightRegression
{
    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        var schedule = JsonConvert.DeserializeObject<ActivityConfig>(
            File.ReadAllText(Path.Combine(repository, "Config/Custom/ActivityConfig.json"))) ??
            throw new InvalidDataException("Missing activity schedule.");
        var savedSchedule = GameData.ActivityConfig;
        var savedQuests = ConfigManager.Config.ServerOption.EnableQuest;
        var player = new PlayerInstance(650160);
        try
        {
            GameData.ActivityConfig = schedule;
            ConfigManager.Config.ServerOption.EnableQuest = true;
            await player.InitializeAsync();
            var avatars = player.AvatarManager ?? throw new InvalidOperationException("Missing avatar manager.");
            await avatars.AddAvatar(1001, false, false);
            await avatars.AddAvatar(1407, false, false);
            var questManager = player.QuestManager ?? throw new InvalidOperationException("Missing quest manager.");
            var connection = new ProbeConnection(peer) { Player = player };
            player.Connection = connection;
            var world = 3;
            player.Data.WorldLevel = world;
            bool Done(int quest) => questManager.GetQuestStatus(quest) is QuestStatus.QuestFinish or QuestStatus.QuestClose;
            check("StarFight registers data, start and wave objectives",
                HandlerManager.GetHandler(CmdIds.GetStarFightDataCsReq) != null &&
                HandlerManager.GetHandler(CmdIds.StartStarFightLevelCsReq) != null &&
                MissionManager.FinishTypeHandlers.ContainsKey(MissionFinishTypeEnum.StarFightStageFinishWithWave));
            check("StarFight schedule, stage rows, trial avatars and battle targets match the current season",
                StarFightManager.Groups.Count == 7 && StarFightManager.Groups.All(group =>
                    schedule.ScheduleData.Any(row => row.ActivityId == group.ModuleId && row.PanelId == 50033) &&
                    GameData.MazeBuffData.ContainsKey(group.BuffId * 10 + 1) &&
                    group.TrialIds.All(id => GameData.SpecialAvatarData.ContainsKey(id * 10 + world)) &&
                    new[] { group.EasyEvent, group.HardEvent }.All(id => Enumerable.Range(0, 7).All(level =>
                        GameData.PlaneEventData.TryGetValue(id * 10 + level, out var plane) &&
                        GameData.StageConfigData.ContainsKey(plane.StageID)))) &&
                Enumerable.Range(5001701, 4).All(GameData.BattleTargetConfigData.ContainsKey));

            Task<List<(ushort Id, byte[] Body)>> Send(int id, IMessage message)
            {
                var handler = HandlerManager.GetHandler(id) ?? throw new InvalidOperationException($"Missing handler {id}.");
                return capture(() => handler.OnHandle(connection, [], message.ToByteArray()));
            }
            async Task<GetStarFightDataScRsp> Query()
            {
                var frames = await Send(CmdIds.GetStarFightDataCsReq, new GetStarFightDataCsReq());
                return GetStarFightDataScRsp.Parser.ParseFrom(frames.Single(f => f.Id == CmdIds.GetStarFightDataScRsp).Body);
            }

            async Task<StartStarFightLevelScRsp> Start(uint group, uint level, params EBGJAKBKPAN[] team)
            {
                var req = new StartStarFightLevelCsReq { GroupId = group, DBKHHCGGKNN = level };
                req.AvatarList.AddRange(team);
                var frames = await Send(CmdIds.StartStarFightLevelCsReq, req);
                return StartStarFightLevelScRsp.Parser.ParseFrom(frames.Single(f => f.Id == CmdIds.StartStarFightLevelScRsp).Body);
            }
            static EBGJAKBKPAN Own(uint id) => new() { AvatarType = AvatarType.AvatarFormalType, AvatarId = id };
            static EBGJAKBKPAN Trial(uint id) => new() { AvatarType = AvatarType.AvatarTrialType, AvatarId = id };
            static PVEBattleResultCsReq Result(SceneBattleInfo battle, BattleEndStatus status, uint waves,
                uint turns = 1, uint left = 0) => new()
            {
                StageId = battle.StageId,
                BattleId = battle.BattleId,
                EndStatus = status,
                Stt = new BattleStatistics { RoundCnt = turns, CocoonDeadWave = waves, IEOGEFBLNEL = left }
            };
            static StarFightDataChangeNotify? Update(List<(ushort Id, byte[] Body)> frames) =>
                frames.Where(frame => frame.Id == CmdIds.StarFightDataChangeNotify)
                    .Select(frame => StarFightDataChangeNotify.Parser.ParseFrom(frame.Body)).SingleOrDefault();
            static bool Rejected(List<(ushort Id, byte[] Body)> frames) =>
                Update(frames) == null && frames.Any(frame => frame.Id == CmdIds.PVEBattleResultScRsp &&
                                          PVEBattleResultScRsp.Parser.ParseFrom(frame.Body).Retcode != 0);
            var schedules = await Send(CmdIds.GetActivityScheduleConfigCsReq, new GetActivityScheduleConfigCsReq());
            var scheduleResponse = GetActivityScheduleConfigScRsp.Parser.ParseFrom(
                schedules.Single(frame => frame.Id == CmdIds.GetActivityScheduleConfigScRsp).Body);
            check("the event list packet publishes every Morning Starlight module on panel 50033",
                StarFightManager.Groups.All(group => scheduleResponse.ScheduleData.Any(row =>
                    row.PanelId == 50033 && row.ActivityId == group.ModuleId)));

            var team = new[] { Trial(3321407), Own(1001), Trial(3321203) };
            player.Data.Level = 20;
            check("StarFight player-level gate leaves the battle slot empty",
                (await Start(100, 1, team)).Retcode != 0 && player.BattleInstance == null);
            player.Data.Level = 21;
            var missions = player.MissionManager ?? throw new InvalidOperationException("Missing missions.");
            var savedOverride = missions.Data.EnableMissionOverride;
            missions.Data.EnableMissionOverride = true;
            await capture(async () => await player.TryEnterScene(1000101, 0, false));
            await capture(async () => await missions.AcceptMainMission(8032301));
            async Task<SceneMapInfo> EntryMap()
            {
                var frames = await Send(CmdIds.GetSceneMapInfoCsReq,
                    new GetSceneMapInfoCsReq { SceneIdentifiers = { new SceneIdentifier { FloorId = 10001001 } } });
                return GetSceneMapInfoScRsp.Parser.ParseFrom(
                    frames.Single(frame => frame.Id == CmdIds.GetSceneMapInfoScRsp).Body).SceneMapInfo.Single();
            }

            var researcher = await EntryMap();
            check("the guide starts at the Master Control Zone researcher in a client-owned group",
                missions.GetSubMissionStatus(803230101) == MissionPhaseEnum.Accept &&
                researcher.MazeGroupList.Any(group => group.GroupId == 167) &&
                researcher.ClientGroupMissionInfo.SubMissionStatusList.Any(s =>
                    s.Id == 803230101 && s.Status == MissionStatus.MissionDoing) &&
                player.SceneInstance?.FloorInfo?.Groups.GetValueOrDefault(167) is { LoadSide: GroupLoadSideEnum.Client } npcGroup &&
                npcGroup.NPCList.Any(npc => npc.ID == 400001 && npc.NPCID == 10216));
            await Send(CmdIds.FinishTalkMissionCsReq, new FinishTalkMissionCsReq
            {
                SubMissionId = 803230101, TalkStr = "Mission_803230101"
            });
            var terminal = await EntryMap();
            check("the researcher's dialogue exposes the terminal and its interaction trigger",
                missions.GetSubMissionStatus(803230102) == MissionPhaseEnum.Accept &&
                terminal.MazeGroupList.Any(group => group.GroupId == 166) &&
                terminal.ClientGroupMissionInfo.SubMissionStatusList.Any(s =>
                    s.Id == 803230102 && s.Status == MissionStatus.MissionDoing) &&
                player.SceneInstance?.FloorInfo?.Groups.GetValueOrDefault(166) is { LoadSide: GroupLoadSideEnum.Client } propGroup &&
                propGroup.PropList.Select(prop => prop.ID).ToHashSet().IsSupersetOf([300001, 300002]));
            check("StarFight new account has no challenge records", (await Query()).JJIDNKDKMLE.Count == 0);
            check("StarFight refuses locked hard mode, previous season, missing group, unknown difficulty and empty team",
                (await Start(100, 2, team)).Retcode == (uint)Retcode.RetChallengeNotFinish &&
                (await Start(1, 1, team)).Retcode != 0 && (await Start(uint.MaxValue, 1, team)).Retcode != 0 &&
                (await Start(100, 0, team)).Retcode != 0 && (await Start(100, 3, team)).Retcode != 0 &&
                (await Start(100, 1)).Retcode != 0 && player.BattleInstance == null);
            var beforeTrials = avatars.Data.TrialAvatars.Select(a => a.SpecialAvatarId).ToList();
            check("invalid StarFight teams cannot alter the trial roster or start a battle",
                (await Start(100, 1, Trial(3321404))).Retcode != 0 &&
                (await Start(100, 1, Trial(3321407), Own(1407))).Retcode != 0 &&
                (await Start(100, 1, Own(uint.MaxValue))).Retcode != 0 &&
                (await Start(100, 1, new EBGJAKBKPAN { AvatarType = AvatarType.AvatarAssistType, AvatarId = 1001 })).Retcode != 0 &&
                (await Start(100, 1, Own(1001), Own(1001), Own(1001), Own(1001), Own(1001))).Retcode != 0 &&
                player.BattleInstance == null && beforeTrials.SequenceEqual(avatars.Data.TrialAvatars.Select(a => a.SpecialAvatarId)));
            GameData.ActivityConfig = new ActivityConfig
            {
                ScheduleData = [new ActivityScheduleData { ActivityId = 5003302, PanelId = 50033, EndTime = 1 }]
            };
            check("StarFight refuses a closed schedule", (await Start(100, 1, team)).Retcode != 0);
            GameData.ActivityConfig = schedule;
            var lineup = player.LineupManager?.GetCurLineup() ?? throw new InvalidOperationException("Missing lineup.");
            var lineupBefore = lineup.BaseAvatars?.Select(slot => slot.BaseAvatarId).ToArray() ?? [];
            var easy = await Start(100, 1, team);
            check("StarFight normal stage honors world level, selected slots, activity buff and the two-wave target",
                easy is { Retcode: 0, GroupId: 100, DBKHHCGGKNN: 1, BattleInfo: { StageId: 4230013, RoundsLimit: 5 } } &&
                easy.BattleInfo.BattleAvatarList.Select(a => a.Id).SequenceEqual(team.Select(a => a.AvatarId)) &&
                easy.BattleInfo.BattleAvatarList.Select(a => a.AvatarType).SequenceEqual(team.Select(a => a.AvatarType)) &&
                easy.BattleInfo.BuffList.Any(b => b.Id == 3140002) &&
                easy.BattleInfo.BattleTargetInfo[5].BattleTargetList_.Select(t => t.Id).SequenceEqual([5001704u]));
            if (easy.BattleInfo == null) return;
            check("a second StarFight start is rejected during the existing battle",
                (await Start(100, 1, team)).Retcode == (uint)Retcode.RetInBattleNow);
            var valid = Result(easy.BattleInfo, BattleEndStatus.BattleEndWin, 2, 3, 2);
            var stale = valid.Clone();
            stale.BattleId++;
            var wrongStage = valid.Clone();
            wrongStage.StageId++;
            check("a mismatched or impossible result cannot steal the active StarFight battle",
                Rejected(await Send(CmdIds.PVEBattleResultCsReq, stale)) &&
                Rejected(await Send(CmdIds.PVEBattleResultCsReq, wrongStage)) &&
                Rejected(await Send(CmdIds.PVEBattleResultCsReq,
                    Result(easy.BattleInfo, BattleEndStatus.BattleEndWin, 3))) &&
                player.BattleInstance?.BattleId == easy.BattleInfo.BattleId && !Done(6060100));
            var easyFrames = await Send(CmdIds.PVEBattleResultCsReq, valid);
            check("StarFight easy completion unlocks only its own hard stage and notifies before the result",
                Update(easyFrames) is { GroupId: 100, KDKKNFGPNAB: { GroupId: 100, EBDDDCBKPAC: 1, NDBGPGODBPH: false } } &&
                easyFrames.FindIndex(f => f.Id == CmdIds.StarFightDataChangeNotify) <
                easyFrames.FindIndex(f => f.Id == CmdIds.PVEBattleResultScRsp) &&
                Done(6060100) && !Done(6060104) && !Done(6060101) &&
                (await Start(101, 2, Trial(3321404))).Retcode == (uint)Retcode.RetChallengeNotFinish);
            check("a repeated StarFight completion grants no additional progress",
                Rejected(await Send(CmdIds.PVEBattleResultCsReq, valid)));

            await Send(CmdIds.FinishTalkMissionCsReq, new FinishTalkMissionCsReq
            {
                SubMissionId = 803230102, TalkStr = "Mission_803230102"
            });
            check("finishing the terminal guide enables the StarFight panel shortcut",
                missions.GetMainMissionStatus(8032301) == MissionPhaseEnum.Finish);
            missions.Data.EnableMissionOverride = savedOverride;
            var hard = await Start(100, 2, team);
            check("StarFight hard loads the six-turn stage and its configured goals",
                hard is { Retcode: 0, GroupId: 100, DBKHHCGGKNN: 2, BattleInfo: { StageId: 4230113, RoundsLimit: 6 } } &&
                hard.BattleInfo.BattleTargetInfo[5].BattleTargetList_.Select(t => t.Id)
                    .SequenceEqual([5001701u, 5001702u, 5001703u]));
            if (hard.BattleInfo == null) return;
            var quit = await Send(CmdIds.PVEBattleResultCsReq, Result(hard.BattleInfo, BattleEndStatus.BattleEndQuit, 6));
            check("a quit does not submit the claimed perfect wave count",
                Update(quit) == null && !Done(6060101) && player.BattleInstance == null);
            var upgraded = team.Select(member => member.Clone()).ToArray();
            upgraded[1].AvatarType = AvatarType.AvatarUpgradeAvailableType;
            var attempt = await Start(100, 2, upgraded);
            check("StarFight accepts an own avatar the client offers at full level", attempt is { Retcode: 0, BattleInfo: not null });
            if (attempt.BattleInfo == null) return;
            var partial = Result(attempt.BattleInfo, BattleEndStatus.BattleEndLose, 4, 6);
            partial.Stt.EndReason = BattleEndReason.TurnLimit;
            var partialRecord = Update(await Send(CmdIds.PVEBattleResultCsReq, partial));
            check("a hard time limit counts cleared waves and only matching objective thresholds",
                partialRecord?.KDKKNFGPNAB is { NDBGPGODBPH: true, CEOEOEBOLNN: 4, KDNBADEGDNK: 0, EBDDDCBKPAC: 1 } &&
                Done(6060101) && Done(6060102) && !Done(6060103) && Done(6060129) &&
                !Done(6060136) && !Done(6060105));
            async Task<JFGCABMMKAB?> HardRecord(uint waves, uint remaining)
            {
                var start = await Start(100, 2, team);
                var report = Result(start.BattleInfo, BattleEndStatus.BattleEndWin, waves, 6 - remaining, remaining);
                return Update(await Send(CmdIds.PVEBattleResultCsReq, report))?.KDKKNFGPNAB;
            }

            check("a full StarFight clear advances remaining objectives and the perfect quest",
                await HardRecord(6, 1) is { CEOEOEBOLNN: 6, EBDDDCBKPAC: 2, KDNBADEGDNK: 1 } &&
                Done(6060103) && Done(6060136));
            check("a weaker replay cannot replace the record, ties keep the best remaining turns",
                await HardRecord(5, 4) is { CEOEOEBOLNN: 6, KDNBADEGDNK: 1 } &&
                await HardRecord(6, 3) is { CEOEOEBOLNN: 6, KDNBADEGDNK: 3 } &&
                await HardRecord(6, 2) is { CEOEOEBOLNN: 6, KDNBADEGDNK: 3 });
            var snapshot = await Query();
            check("StarFight data reports the best record and preserves the normal lineup and trial roster",
                snapshot.JJIDNKDKMLE is [{ GroupId: 100, CEOEOEBOLNN: 6, KDNBADEGDNK: 3, EBDDDCBKPAC: 2 }] &&
                player.LineupManager?.GetCurLineup()?.BaseAvatars?.Select(slot => slot.BaseAvatarId)
                    .SequenceEqual(lineupBefore) == true &&
                beforeTrials.SequenceEqual(avatars.Data.TrialAvatars.Select(a => a.SpecialAvatarId)));
            var groupCheck = true;
            foreach (var group in StarFightManager.Groups.Where(row => row.Id != 100))
            {
                var members = group.TrialIds.Select(id => Trial((uint)id)).ToArray();
                var first = await Start((uint)group.Id, 1, members);
                if (first.BattleInfo == null || first.BattleInfo.StageId != group.EasyEvent * 10 + world)
                {
                    groupCheck = false;
                    break;
                }
                await Send(CmdIds.PVEBattleResultCsReq, Result(first.BattleInfo, BattleEndStatus.BattleEndWin, 2));
                var second = await Start((uint)group.Id, 2, members);
                if (second.BattleInfo == null || second.BattleInfo.StageId != group.HardEvent * 10 + world)
                {
                    groupCheck = false;
                    break;
                }
                await Send(CmdIds.PVEBattleResultCsReq, Result(second.BattleInfo, BattleEndStatus.BattleEndWin, 6));
            }
            check("every current-season group starts both event IDs, including the swapped final pair",
                groupCheck && (await Query()).JJIDNKDKMLE.Count == StarFightManager.Groups.Count);
            check("StarFight wave milestones complete the aggregate quests for the whole season",
                Done(6060128) && Done(6060143) && Done(6060151));
            var db = DatabaseHelper.Instance ?? throw new InvalidOperationException("Missing regression DB.");
            db.SaveUidData(player.Uid);
            await using var sqlite = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}");
            await sqlite.OpenAsync();
            var restored = EntityStores.Map[typeof(PlayerStarFightData)].LoadAll(sqlite).OfType<PlayerStarFightData>()
                .Single(row => row.Uid == player.Uid);
            check("StarFight records survive a database round trip",
                restored.Groups.Count == StarFightManager.Groups.Count &&
                restored.Groups[100] is { HardMaxWave: 6, HardMaxLeftTurn: 3, MaxPassDifficulty: 2 });
            var other = new PlayerInstance(650161);
            await other.InitializeAsync();
            check("another account has neither the cleared groups nor an unlocked hard battle",
                other.GetComponent<StarFightManager>().Data.Groups.Count == 0 &&
                other.QuestManager?.GetQuestStatus(6060100) == QuestStatus.QuestDoing);
        }
        finally
        {
            player.Connection = null;
            player.BattleInstance = null;
            ConfigManager.Config.ServerOption.EnableQuest = savedQuests;
            GameData.ActivityConfig = savedSchedule;
        }
    }
}
