using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Generated;
using March7thHoney.Database.Scene;
using March7thHoney.Enums.Mission;
using March7thHoney.Enums.Scene;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Scene.Entity;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;

// Replay the mandatory authored route from 1054804 to the train's gaming star map. The fixture supplies
// only the preceding main mission. After it starts, all objective changes must come from normal handlers.
internal static class World701Regression
{
    private sealed class RouteBlocked(string message) : Exception(message);

    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        var schedule = GameData.ActivityConfig;
        var saucer = GameData.FlyingSaucerConfig;
        var starRoads = GameData.StarRoadsConfig;
        var player = new PlayerInstance(60702);
        var step = "load";
        try
        {
            T Load<T>(string name) where T : class =>
                JsonConvert.DeserializeObject<T>(File.ReadAllText(Path.Combine(repository, "Config/Custom", name + ".json")))
                ?? throw new InvalidDataException("Missing " + name);
            GameData.ActivityConfig = Load<ActivityConfig>("ActivityConfig");
            GameData.FlyingSaucerConfig = Load<FlyingSaucerConfig>("FlyingSaucer");
            GameData.StarRoadsConfig = Load<StarRoadsConfig>("StarRoads");
            await player.InitializeAsync();
            var missions = player.MissionManager ?? throw new InvalidDataException("Missing mission manager");
            var sceneData = player.SceneData ?? throw new InvalidDataException("Missing scene data");
            var connection = new ProbeConnection(peer) { Player = player };
            player.Connection = connection;
            player.Data.Level = 21;
            player.Data.WorldLevel = 0;

            void Require(bool condition, string issue)
            {
                if (!condition)
                    throw new RouteBlocked($"{step}, floor {player.Data.FloorId}: {issue}. Running: " +
                        string.Join(", ", missions.GetRunningSubMissionIdList().Where(id =>
                            id / 100 is 1054804 or >= 1065000 and <= 1065009 || id == 1805020001)));
            }
            Task<List<(ushort Id, byte[] Body)>> Send(int id, IMessage request)
            {
                var handler = HandlerManager.GetHandler(id) ?? throw new RouteBlocked($"missing opcode {id}");
                return capture(() => handler.OnHandle(connection, [], request.ToByteArray()));
            }
            async Task<T> Request<T>(int id, IMessage request, int response, MessageParser<T> parser) where T : IMessage<T>
            {
                var frames = await Send(id, request);
                Require(frames.Any(frame => frame.Id == response), $"missing response {response}");
                return parser.ParseFrom(frames.Last(frame => frame.Id == response).Body);
            }

            async Task<SceneMapInfo> Map(uint floor) =>
                (await Request(CmdIds.GetSceneMapInfoCsReq,
                    new GetSceneMapInfoCsReq { SceneIdentifiers = { new SceneIdentifier { FloorId = floor } } },
                    CmdIds.GetSceneMapInfoScRsp, GetSceneMapInfoScRsp.Parser)).SceneMapInfo.Single();

            async Task Enter(uint entry)
            {
                step = $"enter {entry}";
                var rsp = await Request(CmdIds.EnterSceneCsReq, new EnterSceneCsReq { EntryId = entry },
                    CmdIds.EnterSceneScRsp, EnterSceneScRsp.Parser);
                Require(rsp.Retcode == 0 && player.Data.EntryId == entry &&
                        player.SceneInstance?.FloorId == GameData.MapEntranceData[(int)entry].FloorID,
                    $"could not enter, retcode {rsp.Retcode}");
            }

            void Running(int id)
            {
                step = $"objective {id}";
                Require(missions.GetSubMissionStatus(id) == MissionPhaseEnum.Accept,
                    $"expected an active objective, got {missions.GetSubMissionStatus(id)}");
            }

            void Done(int id) => Require(missions.GetSubMissionStatus(id) == MissionPhaseEnum.Finish,
                $"objective {id} stayed {missions.GetSubMissionStatus(id)}");

            async Task Talk(params int[] sequence)
            {
                foreach (var id in sequence)
                {
                    Running(id);
                    var row = missions.GetSubMissionInfo(id) ?? throw new RouteBlocked($"missing objective {id}");
                    Require(row.FinishType == MissionFinishTypeEnum.Talk && row.ParamStr1.Length > 0,
                        $"expected a talk, got {row.FinishType}");
                    Require(row.LevelFloorID == 0 || player.Data.FloorId == row.LevelFloorID,
                        $"talk expects floor {row.LevelFloorID}");
                    await Request(CmdIds.FinishTalkMissionCsReq,
                        new FinishTalkMissionCsReq { TalkStr = row.ParamStr1, SubMissionId = (uint)id },
                        CmdIds.FinishTalkMissionScRsp, FinishTalkMissionScRsp.Parser);
                    Done(id);
                }
            }

            async Task Property(uint group, string property, int value, int objective)
            {
                Running(objective);
                var result = await Request(CmdIds.UpdateGroupPropertyCsReq, new UpdateGroupPropertyCsReq
                {
                    FloorId = (uint)player.Data.FloorId, GroupId = group, PropertyName = property, OLBEPIBLDBD = value
                }, CmdIds.UpdateGroupPropertyScRsp, UpdateGroupPropertyScRsp.Parser);
                Require(result.Retcode == 0 && result.NewValue == value,
                    $"property {group}/{property} rejected, retcode {result.Retcode}");
                Done(objective);
            }

            async Task Switch(int group, int inst, int objective)
            {
                Running(objective);
                var prop = player.SceneInstance?.GetEntitiesInGroup<EntityProp>(group)
                    .Find(item => item.InstId == inst && !item.IsGmSpawned)
                    ?? throw new RouteBlocked($"missing switch {group}/{inst} at {objective}");
                Require(prop.State == PropStateEnum.Closed, $"switch {group}/{inst} is {prop.State}");
                var result = await Request(CmdIds.InteractPropCsReq, new InteractPropCsReq
                {
                    PropEntityId = (uint)prop.EntityId, InteractId2 = 1010
                }, CmdIds.InteractPropScRsp, InteractPropScRsp.Parser);
                Require(result.Retcode == 0 && result.PropState == (uint)PropStateEnum.Open, "switch did not open");
                Done(objective);
            }

            async Task Jump(int id, uint floor)
            {
                Running(id);
                var scene = player.SceneInstance;
                Require(scene?.FloorId == 10000004, "the train is missing");
                var before = sceneData.TrainWorldFloorId;
                var rejected = await Request(CmdIds.SetTrainWorldIdCsReq,
                    new SetTrainWorldIdCsReq { CFDCEEMIOCO = 301, JKNIJAKICDG = floor },
                    CmdIds.SetTrainWorldIdScRsp, SetTrainWorldIdScRsp.Parser);
                Require(rejected.Retcode != 0 && rejected.JKNIJAKICDG == before &&
                        sceneData.TrainWorldFloorId == before, "wrong-world jump changed the parked train");
                Running(id);
                var landed = await Request(CmdIds.SetTrainWorldIdCsReq,
                    new SetTrainWorldIdCsReq { CFDCEEMIOCO = 701, JKNIJAKICDG = floor },
                    CmdIds.SetTrainWorldIdScRsp, SetTrainWorldIdScRsp.Parser);
                var current = await Request(CmdIds.GetCurSceneInfoCsReq, new GetCurSceneInfoCsReq(),
                    CmdIds.GetCurSceneInfoScRsp, GetCurSceneInfoScRsp.Parser);
                Require(landed is { Retcode: 0, CFDCEEMIOCO: 701 } && landed.JKNIJAKICDG == floor &&
                        current.Scene is { WorldId: 701, FloorId: 10000004 } && current.Scene.OFFFDFKKPIH == floor &&
                        ReferenceEquals(player.SceneInstance, scene), $"star map jump to {floor} was not reflected on the train");
                Done(id);
            }

            async Task Battle(int id, bool loseOnce = false)
            {
                Running(id);
                var row = missions.GetSubMissionInfo(id) ?? throw new RouteBlocked($"missing battle {id}");
                Require(row.FinishType == MissionFinishTypeEnum.StageWin && row.LevelFloorID == player.Data.FloorId,
                    "battle objective is on the wrong floor");
                foreach (var outcome in loseOnce
                             ? new[] { BattleEndStatus.BattleEndLose, BattleEndStatus.BattleEndWin }
                             : new[] { BattleEndStatus.BattleEndWin })
                {
                    var enter = await Request(CmdIds.SceneEnterStageCsReq,
                        new SceneEnterStageCsReq { EventId = (uint)row.ParamInt1 }, CmdIds.SceneEnterStageScRsp,
                        SceneEnterStageScRsp.Parser);
                    var info = enter.BattleInfo ?? throw new RouteBlocked($"no battle data for event {row.ParamInt1}");
                    Require(enter.Retcode == 0 && info.StageId == row.ParamInt1 * 10 + player.Data.WorldLevel &&
                            info.MonsterWaveList.Count > 0 && info.BattleAvatarList.Count > 0,
                        $"wrong stage or empty participants for {row.ParamInt1}");
                    if (outcome == BattleEndStatus.BattleEndLose)
                    {
                        // Another world level shares the same decimal event prefix. A stale report must
                        // neither consume this attempt nor satisfy the current StageWin objective.
                        foreach (var wrong in new[] { (info.BattleId + 1, info.StageId), (info.BattleId, info.StageId + 1) })
                        {
                            var rejected = await Request(CmdIds.PVEBattleResultCsReq, new PVEBattleResultCsReq
                            {
                                BattleId = wrong.Item1, StageId = wrong.Item2, EndStatus = BattleEndStatus.BattleEndWin,
                                Stt = new BattleStatistics()
                            }, CmdIds.PVEBattleResultScRsp, PVEBattleResultScRsp.Parser);
                            Require(rejected.Retcode != 0 && player.BattleInstance?.BattleId == info.BattleId,
                                "a stale result consumed the active story battle");
                            Running(id);
                        }
                    }

                    var settled = await Request(CmdIds.PVEBattleResultCsReq, new PVEBattleResultCsReq
                    {
                        BattleId = id == 106500330 ? 0 : info.BattleId, StageId = id == 106500330 ? 0 : info.StageId,
                        EndStatus = outcome, Stt = new BattleStatistics()
                    }, CmdIds.PVEBattleResultScRsp, PVEBattleResultScRsp.Parser);
                    Require(settled.Retcode == 0 && settled.StageId == info.StageId && settled.EndStatus == outcome,
                        $"invalid settlement for {info.StageId}");
                    if (outcome == BattleEndStatus.BattleEndLose) Running(id);
                }
                Done(id);
            }

            // WorldUnlockConfig exposes an independent progression route. Do not seed any predecessor
            // in this account except the ordinary feature gate from FuncUnlockData (10009).
            var early = new PlayerInstance(60703);
            await early.InitializeAsync();
            var earlyMissions = early.MissionManager ?? throw new InvalidDataException("No early-access mission manager");
            earlyMissions.Data.EnableMissionOverride = true;
            var earlyConnection = new ProbeConnection(peer) { Player = early };
            early.Connection = earlyConnection;
            try
            {
                var handler = HandlerManager.GetHandler(CmdIds.WorldUnlockCsReq);
                check("world unlock is registered for the client's early access button", handler != null);
                if (handler != null)
                {
                    async Task<WorldUnlockScRsp> Unlock(uint world)
                    {
                        var frames = await capture(() => handler.OnHandle(earlyConnection, [],
                            new WorldUnlockCsReq { CFDCEEMIOCO = world }.ToByteArray()));
                        return WorldUnlockScRsp.Parser.ParseFrom(frames.Last(f => f.Id == CmdIds.WorldUnlockScRsp).Body);
                    }
                    check("early access respects the world feature gate before touching story state",
                        (await Unlock(701)).Retcode != 0 &&
                        earlyMissions.GetMainMissionStatus(1065000) == MissionPhaseEnum.None);
                    earlyMissions.Data.SetMainMissionStatus(1011503, MissionPhaseEnum.Finish);
                    var first = await Unlock(701);
                    var again = await Unlock(701);
                    check("early access accepts only the opening mission and repeated clicks never skip the previous world",
                        first is { Retcode: 0, CFDCEEMIOCO: 701 } && again.Retcode == 0 &&
                        earlyMissions.GetSubMissionStatus(106500001) == MissionPhaseEnum.Accept &&
                        earlyMissions.GetMainMissionStatus(1054804) == MissionPhaseEnum.None &&
                        earlyMissions.GetMainMissionStatus(1065002) == MissionPhaseEnum.None &&
                        earlyMissions.GetRunningSubMissionIdList().Count(id => id == 106500001) == 1 &&
                        (await Unlock(uint.MaxValue)).Retcode != 0);
                }
            }
            finally
            {
                early.Connection = null;
            }

            missions.Data.EnableMissionOverride = false;
            var off = await Map(10000004);
            check("world 701 shows the permanent train console with missions off without writing a floor flag",
                off.MazeGroupList.Any(group => group.GroupId == 74) &&
                off.FloorSavedValueMap.GetValueOrDefault("FSV_StarMapPropState") == 1 &&
                off.FloorSavedValueMap.GetValueOrDefault("FSV_StarMapState") == 1 &&
                off.FloorSavedValueMap.GetValueOrDefault("FSV_GamingStarmapEntry") == 1 &&
                sceneData.FloorSavedData.GetValueOrDefault(10000004)?.ContainsKey("FSV_GamingStarmapEntry") != true);
            missions.Data.EnableMissionOverride = true;
            missions.Data.SetMainMissionStatus(1054803, MissionPhaseEnum.Finish);
            await Enter(2058101);
            await capture(async () => { await missions.AcceptMainMissionByCondition(); });
            await Talk(105480401, 105480404, 105480405);
            Running(106500001);
            check("finishing the previous world opens main 1065000 without completing the raid",
                missions.GetMainMissionStatus(1054804) == MissionPhaseEnum.Finish &&
                missions.GetMainMissionStatus(1065001) == MissionPhaseEnum.None);
            await Enter(1000001);
            await Talk(106500001, 106500003, 106500005);
            Running(106500007);
            var trainMap = await Map(10000000);
            check("the raid entrance group is visible from the train",
                trainMap.MazeGroupList.Any(group => group.GroupId == 423));

            var raid = await Request(CmdIds.StartRaidCsReq, new StartRaidCsReq { RaidId = 40601 },
                CmdIds.StartRaidScRsp, StartRaidScRsp.Parser);
            Require(raid.Retcode == 0 && raid.Scene?.SceneInfo?.FloorId == 40601001, "raid did not enter its first floor");
            Done(106500007);
            await Talk(106500101, 106500102, 106500104);
            await Property(6, "FinishRaiden", 1, 106500105);
            var secondEntrance = GameData.MapEntranceData[40601002];
            try
            {
                GameData.MapEntranceData.Remove(40601002);
                await Talk(106500112);
                check("an unavailable second raid floor leaves the transfer objective pending",
                    player.Data.FloorId == 40601001 && missions.GetSubMissionStatus(106500106) == MissionPhaseEnum.Accept);
            }
            finally
            {
                GameData.MapEntranceData[40601002] = secondEntrance;
            }
            await capture(async () => { await missions.HandleFinishType(MissionFinishTypeEnum.EnterRaidScene); });
            Done(106500106);
            Require(player.Data.FloorId == 40601002, "raid transfer did not enter the second floor");
            await Talk(106500113, 106500115);
            Require(player.RaidManager?.GetRaidStatus(40601) == RaidStatus.Finish, "the raid was not settled");
            await capture(async () => { await missions.HandleFinishType(MissionFinishTypeEnum.RaidFinishedAndTransfer); });
            check("a completion check before leaving the raid cannot announce arrival on the train",
                missions.GetSubMissionStatus(106500009) == MissionPhaseEnum.Accept &&
                missions.GetMainMissionStatus(1065002) == MissionPhaseEnum.None);
            await Send(CmdIds.LeaveRaidCsReq, new LeaveRaidCsReq { RaidId = 40601 });
            Done(106500009);
            check("the raid returns to the train before the next star map objective",
                player.Data.FloorId == 10000000 && missions.GetMainMissionStatus(1065000) == MissionPhaseEnum.Finish);

            await Talk(106500201);
            await Enter(1000004);
            await Talk(106500203);
            var starMap = await Map(10000004);
            check("the train star chart is available before the separate gaming console",
                starMap.MazeGroupList.Any(group => group.GroupId == 10) &&
                starMap.MazeGroupList.All(group => group.GroupId != 74) &&
                starMap.FloorSavedValueMap.GetValueOrDefault("FSV_StarMapPropState") == 1);
            foreach (var invalid in new uint[] { 40601001, 20603001, 20601001 })
            {
                var denied = await Request(CmdIds.SetTrainWorldIdCsReq,
                    new SetTrainWorldIdCsReq { CFDCEEMIOCO = 701, JKNIJAKICDG = invalid },
                    CmdIds.SetTrainWorldIdScRsp, SetTrainWorldIdScRsp.Parser);
                check($"the train cannot jump to a raid, transition or locked floor ({invalid})",
                    denied.Retcode != 0 && sceneData.TrainWorldFloorId == 0 &&
                    missions.GetSubMissionStatus(106500218) == MissionPhaseEnum.Accept);
            }
            await Jump(106500218, 10601001);
            await Talk(106500289, 106500206, 106500211, 106500220, 106500274, 106500223, 106500225, 106500228,
                106500232, 106500237, 106500240, 106500241, 106500242);
            Running(106500243);
            await Request(CmdIds.FinishPerformSectionIdCsReq, new FinishPerformSectionIdCsReq
            {
                HBMLBLAJKKL = new FPDBFGBJOFD
                {
                    MGPGDLIJKLM = 1510601,
                    DPPAFBAHEFH = { new MessageItem { ItemId = 151060100 }, new MessageItem { ItemId = 151060103 } }
                }
            }, CmdIds.FinishPerformSectionIdScRsp, FinishPerformSectionIdScRsp.Parser);
            Done(106500243);
            await Talk(106500262, 106500268, 106500281, 106500208, 106500282, 106500284, 106500288);
            check("the message performance and town dialogue return to the star map",
                missions.GetMainMissionStatus(1065002) == MissionPhaseEnum.Finish && player.Data.FloorId == 10000004);

            await Talk(106500301, 106500304);
            await Jump(106500351, 20602001);
            await Talk(106500352);
            await Enter(2060201);
            Done(106500353);
            await Talk(106500306, 106500311, 106500312, 106500316, 106500318, 106500319, 106500336);
            await Property(80, "SGP_PuzzleState", 2, 106500322);
            await Talk(106500323);
            await Battle(106500328, true);
            await Battle(106500330);
            await Talk(106500331);
            await Property(81, "SGP_PuzzleState", 2, 106500326);
            await Talk(106500335);
            await Battle(106500338);
            await Talk(106500343, 106500344, 106500345, 106500349, 106500350);
            check("formation consoles and won story battles lead back to the train",
                missions.GetMainMissionStatus(1065003) == MissionPhaseEnum.Finish && player.Data.FloorId == 10000004);

            await Jump(106500701, 20609005);
            await Talk(106500706);
            await Enter(2060905);
            Done(106500707);
            await Talk(106500717, 106500709, 106500710, 106500711, 106500712, 106500713, 106500716, 106500722);
            await Enter(1000004);
            await Talk(106500723);
            await Jump(106500801, 20601001);
            await Enter(2060101);
            Done(106500824);
            await Talk(106500804);
            await Switch(19, 300004, 106500826);
            await Talk(106500808, 106500809, 106500811);
            await Battle(106500805);
            await Property(41, "RiadenOn", 1, 106500813);
            await Talk(106500814, 106500815);
            await Switch(35, 300002, 106500845);
            await Talk(106500819);
            await Property(5, "UFO_Controlloer", 1, 106500820);
            await Talk(106500823, 106500821);
            await Property(43, "GravityPuzzle", 1, 106500822);
            await Talk(106500829, 106500830, 106500831);
            await Property(32, "Raiden03_On", 1, 106500832);
            await Talk(106500834);
            await Battle(106500835);
            await Talk(106500837, 106500838, 106500839, 106500840, 106500841);
            check("the saucer boarding markers, gravity puzzle and gates lead to the final main",
                missions.GetMainMissionStatus(1065008) == MissionPhaseEnum.Finish && player.Data.FloorId == 10601001);

            await Talk(106500901);
            await Enter(1000003);
            await Talk(106500903, 106500905, 106500908, 106500907, 106500909);
            Running(1805020001);
            await Enter(1000004);
            var guide = await Map(10000004);
            check("the last world 701 main leads to the guide console while the permanent one is still hidden",
                missions.GetMainMissionStatus(1065009) == MissionPhaseEnum.Finish &&
                guide.MazeGroupList.Any(group => group.GroupId == 82) && guide.MazeGroupList.All(group => group.GroupId != 74) &&
                guide.ClientGroupMissionInfo.SubMissionStatusList.Any(sub =>
                    sub.Id == 1805020001 && sub.Status == MissionStatus.MissionDoing));
            await Talk(1805020001);
            var unlocked = await Map(10000004);
            check("the guide opens the permanent gaming star map and retires the introduction prop",
                missions.GetMainMissionStatus(8050200) == MissionPhaseEnum.Finish &&
                unlocked.MazeGroupList.Any(group => group.GroupId == 74) && unlocked.MazeGroupList.All(group => group.GroupId != 82) &&
                unlocked.FloorSavedValueMap.GetValueOrDefault("FSV_GamingStarmapEntry") == 1);
            var panel = await Request(CmdIds.DMCKCLKIIGP, new DMCKCLKIIGP(), CmdIds.GOKKFPGPKDG, GOKKFPGPKDG.Parser);
            var tutorial = await Request(CmdIds.OBNPEOEALHL, new OBNPEOEALHL { KMLMHJHDMCN = 1010 },
                CmdIds.FBIENCBGMEF, FBIENCBGMEF.Parser);
            check("the train entry leads to the playable Cosmos in a Box tutorial",
                panel.LFIEMKOCMLI.Any(row => row.KMLMHJHDMCN == 1010) && tutorial.JKCOAIGJMMM == 0);

            DatabaseHelper.Instance?.SaveDatabase();
            await using var db = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}");
            await db.OpenAsync();
            var disk = EntityStores.Map[typeof(SceneData)].LoadAll(db).OfType<SceneData>()
                .Single(row => row.Uid == player.Uid);
            check("the parked destination and the newly opened gaming console survive a flush",
                disk.TrainWorldId == 701 && disk.TrainWorldFloorId == 20601001 &&
                disk.GetFloorSavedValue(10000004, "FSV_GamingStarmapEntry") == 1);
        }
        catch (RouteBlocked blocked)
        {
            check("world 701 route blocked at " + blocked.Message, false);
        }
        finally
        {
            player.Connection = null;
            GameData.ActivityConfig = schedule;
            GameData.FlyingSaucerConfig = saucer;
            GameData.StarRoadsConfig = starRoads;
        }
    }
}
