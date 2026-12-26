using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Generated;
using March7thHoney.Database.MusicRhythm;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using March7thHoney.Util;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;

internal static class MusicRhythmRegression
{
    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        var saved = GameData.MusicRhythmConfig;
        var schedule = GameData.ActivityConfig;
        var enabled = ConfigManager.Config.ServerOption.EnableQuest;
        var player = new PlayerInstance(60292);
        try
        {
            Directory.CreateDirectory(Path.Combine(scratch, "Custom"));
            File.Copy(Path.Combine(repository, "Config/Custom/MusicRhythm.json"),
                Path.Combine(scratch, "Custom/MusicRhythm.json"), overwrite: true);
            var rules = ResourceManager.LoadCustomFile<MusicRhythmConfig>("MusicRhythm", "MusicRhythm");
            var activity = JsonConvert.DeserializeObject<ActivityConfig>(
                File.ReadAllText(Path.Combine(repository, "Config/Custom/ActivityConfig.json")));
            var registered = new[]
            {
                CmdIds.MusicRhythmDataCsReq, CmdIds.MusicRhythmStartLevelCsReq,
                CmdIds.MusicRhythmFinishLevelCsReq, CmdIds.MusicRhythmSaveSongConfigDataCsReq
            }.All(id => HandlerManager.GetHandler(id) != null);
            check("the rhythm activity has registered handlers and a matching level and reward catalog",
                registered && rules?.Levels.Count == 27 && rules.Groups.Count == 9 && rules.Songs.Count == 4 &&
                rules.Levels.All(level => level.Valid && GameData.MusicRhythmLevelData.ContainsKey((int)level.ID) &&
                    level.StarRewardIDList.All(id => id == 0 || GameData.RewardDataData.ContainsKey(id))));
            if (!registered || rules == null || activity == null) return;

            GameData.MusicRhythmConfig = rules;
            GameData.ActivityConfig = activity;
            ConfigManager.Config.ServerOption.EnableQuest = true;
            await player.InitializeAsync();
            var connection = new ProbeConnection(peer) { Player = player };
            var missions = player.MissionManager ?? throw new InvalidOperationException("Missions unavailable");
            var quests = player.QuestManager ?? throw new InvalidOperationException("Quests unavailable");
            var inventory = player.InventoryManager ?? throw new InvalidOperationException("Inventory unavailable");
            missions.Data.EnableMissionOverride = true;
            // The global achievement prerequisite 4000001 follows completion of the prologue.
            missions.Data.SetMainMissionStatus(1000201, MissionPhaseEnum.Finish);
            await missions.HandleFinishType(MissionFinishTypeEnum.FinishMission);
            check("the prologue activates the rhythm achievements before play",
                quests.GetQuestStatus(4053623) == QuestStatus.QuestDoing &&
                quests.GetQuestStatus(4053624) == QuestStatus.QuestDoing);
            player.Connection = connection;
            var initialBadges = inventory.GetRemovableCount(270003);

            Task<List<(ushort Id, byte[] Body)>> Send(int id, IMessage req)
            {
                var handler = HandlerManager.GetHandler(id) ?? throw new InvalidOperationException($"Unhandled {id}");
                return capture(() => handler.OnHandle(connection, [], req.ToByteArray()));
            }
            async Task<T> Request<T>(int id, IMessage req, int rspId, MessageParser<T> parser) where T : IMessage<T>
            {
                var frames = await Send(id, req);
                return parser.ParseFrom(frames.Last(row => row.Id == rspId).Body);
            }
            Task<MusicRhythmDataScRsp> Query() => Request(CmdIds.MusicRhythmDataCsReq, new MusicRhythmDataCsReq(),
                CmdIds.MusicRhythmDataScRsp, MusicRhythmDataScRsp.Parser);
            Task<MusicRhythmStartLevelScRsp> Start(uint level) => Request(CmdIds.MusicRhythmStartLevelCsReq,
                new MusicRhythmStartLevelCsReq { LevelId = level }, CmdIds.MusicRhythmStartLevelScRsp,
                MusicRhythmStartLevelScRsp.Parser);
            Task<MusicRhythmFinishLevelScRsp> Finish(uint score, uint stars, bool fullCombo = false) =>
                Request(CmdIds.MusicRhythmFinishLevelCsReq, new MusicRhythmFinishLevelCsReq
                {
                    ScoreId = score, RoleStar = stars, FullCombo = fullCombo
                }, CmdIds.MusicRhythmFinishLevelScRsp, MusicRhythmFinishLevelScRsp.Parser);
            Task<MusicRhythmSaveSongConfigDataScRsp> Save(MusicRhythmGroup settings) =>
                Request(CmdIds.MusicRhythmSaveSongConfigDataCsReq,
                    new MusicRhythmSaveSongConfigDataCsReq { BENAFNHLCEO = settings },
                    CmdIds.MusicRhythmSaveSongConfigDataScRsp, MusicRhythmSaveSongConfigDataScRsp.Parser);

            async Task<SceneMapInfo> MusicMap(uint floorId)
            {
                var map = await Request(CmdIds.GetSceneMapInfoCsReq,
                    new GetSceneMapInfoCsReq { SceneIdentifiers = { new SceneIdentifier { FloorId = floorId } } },
                    CmdIds.GetSceneMapInfoScRsp, GetSceneMapInfoScRsp.Parser);
                return map.SceneMapInfo.Single();
            }

            var guideMap = await MusicMap(10306001);
            check("a story account waits for the hub and group introductions on the map",
                guideMap.MazeGroupList.All(group => group.GroupId is not (358 or 19)));
            missions.Data.EnableMissionOverride = false;
            foreach (var (floor, group, entry, flag) in new (uint, uint, int, string)[]
                     {
                         (10306001, 358, 1030601, "MusicRhythmEntrance"), (10306001, 19, 1030611, "MusicRhythm_Bird"),
                         (10001001, 159, 1030614, "MusicRhythm_PeiPei"), (10101001, 254, 1030616, "MusicRhythm_Junk"),
                         (10306001, 206, 1030612, "MusicRhythm_SoulGlad"), (20004001, 191, 1030615, "MusicRhythm_CatCake"),
                         (20101001, 102, 1030617, "MusicRhythm"), (10306001, 208, 1030613, "MusicRhythm_SchoolJunk"),
                         (10301001, 584, 1030618, "MusicRhythm_Shooting"), (10301001, 585, 1030619, "MusicRhythm_Hanu")
                     })
            {
                var map = await MusicMap(floor);
                check($"the rhythm map exposes group {group} at entrance {entry} when missions are disabled",
                    GameData.MapEntranceData.GetValueOrDefault(entry)?.FloorID == floor &&
                    map.MazeGroupList.Any(row => row.GroupId == group) && map.FloorSavedValueMap.TryGetValue(flag, out var value) && value == 1);
            }
            missions.Data.EnableMissionOverride = true;
            var initial = await Query();
            check("unplayed levels have no claimed stars, combo or advanced-difficulty flag",
                initial.LevelDataList.Count == 0 && !initial.ShowHint && initial.MusicGroup.Count == 0 &&
                initial.UnlockTrackList.Count == 0 && initial.UnlockPhaseList.Count == 0);
            check("unknown and story-locked levels cannot start, and a saved level id cannot settle a run",
                (await Start(99999)).Retcode != 0 && (await Start(201)).Retcode != 0 &&
                (await Finish(1725, 3)).Retcode == (uint)Retcode.RetMusicRhythmNotInLevel);
            missions.Data.SetSubMissionStatus(802610224, MissionPhaseEnum.Finish);
            await missions.AcceptMainMission(8026110, false);
            await Send(CmdIds.FinishTalkMissionCsReq, new FinishTalkMissionCsReq { TalkStr = "Mission_1802611001" });
            var liveMap = await MusicMap(10306001);
            var entrance = await player.TryEnterScene(1030611, 0, false);
            check("the first challenge dialogue opens the same NPC on the map and at the actual destination",
                missions.GetSubMissionStatus(1802611001) == MissionPhaseEnum.Finish &&
                liveMap.MazeGroupList.Any(group => group.GroupId == 19) && entrance.Success &&
                player.SceneInstance?.GetEntitiesInGroup<March7thHoney.GameServer.Game.Scene.Entity.EntityNpc>(19)
                    .Any(npc => npc.InstId == 400002) == true);
            check("hard difficulty requires the earlier level", (await Start(202)).Retcode ==
                (uint)Retcode.RetMusicRhythmPreDifficultyNotPass);
            var begun = await Start(201);
            check("the first valid start issues a transaction and invalid requests leave it active",
                begun.Retcode == 0 && begun.TransNo.Length != 0 && (await Start(201)).TransNo == begun.TransNo &&
                (await Start(99999)).Retcode != 0 && (await Finish(574, 3)).Retcode != 0 &&
                inventory.GetRemovableCount(270003) == initialBadges);
            var frames = await Send(CmdIds.MusicRhythmFinishLevelCsReq,
                new MusicRhythmFinishLevelCsReq { ScoreId = 575, RoleStar = 1 });
            check("the exact point threshold finishes the level and its story hook, unlocking the matching track",
                frames.Any(row => row.Id == CmdIds.MusicRhythmFinishLevelScRsp &&
                    MusicRhythmFinishLevelScRsp.Parser.ParseFrom(row.Body) is { Retcode: 0, LevelId: 201 }) &&
                frames.Any(row => row.Id == CmdIds.MusicRhythmUnlockTrackScNotify &&
                    MusicRhythmUnlockTrackScNotify.Parser.ParseFrom(row.Body).PFHNONKNHAC.Contains(11)) &&
                missions.GetSubMissionStatus(802611002) == MissionPhaseEnum.Finish &&
                missions.GetSubMissionStatus(802611005) == MissionPhaseEnum.Finish &&
                inventory.GetRemovableCount(270003) == initialBadges + 1);
            check("the same finish cannot grant another tier without a new attempt",
                (await Finish(575, 1)).Retcode != 0 && inventory.GetRemovableCount(270003) == initialBadges + 1);
            await Start(201);
            await Finish(1725, 3, true);
            await Start(201);
            await Finish(0, 0);
            var higher = await Query();
            check("a higher score grants just the new tiers, and a later loss retains stars and full combo",
                higher.LevelDataList.Single() is { LevelId: 201, UnlockLevel: 3, FullCombo: true } &&
                inventory.GetRemovableCount(270003) == initialBadges + 3 &&
                higher.UnlockTrackList.Contains(11) && (await Start(203)).Retcode != 0);

            // In the 4.8.51 client field 13 is the song id and field 12 is the preset id.
            var preset = new MusicRhythmGroup { MusicGroupPhase = 1, MusicGroupId = 1 };
            check("saving a locked editor entry is rejected", (await Save(preset)).Retcode != 0);
            missions.Data.SetSubMissionStatus(802610216, MissionPhaseEnum.Finish);
            missions.Data.SetMainMissionStatus(8026102, MissionPhaseEnum.Accept);
            missions.Data.SetSubMissionStatus(1802610201, MissionPhaseEnum.Accept);
            var invalid = preset.Clone();
            invalid.MusicGroupId = 10;
            check("a preset from another entry cannot satisfy the save objective",
                (await Save(invalid)).Retcode != 0 && missions.GetSubMissionStatus(1802610201) == MissionPhaseEnum.Accept);
            var selected = await Save(preset);
            check("a valid preset confirms the selected id, persists the selection and advances the matching story",
                selected.Retcode == 0 && selected.EFEGLAOAJDA == 1 &&
                missions.GetSubMissionStatus(1802610201) == MissionPhaseEnum.Finish &&
                (await Query()).MusicGroup.Single().Equals(preset));

            var empty = new MusicRhythmGroup { MusicGroupPhase = 1 };
            empty.BBINFDHMGII.AddRange(new uint[] { 0, 0, 0 });
            var locked = empty.Clone();
            locked.BBINFDHMGII[1] = 1;
            var malformed = empty.Clone();
            malformed.BBINFDHMGII[0] = uint.MaxValue;
            var sfx = empty.Clone();
            sfx.EOHMNCBOALC.Add(11);
            check("unavailable tracks, malformed masks and locked effects leave the existing settings unchanged",
                (await Save(locked)).Retcode != 0 && (await Save(malformed)).Retcode != 0 &&
                (await Save(sfx)).Retcode != 0 && (await Query()).MusicGroup.Single().Equals(preset));
            missions.Data.SetSubMissionStatus(802610423, MissionPhaseEnum.Finish);
            check("server settings accept an enabled effect and round-trip the editor state",
                (await Save(sfx)).Retcode == 0 && (await Query()).MusicGroup.Single().Equals(sfx));

            missions.Data.EnableMissionOverride = false;
            foreach (var level in rules.Levels.Where(level => level.Difficulty <= 2)
                         .OrderBy(level => level.Difficulty).ThenBy(level => level.ID))
            {
                var response = await Start(level.ID);
                var result = await Finish(level.StarScoreList[^1], 3);
                check($"rhythm {level.ID} settles against its own points table",
                    response.Retcode == 0 && result.Retcode == 0 && result.LevelId == level.ID);
            }
            var advanced = await Query();
            check("normal and hard stars open advanced difficulty without unlocking the last editor slot",
                advanced.ShowHint && !advanced.UnlockPhaseList.Contains(4));
            check($"cumulative badges after hard difficulty ({inventory.GetRemovableCount(270003) - initialBadges})",
                inventory.GetRemovableCount(270003) == initialBadges + 54);
            foreach (var id in new[] { 6029238, 4053623 })
                check($"rhythm quest {id} ({GameData.FinishWayData.GetValueOrDefault(id)?.FinishType}, " +
                      $"{quests.GetQuestStatus(id)}, progress {quests.GetQuestProgress(id)})",
                    quests.GetQuestStatus(id) == QuestStatus.QuestFinish);
            foreach (var level in rules.Levels.Where(level => level.Difficulty == 3))
            {
                var response = await Start(level.ID);
                var result = await Finish(level.StarScoreList[0], 1);
                check($"advanced rhythm {level.ID} is playable after the normal milestones",
                    response.Retcode == 0 && result.Retcode == 0);
            }
            var final = await Query();
            check("all-level progress unlocks the hidden editor slot and its available effects",
                final.UnlockPhaseList.Contains(4) && final.UnlockSongList.Contains(4));
            check($"rhythm quest 4053624 ({GameData.FinishWayData.GetValueOrDefault(4053624)?.FinishType}, " +
                  $"{quests.GetQuestStatus(4053624)}, progress {quests.GetQuestProgress(4053624)})",
                quests.GetQuestStatus(4053624) == QuestStatus.QuestFinish);
            check($"advanced levels yield no extra badges ({inventory.GetRemovableCount(270003) - initialBadges})",
                inventory.GetRemovableCount(270003) == initialBadges + 54);
            DatabaseHelper.Instance?.SaveDatabase();
            await using var db = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}");
            await db.OpenAsync();
            var stored = EntityStores.Map[typeof(PlayerMusicRhythmData)].LoadAll(db).OfType<PlayerMusicRhythmData>()
                .Single(data => data.Uid == player.Uid);
            check("SQLite keeps best points, full combo and editor settings across sessions",
                stored.Levels[201] is { Stars: 3, FullCombo: true, BestScore: 1725 } &&
                stored.SelectedSongId == 1 && stored.Settings[1].Effects.SequenceEqual(new uint[] { 11 }));
        }
        finally
        {
            player.Connection = null;
            GameData.MusicRhythmConfig = saved;
            GameData.ActivityConfig = schedule;
            ConfigManager.Config.ServerOption.EnableQuest = enabled;
        }
    }
}
