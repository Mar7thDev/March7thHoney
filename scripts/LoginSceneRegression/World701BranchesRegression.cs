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

// The accounts have already reached the story prerequisites. Each side quest itself starts and finishes
// through the regular game handlers. No quest item or puzzle completion is injected into the save.
internal static partial class World701BranchesRegression
{
    private sealed class Blocked(string issue) : Exception(issue);

    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        var original = GameData.FlyingSaucerConfig;
        var activities = GameData.ActivityConfig;
        try
        {
            GameData.FlyingSaucerConfig = JsonConvert.DeserializeObject<FlyingSaucerConfig>(
                File.ReadAllText(Path.Combine(repository, "Config/Custom/FlyingSaucer.json")))
                ?? throw new InvalidDataException("Missing flying saucer catalog");
            await Scenario(60705, "gravity collection", run => run.Gravity(scratch));
            await Scenario(60706, "fleet board", run => run.Fleet());
            await Scenario(60707, "expedition access", run => run.ExpeditionAccess());
            await Scenario(60708, "expedition exploration", run => run.Expedition(0));
            await Scenario(60709, "expedition fight", run => run.Expedition(1));
            await Scenario(60710, "expedition defection", run => run.Expedition(2));
            await Scenario(60711, "Gugugu encounters", run => run.Gugugu());
            await Scenario(60712, "camp vehicle", run => run.CampVehicle());
            await Scenario(60713, "returning collector", run => run.ReturningCollector());
            await Scenario(60714, "travel rewind", run => run.TravelRewind());
            await Scenario(60715, "Fu Yan help", run => run.FuYan(true));
            await Scenario(60716, "Fu Yan solo", run => run.FuYan(false));
            await Scenario(60717, "mascot rewind", run => run.Mascot());
            await Scenario(60718, "exclusive choices", run => run.ExclusiveChoice());
            await Scenario(60719, "exploration after the main quest", run => run.Exploration());
            await Scenario(60720, "earlier travel ending", run => run.TravelRewind(true));
            await Scenario(60721, "first flower menu", run => run.StartTownInteraction(false));
            await Scenario(60722, "first gift menu", run => run.StartTownInteraction(true));
            await Scenario(60723, "first mascot ending", run => run.Mascot(206500426));
            await Scenario(60724, "second mascot ending", run => run.Mascot(206500440));
            await Scenario(60725, "sound cat puzzles", run => run.SoundCats(false));
            await Scenario(60726, "sound cat battles", run => run.SoundCats(true));
            await Scenario(60727, "sound cat access", run => run.SoundCatAccess());
            GameData.ActivityConfig = JsonConvert.DeserializeObject<ActivityConfig>(
                File.ReadAllText(Path.Combine(repository, "Config/Custom/ActivityConfig.json")))
                ?? throw new InvalidDataException("Missing activity catalog");
            await Scenario(60728, "Changle follow-up", run => run.ChangleFollowup());
        }
        finally
        {
            GameData.FlyingSaucerConfig = original;
            GameData.ActivityConfig = activities;
        }

        async Task Scenario(int uid, string name, Func<Route, Task> play)
        {
            var player = new PlayerInstance(uid);
            try
            {
                await player.InitializeAsync();
                var probe = new ProbeConnection(peer) { Player = player };
                player.Connection = probe;
                var route = new Route(player, probe, check, capture);
                route.Missions.Data.EnableMissionOverride = true;
                await play(route);
            }
            catch (Blocked failure)
            {
                check($"world 701 {name} stopped on {player.Data.FloorId}: {failure.Message}", false);
            }
            finally
            {
                player.Connection = null;
            }
        }
    }

    private sealed partial class Route(PlayerInstance player, ProbeConnection connection, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        public MissionManager Missions { get; } = player.MissionManager ?? throw new Blocked("mission manager unavailable");
        private SceneInstance Scene => player.SceneInstance ?? throw new Blocked("scene not loaded");
        private long Owned(int id) => player.InventoryManager?.GetRemovableCount(id) ?? 0;
        private bool Doing(int sub) => Missions.GetSubMissionStatus(sub) == MissionPhaseEnum.Accept;
        private bool Finished(int sub) => Missions.GetSubMissionStatus(sub) == MissionPhaseEnum.Finish;
        private static void Require(bool condition, string issue)
        {
            if (!condition) throw new Blocked(issue);
        }

        private async Task<T> Request<T>(int id, IMessage request, int reply, MessageParser<T> parser) where T : IMessage<T>
        {
            var handler = HandlerManager.GetHandler(id) ?? throw new Blocked($"handler {id} unavailable");
            var frames = await capture(() => handler.OnHandle(connection, [], request.ToByteArray()));
            Require(frames.Any(packet => packet.Id == reply), $"no response {reply}");
            return parser.ParseFrom(frames.Last(packet => packet.Id == reply).Body);
        }

        private async Task Enter(uint entrance)
        {
            var response = await Request(CmdIds.EnterSceneCsReq, new EnterSceneCsReq { EntryId = entrance },
                CmdIds.EnterSceneScRsp, EnterSceneScRsp.Parser);
            Require(response.Retcode == 0 && Scene.EntryId == entrance, $"entrance {entrance} failed");
        }

        private async Task<SceneMapInfo> Map(uint floor) =>
            (await Request(CmdIds.GetSceneMapInfoCsReq,
                new GetSceneMapInfoCsReq { SceneIdentifiers = { new SceneIdentifier { FloorId = floor } } },
                CmdIds.GetSceneMapInfoScRsp, GetSceneMapInfoScRsp.Parser)).SceneMapInfo.Single();

        private async Task Talk(int sub, params MissionCustomValue[] choices)
        {
            Require(Doing(sub), $"talk {sub} is {Missions.GetSubMissionStatus(sub)}");
            var row = Missions.GetSubMissionInfo(sub) ?? throw new Blocked($"missing sub {sub}");
            Require(row.LevelFloorID == 0 || row.LevelFloorID == Scene.FloorId, $"talk {sub} expects {row.LevelFloorID}");
            await Request(CmdIds.FinishTalkMissionCsReq, new FinishTalkMissionCsReq
            {
                TalkStr = row.ParamStr1, SubMissionId = (uint)sub, CustomValueList = { choices }
            }, CmdIds.FinishTalkMissionScRsp, FinishTalkMissionScRsp.Parser);
            Require(Finished(sub), $"unresolved talk {sub}");
        }

        private EntityProp Prop(int group, int instance) =>
            Scene.GetEntitiesInGroup<EntityProp>(group).FirstOrDefault(row => row.InstId == instance && !row.IsGmSpawned)
            ?? throw new Blocked($"missing prop {group}/{instance}");

        private async Task Press(EntityProp prop, uint interaction)
        {
            var result = await Request(CmdIds.InteractPropCsReq, new InteractPropCsReq
            {
                PropEntityId = (uint)prop.EntityId, InteractId2 = interaction
            }, CmdIds.InteractPropScRsp, InteractPropScRsp.Parser);
            Require(result.Retcode == 0 && result.PropState == (uint)prop.State,
                $"interaction {interaction} on {prop.GroupId}/{prop.InstId} failed");
        }

        private Task<UpdateGroupPropertyScRsp> Set(uint group, string name, int value = 1) =>
            Request(CmdIds.UpdateGroupPropertyCsReq, new UpdateGroupPropertyCsReq
            {
                FloorId = (uint)Scene.FloorId, GroupId = group, PropertyName = name, OLBEPIBLDBD = value
            }, CmdIds.UpdateGroupPropertyScRsp, UpdateGroupPropertyScRsp.Parser);

        private Task<FinishCosumeItemMissionScRsp> Submit(uint itemId, uint amount) =>
            Request(CmdIds.FinishCosumeItemMissionCsReq, new FinishCosumeItemMissionCsReq
            {
                SubMissionId = 401015001,
                ItemList = new ItemList { ItemList_ = { new Item { ItemId = itemId, Num = amount } } }
            }, CmdIds.FinishCosumeItemMissionScRsp, FinishCosumeItemMissionScRsp.Parser);

        private static bool HasActor(SceneMapInfo map, uint group, uint sub) =>
            map.MazeGroupList.Any(item => item.GroupId == group) && map.ClientGroupMissionInfo.SubMissionStatusList
                .Any(item => item.Id == sub && item.Status == MissionStatus.MissionDoing);

        private Task<AcceptMainMissionScRsp> Accept(uint main) =>
            Request(CmdIds.AcceptMainMissionCsReq, new AcceptMainMissionCsReq { MainMissionId = main },
                CmdIds.AcceptMainMissionScRsp, AcceptMainMissionScRsp.Parser);

        private Task<StartRaidScRsp> StartExpedition(bool resume = false) =>
            Request(CmdIds.StartRaidCsReq, new StartRaidCsReq { RaidId = 40606, IsSave = resume ? 1u : 0u },
                CmdIds.StartRaidScRsp, StartRaidScRsp.Parser);

        private Task<LeaveRaidScRsp> LeaveExpedition(bool save = false) =>
            Request(CmdIds.LeaveRaidCsReq, new LeaveRaidCsReq { RaidId = 40606, IsSave = save },
                CmdIds.LeaveRaidScRsp, LeaveRaidScRsp.Parser);

        private Task<RewindSubMissionSettleEndingScRsp> Settle(uint sub) =>
            Request(CmdIds.RewindSubMissionSettleEndingCsReq, new RewindSubMissionSettleEndingCsReq { PEFINJIBOEH = sub },
                CmdIds.RewindSubMissionSettleEndingScRsp, RewindSubMissionSettleEndingScRsp.Parser);

        private Task<RewindSubMissionRestoreCheckpointScRsp> Rewind(uint checkpoint = 206500808) =>
            Request(CmdIds.RewindSubMissionRestoreCheckpointCsReq,
                new RewindSubMissionRestoreCheckpointCsReq { PEFINJIBOEH = checkpoint },
                CmdIds.RewindSubMissionRestoreCheckpointScRsp, RewindSubMissionRestoreCheckpointScRsp.Parser);

        private async Task ResumeRaidOnLogin()
        {
            var raids = player.RaidManager ?? throw new Blocked("raid manager missing");
            await capture(async () => { await raids.OnLogin(); });
        }

        private async Task During(Func<Task> action) => await capture(action);

        private void Verify(string label, bool condition) => check(label, condition);

        public async Task ExpeditionAccess()
        {
            await Enter(1060101);
            check("the expedition raid mission cannot be accepted outside its instance",
                (await Accept(2065009)).Retcode != 0 && !Doing(206500901));
            var premature = await StartExpedition();
            check("the expedition cannot displace the town before its departure objective",
                premature.Retcode != 0 && player.RaidManager?.Data.CurRaidId == 0 && Scene.FloorId == 10601001);
            if (premature.Retcode == 0) await LeaveExpedition();
            Missions.Data.EnableMissionOverride = false;
            var free = await StartExpedition();
            check("with missions disabled the expedition still allows ordinary raid entry",
                free.Retcode == 0 && free.Scene?.SceneInfo?.FloorId == 40606001);
            if (free.Retcode == 0) await LeaveExpedition();
        }

        public async Task Expedition(int route)
        {
            await Enter(1060101);
            var accept = await Accept(2065008);
            Require(accept.Retcode == 0 && Doing(206500801) && Doing(206500815) && Doing(206500816),
                "the manual expedition opener or ending conditions did not start");
            check("the expedition town contact appears on the map after manual acceptance",
                HasActor(await Map(10601001), 252, 206500801));
            Require((await Settle(206500810)).JKCOAIGJMMM != 0 && (await Rewind()).JKCOAIGJMMM != 0,
                "an unseen ending or checkpoint was accessible");
            foreach (var step in new[] { 206500801, 206500802, 206500803, 206500804 }) await Talk(step);
            Require(Doing(206500805), "departure was not armed");
            var raid = await StartExpedition();
            Require(raid.Retcode == 0 && raid.Scene?.SceneInfo?.FloorId == 40606001 && Finished(206500805) &&
                    Doing(206500813) && Doing(206500901), "raid did not start both the expedition and return gate");
            Require(HasActor(await Map(40606001), 152, 206500901), "first expedition group missing from the raid map");
            await Talk(206500901);
            if (route == 0)
            {
                await LeaveExpedition(true);
                Require(Doing(206500813) && !Doing(206500808) && Scene.FloorId == 10601001,
                    "saving the raid announced a completed return");
                var restored = await StartExpedition(true);
                Require(restored.Retcode == 0 && Scene.FloorId == 40606001 && Finished(206500901) &&
                        Doing(206500902) && Doing(206500903), "saving and resuming lost the expedition choices");
            }
            foreach (var step in new[] { 206500902, 206500903, 206500904, 206500905, 206500906 }) await Talk(step);
            await Talk(206500907, new MissionCustomValue
            {
                Index = 1, BGDFHBAANLB = route == 0 ? "" : "LiveOrHero", CustomValue = route == 0 ? 1u : 2u
            });
            if (route == 0)
            {
                Require(Doing(206500908) && !Doing(206500909), "slot 1 did not select the exploration branch");
                await Talk(206500908);
                foreach (var step in new[] { 206500944, 206500933, 206500911 }) await Talk(step);
                Require(!Finished(206500945), "deleting a dialogue shortcut completed the active research route");
                await Talk(206500915);
                Require(Finished(206500945) && Finished(206500942) && !Finished(206500950), "first site count missing");
                await Talk(206500930);
                foreach (var step in new[] { 206500947, 206500934, 206500936 }) await Talk(step);
                Require(Finished(206500948) && Finished(206500950) && !Doing(206500920), "second site count missing");
                await Talk(206500949);
                foreach (var step in new[] { 206500917, 206500935, 206500920, 206500923 }) await Talk(step);
            }
            else
            {
                Require(!Doing(206500908) && Doing(206500909), "hero branch missing");
                await Talk(206500909);
                await Talk(206500916, new MissionCustomValue { Index = 3, CustomValue = (uint)route });
                if (route == 1)
                {
                    Require(Doing(206500918) && !Doing(206500919), "slot 3 did not select fight");
                    foreach (var step in new[] { 206500918, 206500937, 206500941 }) await Talk(step);
                    Require(Finished(206500939), "the optional pair did not count");
                    foreach (var step in new[] { 206500940, 206500921, 206500924 }) await Talk(step);
                }
                else
                {
                    Require(Doing(206500919) && !Doing(206500918), "slot 3 did not select defection");
                    foreach (var step in new[] { 206500919, 206500938, 206500925 }) await Talk(step);
                }
            }
            foreach (var step in new[] { 206500926, 206500927, 206500928, 206500922 }) await Talk(step);
            Require(Doing(206500813) && !Doing(206500808) &&
                    player.RaidManager?.GetRaidStatus(40606) == RaidStatus.Finish, "checkpoint opened before departure");
            await LeaveExpedition();
            Require(Finished(206500813) && Doing(206500808) && Scene.FloorId == 10601001,
                "the finished raid failed to return to the checkpoint");
            var before = Owned(120007);
            await Talk(206500808, new MissionCustomValue { Index = 1, CustomValue = 1 });
            Require(Doing(206500809) && !Doing(206500810), "the past branch did not open");
            await Talk(206500809);
            await Talk(206500811);
            Require(Doing(206500814) && (await Settle(206500810)).JKCOAIGJMMM != 0, "unseen ending available");
            Require((await Rewind()).JKCOAIGJMMM == 0 && Doing(206500808) && !Doing(206500814) &&
                    !Finished(206500811) && !Doing(206500809), "the rewind failed to restore the original choice");
            await Talk(206500808, new MissionCustomValue { Index = 1, BGDFHBAANLB = "Past1OrNow2", CustomValue = 2 });
            Require(Doing(206500810) && !Doing(206500809), "the second pass kept the old choice");
            await Talk(206500810);
            var ending = route == 1 ? 206500811u : 206500810u;
            var chosen = await Settle(ending);
            Require(chosen.JKCOAIGJMMM == 0 && chosen.PEFINJIBOEH == ending && Doing(206500812) &&
                    !Doing(206500814) && Finished(route == 1 ? 206500815 : 206500816),
                "choosing a seen ending did not arm the final contact");
            Require(HasActor(await Map(10601001), 261, 206500812), "final contact absent");
            await Talk(206500812);
            var info = Missions.BuildRewindInfo(2065008);
            check($"expedition route {route} preserves both seen endings and the selected conclusion",
                Missions.GetMainMissionStatus(2065008) == MissionPhaseEnum.Finish &&
                info?.GLKBOFGOKCD == ending && info.LFPKHHMLEAL.Contains(206500811) &&
                info.LFPKHHMLEAL.Contains(206500810) && !Finished(route == 1 ? 206500816 : 206500815));
            check($"expedition route {route} saves the choice associated with the settled ending",
                Missions.GetMainMissionCustomValues(2065008).Any(value =>
                    value.Key == "Past1OrNow2" && value.CustomValue == (route == 1 ? 1u : 2u)));
            check($"expedition route {route} cannot replay settlement or pay twice",
                (await Rewind()).JKCOAIGJMMM != 0 && (await Settle(ending)).JKCOAIGJMMM != 0 &&
                Owned(120007) == before + 200);
        }

        public async Task Gugugu()
        {
            Missions.Data.SetMainMissionStatus(1065000, MissionPhaseEnum.Finish);
            await capture(async () => { await Missions.AcceptMainMissionByCondition(); });
            await Enter(1060101);
            Require(Doing(306000001), "the chapter did not enable Gugugu");
            check("the first Gugugu dialogue receives its active scene objective",
                HasActor(await Map(10601001), 231, 306000001));
            await Talk(306000001);
            var before = Owned(120007);
            var completed = 0;
            foreach (var (entry, terminal, scene, result, area) in new (uint, uint, int, int, uint)[]
                     {
                         (1060101, 231, 306000002, 306000009, 286), (1060101, 288, 306000005, 306000012, 290),
                         (1060101, 289, 306000006, 306000013, 291), (2060101, 143, 306000003, 306000010, 144),
                         (2060101, 145, 306000004, 306000011, 146), (2060201, 216, 306000008, 306000014, 217)
                     })
            {
                if (player.Data.EntryId != entry) await Enter(entry);
                var floor = (uint)Scene.FloorId;
                var map = await Map(floor);
                Require(map.MazeGroupList.Any(group => group.GroupId == terminal), $"Gugugu terminal {terminal} absent");
                check($"terminal {terminal} keeps its first encounter status and menu objective",
                    map.ClientGroupMissionInfo.SubMissionStatusList.Any(sub =>
                        sub.Id == 306000001 && sub.Status == MissionStatus.MissionFinish) &&
                    HasActor(map, terminal, (uint)scene));
                // DialogueMain_Gugugu_* runs a performance on another floor, then reports the talk
                // back to the original terminal. It need not change the server-side player location.
                Require(Doing(scene) && !Doing(result), $"Gugugu {terminal} started with stale progress");
                var report = new FinishTalkMissionCsReq { TalkStr = $"Mission_{scene}", SubMissionId = (uint)scene };
                await Request(CmdIds.FinishTalkMissionCsReq, report, CmdIds.FinishTalkMissionScRsp,
                    FinishTalkMissionScRsp.Parser);
                Require(Finished(scene) && Doing(result) && HasActor(await Map(floor), area, (uint)result),
                    $"Gugugu {terminal} did not expose its area trigger {area}");
                await Talk(result);
                completed++;
                Require(Finished(306000015) && Missions.GetMissionProgress(306000007) == completed + 2,
                    $"wrong area counter after {terminal}");
                await Request(CmdIds.FinishTalkMissionCsReq, report, CmdIds.FinishTalkMissionScRsp,
                    FinishTalkMissionScRsp.Parser);
                Require(Scene.FloorId == floor && !Doing(result), $"repeat at terminal {terminal} reopened its area");
            }
            check("the last Gugugu area completes the chapter collection and pays its configured reward once",
                Missions.GetMainMissionStatus(3060000) == MissionPhaseEnum.Finish && Owned(120007) == before + 360);
        }

        public async Task CampVehicle()
        {
            await Enter(1060101);
            Require((await Accept(5000600)).Retcode == 0 && HasActor(await Map(10601001), 179, 500060001),
                "the broadcast NPC was absent after accepting the mission");
            await Talk(500060008);
            Require(Scene.GetFloorSavedValue("FSV_BroadcastTrailblazerVoice") == 3, "broadcast choice was lost");
            await Request(CmdIds.FinishTalkMissionCsReq, new FinishTalkMissionCsReq
            {
                TalkStr = "Mission_500060009", SubMissionId = 500060009
            }, CmdIds.FinishTalkMissionScRsp, FinishTalkMissionScRsp.Parser);
            check("a second outcome of the same broadcast cannot replace the selected voice",
                !Finished(500060009) && Scene.GetFloorSavedValue("FSV_BroadcastTrailblazerVoice") == 3);
            await Talk(500060001);
            Require(Scene.FloorId == 20609003 && HasActor(await Map(20609003), 17, 500060002),
                "the broadcast did not enter the camp approach");
            await Talk(500060002);
            Require(HasActor(await Map(20609003), 18, 500060003), "the camp interaction is missing");
            await Talk(500060003);
            Require(Doing(500060005) && Scene.GetFloorSavedValue("FSV_CampVehicle") == 1,
                "the camp vehicle was not deployed");
            check("the vehicle graph can resume its performance after the floor is reloaded",
                HasActor(await Map(20609003), 19, 500060005));
            await Talk(500060005);
            Require(Scene.FloorId == 10601001 && HasActor(await Map(10601001), 388, 500060004),
                "the vehicle did not return to town");
            var before = Owned(223);
            await Talk(500060004);
            var town = await Map(10601001);
            check("the broadcast preserves the selected voice and the final floor state",
                Missions.GetMainMissionStatus(5000600) == MissionPhaseEnum.Finish &&
                town.FloorSavedValueMap.GetValueOrDefault("FSV_BroadcastTrailblazerVoice") == 3 &&
                town.FloorSavedValueMap.GetValueOrDefault("FSV_Finish5000600") == 1 &&
                !Finished(500060006) && !Finished(500060007) && !Finished(500060009) && Owned(223) == before + 2);
        }

        public async Task ReturningCollector()
        {
            Missions.Data.EnableMissionOverride = false;
            await Enter(1060101);
            var prop = Prop(401, 300001);
            await Press(prop, 111120);
            await Press(prop, 112131);
            Require(Owned(150105) == 1 && Missions.Data.GetMainMissionStatus(4010149) == MissionPhaseEnum.None,
                "disabled missions unexpectedly consumed or accepted the item");
            Missions.Data.EnableMissionOverride = true;
            await capture(async () => { await Missions.AcceptMainMissionByCondition(); });
            check("existing gravity collection items activate the hidden message without another chest",
                Finished(401014901) && Doing(401014902) && Owned(150105) == 1);
        }

        public async Task Gravity(string scratch)
        {
            foreach (var id in new[] { 1065000, 1065002, 1065003, 1065007, 1065008, 1065009 })
                Missions.Data.SetMainMissionStatus(id, MissionPhaseEnum.Finish);

            await Enter(1060101);
            const int item = 150105;
            Require(Owned(item) == 0 && !Doing(401014902), "the new account already has the puzzle item");
            var count = 0;
            foreach (var (entry, groups) in new (uint, int[])[]
                     {
                         (1060101, [400, 401, 402, 403]), (2060101, [43, 181, 182, 183]),
                         (2060201, [284, 285, 286]), (2060902, [23]), (2060903, [29])
                     })
            {
                if (player.Data.EntryId != entry) await Enter(entry);
                foreach (var group in groups)
                {
                    var prop = Prop(group, group == 43 ? 300004 : 300001);
                    Require(prop.Excel.ID == 106085 && prop.PropInfo.ChestID > 0, $"missing gravity board {group}");
                    if (prop.State == PropStateEnum.Locked) await Press(prop, 1211);
                    Require(prop.State == PropStateEnum.ChestLocked, $"unexpected board state {group}/{prop.State}");
                    await Press(prop, 111120);
                    Require(prop.State == PropStateEnum.ChestClosed && Owned(item) == count,
                        $"the puzzle at group {group} paid before opening");
                    await Press(prop, 112131);
                    count++;
                    Require(prop.State == PropStateEnum.ChestUsed && Owned(item) == count,
                        $"chest {prop.PropInfo.ChestID} did not grant its mission item");
                    await Press(prop, 112131);
                    Require(Owned(item) == count, $"duplicate mission item in group {group}");
                    if (count == 1)
                    {
                        check("the first gravity chest activates the hidden item objective and message performance",
                            Finished(401014901) && Doing(401014902));
                        if (!Doing(401014902)) throw new Blocked("first collection did not trigger section 1511701");
                        var payload = new FPDBFGBJOFD { MGPGDLIJKLM = 1511701 };
                        foreach (var id in new uint[] { 151170101, 151170102, 151170103, 151170105 })
                            payload.DPPAFBAHEFH.Add(new MessageItem { ItemId = id });
                        await Request(CmdIds.FinishPerformSectionIdCsReq,
                            new FinishPerformSectionIdCsReq { HBMLBLAJKKL = payload },
                            CmdIds.FinishPerformSectionIdScRsp, FinishPerformSectionIdScRsp.Parser);
                        check("the message opens the first collection NPC", HasActor(await Map(10601001), 379, 401014903));
                        await Talk(401014903);
                        check("finishing the talk opens the turn-in NPC without accepting a partial stack",
                            HasActor(await Map(10601001), 378, 401015001) &&
                            (await Submit(item, 13)).Retcode == (uint)Retcode.RetItemNotEnough && Owned(item) == 1);
                    }
                }
            }
            await Enter(1060101);
            check("a collected board stays used after visiting other floors",
                Prop(400, 300001).State == PropStateEnum.ChestUsed && Owned(item) == 13);
            var oldCurrency = Owned(120007);
            check("an incorrect amount cannot alter the submission",
                (await Submit(item, 1)).Retcode != 0 && Owned(item) == 13 && Doing(401015001));
            var handover = await Submit(item, 13);
            check("returning the complete collection pays the documented reward only once",
                handover.Retcode == 0 && Owned(item) == 0 && Finished(401015001) &&
                (await Submit(item, 13)).Retcode != 0 && Owned(120007) == oldCurrency + 60);
            DatabaseHelper.Instance?.SaveDatabase();
            await using var db = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}");
            await db.OpenAsync();
            var bag = EntityStores.Map[typeof(InventoryData)].LoadAll(db).OfType<InventoryData>()
                .Single(data => data.Uid == player.Uid);
            check("the gravity item handover and world currency survive the database flush",
                !bag.MaterialItems.Any(row => row.ItemId == item && row.Count > 0) &&
                bag.MaterialItems.SingleOrDefault(row => row.ItemId == 120007)?.Count == oldCurrency + 60);
        }

        public async Task Fleet()
        {
            Missions.Data.SetMainMissionStatus(1065003, MissionPhaseEnum.Finish);
            await capture(async () => { await Missions.AcceptMainMissionByCondition(); });
            check("the fleet puzzle contact appears on the map after the main story gate",
                HasActor(await Map(20602001), 264, 401026801));
            await Enter(2060201);
            await Talk(401026801);
            var button = Prop(14, 300002);
            Require(button.Excel.ID == 106075, "missing board controller");
            check("the first puzzle cannot be bypassed by a fabricated completion group or final-level write",
                (await Set(14, "SGP_SubDone_EasyAll")).Retcode != 0 &&
                (await Set(14, "SGP_SubDone_Adv04")).Retcode != 0 &&
                (await Set(14, "SGP_SubDone_Easy01")).Retcode != 0);
            var batch = await Request(CmdIds.UpdateGroupPropertyCsReq, new UpdateGroupPropertyCsReq
            {
                FloorId = 20602001,
                CDMKBCHLPAB =
                {
                    new LJGEAEKOKEJ { IMNGBHHAKAN = 14, HMELFPDPCFC = "SGP_SubDone_Intro01", OLBEPIBLDBD = 1 },
                    new LJGEAEKOKEJ { IMNGBHHAKAN = 14, HMELFPDPCFC = "SGP_SubUnlock_Final", OLBEPIBLDBD = 1 }
                }
            }, CmdIds.UpdateGroupPropertyScRsp, UpdateGroupPropertyScRsp.Parser);
            check("an invalid board batch leaves the valid introduction untouched",
                batch.Retcode != 0 && Doing(401026802) && Scene.GetGroupProperty(14, "SGP_SubDone_Intro01") == 0);
            var hidden = Prop(14, 300004);
            await Press(hidden, 120120);
            check("a generic reveal interaction cannot open an unearned fleet reward", hidden.State == PropStateEnum.Hidden);
            var intro = await Set(14, "SGP_SubDone_Intro01");
            Require(intro.Retcode == 0 && Finished(401026802), "intro did not acknowledge the board");
            check("only the intro chest opens and the next NPC is reachable",
                Prop(14, 300003).State == PropStateEnum.ChestClosed &&
                Prop(14, 300004).State == PropStateEnum.Hidden && HasActor(await Map(20602001), 267, 401026804));
            if (Prop(14, 300003).State == PropStateEnum.ChestClosed) await Press(Prop(14, 300003), 112131);
            await Talk(401026804);
            Require(Doing(401026806) && Scene.GetFloorSavedValue("FSV_C002SideQuestLiuhe") == 1,
                "the board dialogue did not open the exploration objective");
            var flight = await Request(CmdIds.PEBDNBOFPEJ, new PEBDNBOFPEJ
            {
                IGOOJKMPMDC = new AACNECPEHFH { IMNGBHHAKAN = 83, PBKFNKMGLCB = 110001 }, GBNDACHEEGE = 1057
            }, CmdIds.EnterRaidenGameScRsp, EnterRaidenGameScRsp.Parser);
            var session = flight.CFDIKLBINHK?.JKIHICLOPKM ?? 0;
            Require(session != 0, "the fleet exploration level was inaccessible");
            await Set(83, "LGAuto_110001_7483_BattleFinished");
            await Request(CmdIds.KBAPJIKDAIA, new KBAPJIKDAIA { PHDBGKBIKHM = session },
                CmdIds.LeaveRaidenGameScRsp, LeaveRaidenGameScRsp.Parser);
            Require(Finished(401026806) && Scene.GetFloorSavedValue("FSV_C002SideQuestLiuhe") == 2,
                "the Raiden encounter did not release the return objective");
            await Talk(401026808);
            var before = Owned(120007);
            await Talk(401026809);
            check("finishing the fleet side story grants its configured world currency",
                Missions.GetMainMissionStatus(4010268) == MissionPhaseEnum.Finish && Owned(120007) == before + 60);
            await Set(14, "SGP_SubPermanentUnlocked");
            foreach (var (chapter, total, aggregate, chest) in new[]
                     {
                         ("Easy", 3, "EasyAll", 300007), ("Hard", 4, "HardAll", 300012), ("Adv", 3, "Adv123", 300016)
                     })
            {
                Require(Scene.GetGroupProperty(14, "SGP_SubDone_" + aggregate) == 0,
                    chapter + " was marked complete before play");
                for (var i = 1; i <= total; i++)
                    Require((await Set(14, $"SGP_SubDone_{chapter}{i:00}")).Retcode == 0, chapter + " puzzle rejected");
                Require(Prop(14, chest).State == PropStateEnum.ChestLocked, chapter + " skipped its reveal sequence");
                if (chapter == "Easy")
                {
                    await Enter(1060101);
                    await Enter(2060201);
                    check("reloading during the reward animation repairs the completed fleet chest",
                        Prop(14, chest).State == PropStateEnum.ChestClosed);
                }
                await Set(14, "SGP_SubChestUnlockReq", 0);
                await Set(14, "SGP_SubChestUnlockReq");
                check($"the {chapter} aggregate and its corresponding group chest unlock together",
                    Scene.GetGroupProperty(14, "SGP_SubDone_" + aggregate) == 1 &&
                    Prop(14, chest).State == PropStateEnum.ChestClosed);
            }
            check("the final puzzle becomes available only after all three sets",
                Scene.GetGroupProperty(14, "SGP_SubUnlock_Final") == 1 &&
                Scene.GetGroupProperty(14, "SGP_SubDone_All") == 0 && Prop(14, 300017).State == PropStateEnum.Hidden);
            await Set(14, "SGP_SubDone_Adv04");
            await Set(14, "SGP_SubDone_Intro01");
            check("the last puzzle opens the final reward without rearming the claimed intro chest",
                Scene.GetGroupProperty(14, "SGP_SubDone_All") == 1 && Prop(14, 300017).State == PropStateEnum.ChestClosed &&
                Prop(14, 300003).State == PropStateEnum.ChestUsed);
            await Enter(1060101);
            var map = await Map(20602001);
            check("the fleet board state remains visible on a different floor",
                map.MazeGroupList.SingleOrDefault(group => group.GroupId == 14)?.PropertyMap
                    .GetValueOrDefault("SGP_SubDone_All") == 1);
            await Enter(2060201);
            check("re-entering the fleet preserves the full board and claimed chest",
                Scene.GetGroupProperty(14, "SGP_SubDone_All") == 1 && Prop(14, 300003).State == PropStateEnum.ChestUsed &&
                Prop(14, 300017).State == PropStateEnum.ChestClosed);
        }
    }
}
