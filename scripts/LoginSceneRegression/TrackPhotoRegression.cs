using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Generated;
using March7thHoney.Database.TrackPhoto;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using March7thHoney.Util;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;

internal static class TrackPhotoRegression
{
    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        var configured = GameData.TrackPhotoConfig;
        var schedule = GameData.ActivityConfig;
        var enabled = ConfigManager.Config.ServerOption.EnableQuest;
        var player = new PlayerInstance(60291);
        try
        {
            Directory.CreateDirectory(Path.Combine(scratch, "Custom"));
            File.Copy(Path.Combine(repository, "Config/Custom/TrackPhoto.json"),
                Path.Combine(scratch, "Custom/TrackPhoto.json"), overwrite: true);
            var config = ResourceManager.LoadCustomFile<TrackPhotoConfig>("TrackPhoto", "TrackPhoto");
            var activity = JsonConvert.DeserializeObject<ActivityConfig>(
                File.ReadAllText(Path.Combine(repository, "Config/Custom/ActivityConfig.json")));
            var registered = new[]
            {
                CmdIds.GetTrackPhotoActivityDataCsReq, CmdIds.StartTrackPhotoStageCsReq,
                CmdIds.SettleTrackPhotoStageCsReq, CmdIds.QuitTrackPhotoStageCsReq
            }.All(id => HandlerManager.GetHandler(id) != null);
            check("TrackPhoto has a schedule, scoring rules, request and finish handlers",
                registered && config?.Stages.Count == 6 && config.Targets.Count == 4 &&
                config.Stages.All(stage => activity?.ScheduleData.Any(row => row.ActivityId == stage.ActivityModuleID &&
                    row.PanelId == 50017) == true) &&
                MissionManager.FinishTypeHandlers.ContainsKey(MissionFinishTypeEnum.TrackPhotoSettleStageCnt) &&
                MissionManager.FinishTypeHandlers.ContainsKey(MissionFinishTypeEnum.TrackPhotoStageStarCnt));
            if (!registered || config == null || activity == null) return;

            GameData.TrackPhotoConfig = config;
            GameData.ActivityConfig = activity;
            ConfigManager.Config.ServerOption.EnableQuest = true;
            await player.InitializeAsync();
            var start = await player.TryEnterScene(1000001, 0, false);
            var world = player.SceneInstance;
            var missions = player.MissionManager;
            var quests = player.QuestManager;
            check("the camera run starts on an ordinary world floor", start.Success && world != null);
            if (world == null || missions == null || quests == null) return;
            var connection = new ProbeConnection(peer) { Player = player };
            player.Connection = connection;
            Task<List<(ushort Id, byte[] Body)>> Send(int id, IMessage req)
            {
                var handler = HandlerManager.GetHandler(id) ?? throw new InvalidOperationException($"Unhandled {id}");
                return capture(() => handler.OnHandle(connection, [], req.ToByteArray()));
            }

            async Task<T> Request<T>(int id, IMessage req, int rspId, MessageParser<T> parser) where T : IMessage<T>
            {
                var replies = await Send(id, req);
                return parser.ParseFrom(replies.Last(row => row.Id == rspId).Body);
            }

            Task<StartRaidScRsp> Enter(int raidId) => Request(CmdIds.StartRaidCsReq,
                new StartRaidCsReq { RaidId = (uint)raidId }, CmdIds.StartRaidScRsp, StartRaidScRsp.Parser);
            Task<StartTrackPhotoStageScRsp> Begin(uint id, bool restart = false) => Request(
                CmdIds.StartTrackPhotoStageCsReq, new StartTrackPhotoStageCsReq { StageId = id, LCPPNDPKHPH = restart },
                CmdIds.StartTrackPhotoStageScRsp, StartTrackPhotoStageScRsp.Parser);
            Task<SettleTrackPhotoStageScRsp> Finish(SettleTrackPhotoStageCsReq result) =>
                Request(CmdIds.SettleTrackPhotoStageCsReq, result, CmdIds.SettleTrackPhotoStageScRsp,
                    SettleTrackPhotoStageScRsp.Parser);
            Task<GetTrackPhotoActivityDataScRsp> Query() => Request(CmdIds.GetTrackPhotoActivityDataCsReq,
                new GetTrackPhotoActivityDataCsReq(), CmdIds.GetTrackPhotoActivityDataScRsp,
                GetTrackPhotoActivityDataScRsp.Parser);

            async Task<SceneMapInfo> CameraMap()
            {
                var mapped = await Request(CmdIds.GetSceneMapInfoCsReq,
                    new GetSceneMapInfoCsReq { SceneIdentifiers = { new SceneIdentifier { FloorId = 10201001 } } },
                    CmdIds.GetSceneMapInfoScRsp, GetSceneMapInfoScRsp.Parser);
                return mapped.SceneMapInfo.Single();
            }

            // The client owns NPC 12191, whose mapping icon 2436 lives in group 253. Group visibility
            // and a doing hub sub are both needed for the NPC to be usable.
            missions.Data.EnableMissionOverride = false;
            var remote = await CameraMap();
            var offStatus = await Request(CmdIds.GetMissionStatusCsReq, new GetMissionStatusCsReq
            {
                MainMissionIdList = { 8024301, 8024307 }, SubMissionIdList = { 802430701, 802430702 }
            }, CmdIds.GetMissionStatusScRsp, GetMissionStatusScRsp.Parser);
            var cameraFloor = GameData.GetFloorInfo(10201001);
            check("missions off exposes the real camera marker and keeps the introduction and hub separate",
                cameraFloor?.Groups.GetValueOrDefault(253)?.NPCList.Any(npc =>
                    npc.ID == 400001 && npc.NPCID == 12191 && !npc.IsDelete) == true &&
                remote.MazeGroupList.Any(group => group.GroupId == 253) &&
                remote.MazeGroupList.All(group => group.GroupId != 266) &&
                remote.ClientGroupMissionInfo.SubMissionStatusList.Any(sub =>
                    sub.Id == 802430702 && sub.Status == MissionStatus.MissionDoing) &&
                offStatus.FinishedMainMissionIdList.Contains(8024301u) &&
                offStatus.UnfinishedMainMissionIdList.Contains(8024307u) &&
                offStatus.SubMissionStatusList.Any(sub => sub.Id == 802430702 && sub.Status == MissionStatus.MissionDoing));
            missions.Data.EnableMissionOverride = true;
            await missions.AcceptMainMission(8024301, false);
            var guide = await CameraMap();
            check("the guide NPC appears first on a story account",
                guide.MazeGroupList.Any(group => group.GroupId == 266) &&
                guide.MazeGroupList.All(group => group.GroupId != 253));
            var arrival = await player.TryEnterScene(102010102, 0, false);
            if (!arrival.Success || player.SceneInstance is not { } lobby)
                throw new InvalidOperationException("TrackPhoto activity entrance is missing");
            world = lobby;
            await Send(CmdIds.FinishTalkMissionCsReq, new FinishTalkMissionCsReq { TalkStr = "Mission_802430101" });
            var hub = await CameraMap();
            check("the real introduction dialogue opens the photographer NPC and the first settlement step",
                missions.GetSubMissionStatus(802430102) == MissionPhaseEnum.Accept &&
                missions.GetSubMissionStatus(802430702) == MissionPhaseEnum.Accept &&
                hub.MazeGroupList.Any(group => group.GroupId == 253) &&
                hub.ClientGroupMissionInfo.SubMissionStatusList.Any(sub =>
                    sub.Id == 802430702 && sub.Status == MissionStatus.MissionDoing));
            check("an unopened stage has no run, and a locked stage cannot enter its raid",
                (await Query()).PEDCKGNNPAJ.Count == 0 && (await Begin(1)).Retcode != 0 &&
                (await Enter(40237001)).Retcode != 0 && ReferenceEquals(player.SceneInstance, world));

            var targets = config.Targets.ToDictionary(row => row.NpcTemplateID);
            foreach (var stage in config.Stages.OrderBy(row => row.StageID))
            {
                if (stage.UnlockSubMissionID != 0)
                    missions.Data.SetSubMissionStatus(stage.UnlockSubMissionID, MissionPhaseEnum.Finish);
                var raid = await Enter(stage.RaidID);
                var scene = raid.Scene?.SceneInfo;
                check($"photo stage {stage.StageID} uses its configured raid, leaving the world and party untouched",
                    raid.Retcode == 0 && scene?.EntryId == stage.RaidID && raid.Scene?.Lineup?.IsVirtual == true &&
                    ReferenceEquals(player.SceneInstance, world) && player.Data.EntryId == world.EntryId &&
                    player.RaidManager?.Data.CurRaidId == 0);
                if (scene == null) return;
                var npcs = scene.EntityGroupList.SelectMany(group => group.EntityList)
                    .Where(entity => entity.Npc != null && targets.ContainsKey((int)entity.Npc.NpcId)).ToList();
                check($"photo stage {stage.StageID} carries exactly its live targets",
                    npcs.Count == stage.TotalTrashCanNum && npcs.Select(row => row.EntityId).Distinct().Count() == npcs.Count);
                var run = await Begin(stage.StageID);
                check("starting the same stage is idempotent and the active raid rejects a foreign stage",
                    run.Retcode == 0 && run.TransNo > 0 && (await Begin(stage.StageID)).TransNo == run.TransNo &&
                    (await Begin(stage.StageID + 1)).Retcode != 0);
                var report = new SettleTrackPhotoStageCsReq { StageId = stage.StageID, CostTime = 90000 };
                foreach (var entity in npcs)
                    report.PIGLHELGMIJ.Add(new PNICDFFMDDB
                    {
                        EntityId = entity.EntityId, ADGCOJLMGAH = targets[(int)entity.Npc.NpcId].ExtraScore > 0
                    });

                if (stage.StageID == 1)
                {
                    var current = await Request(CmdIds.GetCurSceneInfoCsReq, new GetCurSceneInfoCsReq(),
                        CmdIds.GetCurSceneInfoScRsp, GetCurSceneInfoScRsp.Parser);
                    var lineup = await Request(CmdIds.GetCurLineupDataCsReq, new GetCurLineupDataCsReq(),
                        CmdIds.GetCurLineupDataScRsp, GetCurLineupDataScRsp.Parser);
                    check("scene and lineup queries stay on the camera raid",
                        current.Scene.EntryId == scene.EntryId && lineup.Lineup.PlaneId == scene.PlaneId);
                    var invalid = report.Clone();
                    invalid.PIGLHELGMIJ[0].EntityId = scene.LeaderEntityId;
                    var duplicate = report.Clone();
                    duplicate.PIGLHELGMIJ[1] = duplicate.PIGLHELGMIJ[0].Clone();
                    var extra = report.Clone();
                    extra.PIGLHELGMIJ.First(shot => !shot.ADGCOJLMGAH).ADGCOJLMGAH = true;
                    check("actor ids, repeated shots and impossible extra scores leave the attempt usable",
                        (await Finish(invalid)).Retcode != 0 && (await Finish(duplicate)).Retcode != 0 &&
                        (await Finish(extra)).Retcode != 0 && (await Query()).PEDCKGNNPAJ.Count == 0);
                }

                var result = await Finish(report);
                check($"photo stage {stage.StageID} pays the exact configured maximum and echoes the shots",
                    result.Retcode == 0 && result.StageId == stage.StageID && result.ScoreId == stage.MaxScore &&
                    result.PIGLHELGMIJ.SequenceEqual(report.PIGLHELGMIJ));
                check("a repeated settlement cannot count the same run twice", (await Finish(report)).Retcode != 0);
                if (stage.StageID == 1)
                {
                    check("the camera settlement advances the matching story step and its tier quests",
                        missions.GetSubMissionStatus(802430102) == MissionPhaseEnum.Finish &&
                        missions.GetSubMissionStatus(802430103) == MissionPhaseEnum.Accept &&
                        quests.GetQuestStatus(6029103) == QuestStatus.QuestFinish && quests.GetQuestProgress(2000302) == 3);
                    var restart = await Begin(1, true);
                    var low = await Finish(new SettleTrackPhotoStageCsReq { StageId = 1 });
                    check("a fresh restart can score zero without reducing the record or adding extra stars",
                        restart.TransNo != run.TransNo && restart.TransNo > 0 && low.Retcode == 0 && low.ScoreId == 0 &&
                        (await Query()).PEDCKGNNPAJ.Single().MaxScore == stage.MaxScore && quests.GetQuestProgress(2000302) == 3);
                    await Begin(1, true);
                    var quit = await Request(CmdIds.QuitTrackPhotoStageCsReq, new QuitTrackPhotoStageCsReq { StageId = 1 },
                        CmdIds.QuitTrackPhotoStageScRsp, QuitTrackPhotoStageScRsp.Parser);
                    check("a quit discards the attempt", quit.Retcode == 0 && (await Finish(report)).Retcode != 0);
                }

                var left = await Send(CmdIds.LeaveRaidCsReq, new LeaveRaidCsReq { RaidId = (uint)stage.RaidID });
                check("leaving destroys the temporary lineup and returns the original scene",
                    left.Any(frame => frame.Id == CmdIds.VirtualLineupDestroyNotify) &&
                    left.Any(frame => frame.Id == CmdIds.EnterSceneByServerScNotify &&
                        EnterSceneByServerScNotify.Parser.ParseFrom(frame.Body).Scene.EntryId == world.EntryId) &&
                    left.Any(frame => frame.Id == CmdIds.LeaveRaidScRsp) && (await Begin(stage.StageID)).Retcode != 0);
            }

            var scores = (await Query()).PEDCKGNNPAJ.ToDictionary(stage => stage.StageId, stage => stage.MaxScore);
            check("the score query and cumulative-star objective reflect the finished stages",
                config.Stages.All(stage => scores.GetValueOrDefault(stage.StageID) == stage.MaxScore) &&
                quests.GetQuestStatus(2000302) == QuestStatus.QuestFinish);
            DatabaseHelper.Instance?.SaveDatabase();
            await using var db = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}");
            await db.OpenAsync();
            var stored = EntityStores.Map[typeof(PlayerTrackPhotoData)].LoadAll(db).OfType<PlayerTrackPhotoData>()
                .Single(data => data.Uid == player.Uid);
            check("the next session can restore the camera high scores from SQLite",
                config.Stages.All(stage => stored.BestScores.GetValueOrDefault(stage.StageID) == stage.MaxScore));
        }
        finally
        {
            player.Connection = null;
            GameData.TrackPhotoConfig = configured;
            GameData.ActivityConfig = schedule;
            ConfigManager.Config.ServerOption.EnableQuest = enabled;
        }
    }
}
