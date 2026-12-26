using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Generated;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Mission;
using March7thHoney.Enums.Scene;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Scene;
using March7thHoney.GameServer.Game.Scene.Entity;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;

// Isolate the sections between Aether Spirit duels. Each fixture starts with the indicated objective
// accepted. The tests exercise the scene and packet handlers without claiming any duel was won.
internal static class AetherGymRegression
{
    internal sealed class Blocked(string issue) : Exception(issue);

    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        var schedule = GameData.ActivityConfig;
        var rules = GameData.AetherDivide;
        try
        {
            T Load<T>(string name) where T : class =>
                JsonConvert.DeserializeObject<T>(File.ReadAllText(Path.Combine(repository, "Config/Custom", name + ".json")))
                ?? throw new InvalidDataException("Missing " + name);
            GameData.ActivityConfig = Load<ActivityConfig>("ActivityConfig");
            GameData.AetherDivide = Load<AetherDivideConfig>("AetherDivide");
            await Case(60740, 2013601, 801410109, test => test.Introduction());
            await Case(60741, 43103001, 801410205, test => test.FirstGate());
            await Case(60742, 43103001, 801410208, test => test.Stoves(scratch));
            await Case(60743, 43103001, 801410228, test => test.Badge());
            await Case(60744, 1010105, 801410301, test => test.Clouds());
            await Case(60745, 1020101, 801410401, test => test.Handovers());
            await Case(60746, 1010101, 801410501, test => test.Mines());
            await Case(60747, 1010101, 801410601, test => test.Arena());
            await Case(60748, 2013401, 801410654, test => test.Finale());
        }
        finally
        {
            GameData.ActivityConfig = schedule;
            GameData.AetherDivide = rules;
        }

        async Task Case(int uid, int entrance, int start, Func<Gym, Task> run)
        {
            var player = new PlayerInstance(uid);
            try
            {
                await player.InitializeAsync();
                var connection = new ProbeConnection(peer) { Player = player };
                player.Connection = connection;
                var test = new Gym(player, connection, check, capture);
                player.Data.Level = 21;
                test.Missions.Data.EnableMissionOverride = true;
                test.Missions.Data.SetMainMissionStatus(2010203, MissionPhaseEnum.Finish);
                for (var previous = 8014101; previous < start / 100; previous++)
                    test.Missions.Data.SetMainMissionStatus(previous, MissionPhaseEnum.Finish);
                test.Missions.Data.SetMainMissionStatus(start / 100, MissionPhaseEnum.Accept);
                await test.Enter(entrance);
                await capture(async () => { await test.Missions.AcceptSubMission(start); });
                await run(test);
            }
            catch (Blocked ex)
            {
                check($"Aether gym from {start} stopped on {player.Data.FloorId}: {ex.Message}", false);
            }
            finally
            {
                player.Connection = null;
            }
        }
    }

    internal sealed class Gym(PlayerInstance player, ProbeConnection connection, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        public MissionManager Missions { get; } = player.MissionManager ?? throw new Blocked("no mission manager");
        private SceneInstance Scene => player.SceneInstance ?? throw new Blocked("no scene");
        private long Count(int item) => player.InventoryManager?.GetRemovableCount(item) ?? 0;
        private bool Done(int id) => Missions.GetSubMissionStatus(id) == MissionPhaseEnum.Finish;
        private bool Active(int id) => Missions.GetSubMissionStatus(id) == MissionPhaseEnum.Accept;
        private static void Require(bool ok, string message)
        {
            if (!ok) throw new Blocked(message);
        }

        private async Task<T> Request<T>(int id, IMessage message, int answer, MessageParser<T> parser) where T : IMessage<T>
        {
            var handler = HandlerManager.GetHandler(id) ?? throw new Blocked($"missing handler {id}");
            var frames = await capture(() => handler.OnHandle(connection, [], message.ToByteArray()));
            Require(frames.Any(frame => frame.Id == answer), $"no reply {answer}");
            return parser.ParseFrom(frames.Last(frame => frame.Id == answer).Body);
        }

        public async Task Enter(int entry)
        {
            var response = await Request(CmdIds.EnterSceneCsReq, new EnterSceneCsReq { EntryId = (uint)entry },
                CmdIds.EnterSceneScRsp, EnterSceneScRsp.Parser);
            Require(response.Retcode == 0 && Scene.EntryId == entry && player.Data.EntryId == entry,
                $"could not enter {entry}, retcode {response.Retcode}");
        }

        private async Task<SceneMapInfo> Map(uint floor) =>
            (await Request(CmdIds.GetSceneMapInfoCsReq,
                new GetSceneMapInfoCsReq { SceneIdentifiers = { new SceneIdentifier { FloorId = floor } } },
                CmdIds.GetSceneMapInfoScRsp, GetSceneMapInfoScRsp.Parser)).SceneMapInfo.Single();

        private async Task<bool> Visible(uint floor, uint group, uint sub)
        {
            var map = await Map(floor);
            return map.MazeGroupList.Any(row => row.GroupId == group) &&
                   map.ClientGroupMissionInfo.SubMissionStatusList.Any(row =>
                       row.Id == sub && row.Status == MissionStatus.MissionDoing);
        }

        private async Task Talk(params int[] ids)
        {
            foreach (var id in ids)
            {
                var step = Missions.GetSubMissionInfo(id) ?? throw new Blocked($"missing objective {id}");
                Require(Active(id) && step.FinishType == MissionFinishTypeEnum.Talk && step.LevelFloorID == Scene.FloorId,
                    $"talk {id} unavailable ({Missions.GetSubMissionStatus(id)}, expected floor {step.LevelFloorID})");
                await Request(CmdIds.FinishTalkMissionCsReq,
                    new FinishTalkMissionCsReq { TalkStr = step.ParamStr1, SubMissionId = (uint)id },
                    CmdIds.FinishTalkMissionScRsp, FinishTalkMissionScRsp.Parser);
                Require(Done(id), $"talk {id} did not advance");
            }
        }

        private EntityProp Prop(int group, int inst) =>
            Scene.GetEntitiesInGroup<EntityProp>(group).FirstOrDefault(x => x.InstId == inst && !x.IsGmSpawned)
            ?? throw new Blocked($"missing {group}/{inst}");

        private bool Open(int group, int inst) => Prop(group, inst).State == PropStateEnum.Open;

        private async Task Press(int group, int inst, uint interaction = 1010)
        {
            var prop = Prop(group, inst);
            var reply = await Request(CmdIds.InteractPropCsReq, new InteractPropCsReq
            {
                PropEntityId = (uint)prop.EntityId, InteractId2 = interaction
            }, CmdIds.InteractPropScRsp, InteractPropScRsp.Parser);
            Require(reply.PropState == (uint)prop.State, $"interaction {interaction} on {group}/{inst} desynchronized");
        }

        private Task<FinishCosumeItemMissionScRsp> Submit(uint id) =>
            Request(CmdIds.FinishCosumeItemMissionCsReq, new FinishCosumeItemMissionCsReq
            {
                SubMissionId = id, ItemList = new ItemList()
            }, CmdIds.FinishCosumeItemMissionScRsp, FinishCosumeItemMissionScRsp.Parser);

        public async Task Introduction()
        {
            await Talk(801410109);
            Require(Count(140286) == 1, "the introduction did not grant the mission item");
            await Talk(801410110, 801410111);
            check("the Aether introduction lists the mission item without issuing a second copy at settlement",
                Missions.GetMainMissionStatus(8014101) == MissionPhaseEnum.Finish && Count(140286) == 1);
        }

        public async Task FirstGate()
        {
            check("the corridor introduction restores the guide NPC and its map objective",
                await Visible(43103001, 13, 801410205));
            await Talk(801410205);
            check("the corridor opens the door whose only controller is a static barrier",
                Done(801410230) && Active(801410208) && Open(4, 300006));
            await Enter(2013601);
            await Enter(43103001);
            check("the first corridor gate stays open on return", Open(4, 300006) && Active(801410208));
        }

        public async Task Stoves(string scratch)
        {
            await Press(6, 300020, 3019);
            check("a stove without fuel remains unlit", !Open(6, 300020) && Count(149959) == 0);
            await Talk(801410208);
            Require(Count(149959) == 1, "missing first fuel");
            await Press(6, 300020, 3019);
            await Press(6, 300020, 3019);
            check("the first lit stove spends its one fuel only once", Open(6, 300020) && Count(149959) == 0);
            await Press(6, 300021);
            check("the first pair of linked stoves opens the corridor door", Open(4, 300010));
            await Talk(801410209);
            await Press(6, 300009);
            check("a generic open request cannot skip a paid ignition", !Open(6, 300009) && Count(149959) == 3);
            await Press(6, 300009, 3019);
            await Press(6, 300006);
            await Press(5, 300001);
            await Talk(801410217);
            await Enter(2013601);
            await Enter(43103001);
            check("returning to the stoves restores partial progress and the remaining fuel",
                Open(6, 300009) && Open(6, 300006) && !Open(4, 300008) && Done(801410217) && Count(149959) == 2);
            await Press(6, 300011, 3019);
            await Press(6, 300023);
            await Press(5, 300002);
            await Talk(801410212);
            check("the second pair opens its own door and the path to the bridge",
                Open(4, 300008) && Done(801410221) && Done(801410211) && Active(801410203));
            await Talk(801410203);
            await Press(6, 300003, 3019);
            await Press(6, 300001);
            await Talk(801410223);
            check("the last stove and its dialogue release the exit and duel approach",
                Count(149959) == 0 && Done(801410218) && Active(801410227) && Open(4, 300012));
            DatabaseHelper.Instance?.SaveDatabase();
            await using var db = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}");
            await db.OpenAsync();
            var bag = EntityStores.Map[typeof(InventoryData)].LoadAll(db).OfType<InventoryData>()
                .Single(data => data.Uid == player.Uid);
            check("the consumed stove items stay spent in SQLite", !bag.MaterialItems.Any(x =>
                x.ItemId == 149959 && x.Count > 0));
        }

        public async Task Badge()
        {
            await Press(4, 300005, 3020);
            check("the badge gate cannot be opened before obtaining the badge", !Open(4, 300005) && !Open(4, 300004));
            var messages = player.MessageManager ?? throw new Blocked("message manager unavailable");
            await capture(async () => { await messages.AddMessageSection(1217900); });
            var section = GameData.MessageSectionConfigData[1217900];
            var payload = new FPDBFGBJOFD { MGPGDLIJKLM = 1217900 };
            var id = section.StartMessageItemIDList.First();
            var seen = new HashSet<int>();
            while (id != 0 && seen.Add(id))
            {
                payload.DPPAFBAHEFH.Add(new MessageItem { ItemId = (uint)id });
                id = GameData.MessageItemConfigData[id].NextItemIDList.FirstOrDefault();
            }
            await Request(CmdIds.FinishPerformSectionIdCsReq,
                new FinishPerformSectionIdCsReq { HBMLBLAJKKL = payload },
                CmdIds.FinishPerformSectionIdScRsp, FinishPerformSectionIdScRsp.Parser);
            Require(Done(801410228) && Count(250401) == 1, "missing first badge");
            await Press(4, 300005, 3020);
            check("the badge is checked without being consumed and the matching door opens",
                Count(250401) == 1 && Open(4, 300005) && Open(4, 300004) && Done(801410207) && Active(801410210));
        }

        public async Task Clouds()
        {
            await Talk(801410301);
            await Enter(1020101);
            await Talk(801410302);
            check("Cloudford displays the active second gym introduction from the previous map",
                await Visible(43103002, 21, 801410304));
            await Enter(43103002);
            await Talk(801410304, 801410305, 801410306);
            await Press(17, 300001);
            check("matching the first cloud pattern opens the correct gate", Done(801410307) && Open(7, 300001));
            await Talk(801410308, 801410318);
            await Enter(2013601);
            await Enter(43103002);
            Require(Open(17, 300001), "the first cloud pattern was lost");
            await Press(17, 300005);
            await Press(17, 300002);
            check("the second cloud pattern opens the second door independently",
                Done(801410313) && Done(801410310) && Open(7, 300002) && Active(801410319));
            await Talk(801410319);
            await Press(17, 300004);
            await Talk(801410321);
            check("the cloud route stops at the second gym duel", Active(801410314) && !Done(801410314));
        }

        public async Task Handovers()
        {
            await Talk(801410401);
            await Enter(2000301);
            await Talk(801410402);
            await Enter(43103003);
            await Talk(801410404, 801410405);
            Require(Count(140282) == 1, "first held item missing");
            check("the active handheld-object group is visible before collection",
                await Visible(43103003, 24, 801410406));
            await Enter(2013601);
            await Enter(43103003);
            Require(Active(801410406) && Count(140282) == 1, "return discarded the held item");
            await Talk(801410406);
            Require(Count(140282) == 0 && Count(140287) == 1, "the first handover did not exchange the held item");
            await Enter(2013601);
            check("the third gym cannot take items while the player is outside it",
                (await Submit(801410407)).Retcode != 0 && Count(140287) == 1 && Active(801410407));
            await Enter(43103003);
            if (Active(801410407)) await Submit(801410407);
            Require(Done(801410407) && Count(140287) == 0, "the first submission failed");
            await Talk(801410409);
            foreach (var (step, group, old, item) in new[]
                     {
                         (801410410, 25u, 140283, 140288), (801410412, 26u, 140284, 140289),
                         (801410414, 27u, 140285, 140290)
                     })
            {
                Require(Count(old) == 1 && await Visible(43103003, group, (uint)step),
                    $"missing held object or group at {step}");
                await Talk(step);
                Require(Count(old) == 0 && Count(item) == 1, $"wrong exchange at {step}");
            }
            Require(Active(801410415) && Done(801410408), "the three-item handover did not open");
            var receipt = await Submit(801410415);
            check("the last handover consumes one of each item and arms the duel exactly once",
                receipt.Retcode == 0 && Count(140288) == 0 && Count(140289) == 0 && Count(140290) == 0 &&
                Active(801410416) && (await Submit(801410415)).Retcode != 0);
        }

        public async Task Mines()
        {
            await Talk(801410501);
            await Enter(1010201);
            await Talk(801410502);
            await Enter(43103004);
            await Talk(801410504, 801410505, 801410506);
            foreach (var (group, start, marker, finish) in new[]
                     {
                         (10, 801410507, 300005, 300006), (11, 801410510, 300005, 300006),
                         (20, 801410512, 300007, 300008), (15, 801410514, 300004, 300005)
                     })
            {
                if (group == 15) await Talk(801410521);
                await Talk(start);
                Require(Active(start + 1), $"the mine controller {group} never activated");
                await Press(group, marker);
                await Press(group, marker, 1100);
                Require(!Done(start + 1), $"a waypoint alone solved controller {group}");
                await Press(group, finish);
                Require(Done(start + 1), $"the finish switch did not solve controller {group}");
                if (group == 11)
                {
                    await Enter(2013601);
                    await Enter(43103004);
                    check("the saved mine controllers stay solved after returning",
                        Open(10, 300006) && Open(11, 300006) && Missions.GetMissionProgress(801410509) == 1);
                }
            }
            await Talk(801410516, 801410517, 801410518);
            check("the minecart conversation finishes the collection before the last duel",
                Done(801410509) && Active(801410519) && !Done(801410519));
        }

        public async Task Arena()
        {
            await Talk(801410601);
            var map = await Map(20136001);
            check("the arena crowd and sound are ready before entry",
                map.FloorSavedValueMap.GetValueOrDefault("CrowdPlane") == 1 &&
                map.FloorSavedValueMap.GetValueOrDefault("EnvSound") == 1);
            await Enter(2013601);
            await Talk(801410603, 801410604);
            check("the first tournament talk locks the exit and waits for duel 108",
                Scene.GetFloorSavedValue("ExitStop") == 1 && Active(801410611));
        }

        public async Task Finale()
        {
            await Talk(801410654);
            await Enter(2013601);
            await Talk(801410655);
            check("the championship finale updates the arena and the remote reward locations",
                Missions.GetMainMissionStatus(8014106) == MissionPhaseEnum.Finish &&
                Scene.GetFloorSavedValue("CrowdPlane") == 2 && Scene.GetFloorSavedValue("EnvSound") == 0 &&
                (await Map(20003001)).FloorSavedValueMap.GetValueOrDefault("pumanPlan1") == 1 &&
                (await Map(10000002)).FloorSavedValueMap.GetValueOrDefault("pumanPlan") == 1 &&
                (await Map(10202004)).FloorSavedValueMap.GetValueOrDefault("GNFloarding") == 1 &&
                (await Map(20134001)).FloorSavedValueMap.GetValueOrDefault("BookGet14") == 1);
        }
    }
}
