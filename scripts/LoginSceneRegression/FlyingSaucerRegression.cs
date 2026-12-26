using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.FlyingSaucer;
using March7thHoney.Database.Generated;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.FlyingSaucer;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Scene.Entity;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using Microsoft.Data.Sqlite;

// OSBETAWin4.8.51 uses world 701's ordinary scene and map requests for the UFO and Raiden entrances.
internal static class FlyingSaucerRegression
{
    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        var configured = GameData.FlyingSaucerConfig;
        var player = new PlayerInstance(60701);
        try
        {
            Directory.CreateDirectory(Path.Combine(scratch, "Custom"));
            File.Copy(Path.Combine(repository, "Config/Custom/FlyingSaucer.json"),
                Path.Combine(scratch, "Custom/FlyingSaucer.json"), overwrite: true);
            var config = ResourceManager.LoadCustomFile<FlyingSaucerConfig>("FlyingSaucer", "FlyingSaucer");
            check("the flying saucer catalog matches the world 701 maps and their minigame chests",
                config is { Levels.Count: 5, Chests.Count: 36 } &&
                config.Levels.All(level => GameData.GetFloorInfo(level.FloorId)?.Groups.ContainsKey(level.GroupId) == true) &&
                config.Chests.All(chest => GameData.MazeChestData.ContainsKey(chest.ChestId)));
            if (config == null) return;
            GameData.FlyingSaucerConfig = config;
            await player.InitializeAsync();
            var manager = player.GetComponent<FlyingSaucerManager>();
            var inventory = player.InventoryManager ?? throw new InvalidOperationException("Missing inventory");
            var missions = player.MissionManager ?? throw new InvalidOperationException("Missing mission manager");
            missions.Data.EnableMissionOverride = false;
            var connection = new ProbeConnection(peer) { Player = player };
            player.Connection = connection;

            Task<List<(ushort Id, byte[] Body)>> Send(int id, IMessage request)
            {
                var handler = HandlerManager.GetHandler(id) ?? throw new InvalidOperationException($"Unhandled {id}");
                return capture(() => handler.OnHandle(connection, [], request.ToByteArray()));
            }
            static T Last<T>(List<(ushort Id, byte[] Body)> frames, int id, MessageParser<T> parser) where T : IMessage<T> =>
                parser.ParseFrom(frames.Last(row => row.Id == id).Body);
            async Task<T> Request<T>(int id, IMessage request, int reply, MessageParser<T> parser) where T : IMessage<T> =>
                Last(await Send(id, request), reply, parser);
            async Task<SceneMapInfo> Map(uint floor) => (await Request(CmdIds.GetSceneMapInfoCsReq,
                new GetSceneMapInfoCsReq { SceneIdentifiers = { new SceneIdentifier { FloorId = floor } } },
                CmdIds.GetSceneMapInfoScRsp, GetSceneMapInfoScRsp.Parser)).SceneMapInfo.Single();
            async Task<FHKACKCAGGA> Global() => (await Request(CmdIds.BLCHMANGNEG, new BLCHMANGNEG(),
                CmdIds.HALGCDDBNEN, HALGCDDBNEN.Parser)).NENIGJMDAME;
            Task<EnterRaidenGameScRsp> Enter(uint groupId, uint instanceId, uint entry) => Request(CmdIds.PEBDNBOFPEJ,
                new PEBDNBOFPEJ
                {
                    IGOOJKMPMDC = new AACNECPEHFH { IMNGBHHAKAN = groupId, PBKFNKMGLCB = instanceId },
                    GBNDACHEEGE = entry
                }, CmdIds.EnterRaidenGameScRsp, EnterRaidenGameScRsp.Parser);
            Task<RaidenGameTransferScRsp> Transfer(ulong id, uint groupId, uint entry) =>
                Request(CmdIds.KMKMFKDNOKB, new KMKMFKDNOKB
                {
                    PHDBGKBIKHM = id, GBNDACHEEGE = entry,
                    IGOOJKMPMDC = new AACNECPEHFH { IMNGBHHAKAN = groupId, PBKFNKMGLCB = 110001 }
                }, CmdIds.RaidenGameTransferScRsp, RaidenGameTransferScRsp.Parser);
            Task<LeaveRaidenGameScRsp> Leave(ulong id, APIIFPFJCDF? exit = null) =>
                Request(CmdIds.KBAPJIKDAIA, new KBAPJIKDAIA { PHDBGKBIKHM = id, AIILCPNGBBN = exit },
                    CmdIds.LeaveRaidenGameScRsp, LeaveRaidenGameScRsp.Parser);
            Task<UpdateRaidenRevivePointScRsp> Checkpoint(ulong id, uint point) =>
                Request(CmdIds.FIAKKOMHMDI, new FIAKKOMHMDI { JKIHICLOPKM = id, GNIDDPLCHGA = point },
                    CmdIds.UpdateRaidenRevivePointScRsp, UpdateRaidenRevivePointScRsp.Parser);
            Task<RaidenReviveScRsp> Revive(ulong id) => Request(CmdIds.FMNFGAAOGJK,
                new FMNFGAAOGJK { JKIHICLOPKM = id }, CmdIds.RaidenReviveScRsp, RaidenReviveScRsp.Parser);
            static LJGEAEKOKEJ Change(uint group, string key, int value) =>
                new() { IMNGBHHAKAN = group, HMELFPDPCFC = key, OLBEPIBLDBD = value };
            Task<List<(ushort Id, byte[] Body)>> Modify(params LJGEAEKOKEJ[] operations)
            {
                var request = new UpdateGroupPropertyCsReq { FloorId = (uint)player.Data.FloorId };
                request.CDMKBCHLPAB.AddRange(operations);
                return Send(CmdIds.UpdateGroupPropertyCsReq, request);
            }
            Task<UnlockRaidenTalentScRsp> Learn(params uint[] ids) => Request(CmdIds.EHJCJJIFIJL,
                new EHJCJJIFIJL { BDGMNPIJDDL = { ids } }, CmdIds.UnlockRaidenTalentScRsp, UnlockRaidenTalentScRsp.Parser);
            Task<ResetRaidenTalentsScRsp> Reset(params uint[] ids) => Request(CmdIds.CDPFLPAKHEJ,
                new CDPFLPAKHEJ { BDGMNPIJDDL = { ids } }, CmdIds.ResetRaidenTalentsScRsp, ResetRaidenTalentsScRsp.Parser);

            var initial = await Global();
            check("the initial saucer response contains the default skin and shooter state",
                initial.NHBMHFEMGKP == 1 && initial.LPCJHKGNMOF.Contains(1u) && initial.GINCJNMBENC != null);
            var town = await player.TryEnterScene(1060101, 0, false);
            var townMap = await Map(10601001);
            check("Goto 25066 leads to the shop NPC and the training stage on the town map",
                town.Success && townMap.MazeGroupList.Any(group => group.GroupId == 276) &&
                townMap.MazeGroupList.Any(group => group.GroupId == 387) &&
                GameData.GetFloorInfo(10601001)?.Groups.GetValueOrDefault(276)?.NPCList.Any(npc =>
                    npc.ID == 400001 && npc.NPCID == 16216 && !npc.IsDelete) == true);
            var training = await Enter(387, 110001, 16);
            check("training entrance selects the declared first checkpoint",
                training.JKCOAIGJMMM == 0 && training.CFDIKLBINHK?.GNIDDPLCHGA == 16);

            var world = await player.TryEnterScene(2060101, 0, false);
            var scene = player.SceneInstance;
            check("the first exploration entrance has an energy tower and a launch pad, with no stale training run",
                world.Success && scene?.GetEntitiesInGroup<EntityProp>(5).Any(prop =>
                    prop.InstId == 300002 && prop.Excel.ID == 106019) == true &&
                scene.GetEntitiesInGroup<EntityProp>(124).Any(prop => prop.Excel.ID == 106043) &&
                manager.Data.Level.SessionId == 0);
            if (scene == null) return;
            var motion = new MotionInfo { Pos = new Vector { X = 101, Y = 202, Z = -303 }, Rot = new Vector { Y = 90 } };
            var board = await Request(CmdIds.IGADHOBAIAN, new IGADHOBAIAN
            {
                IMNGBHHAKAN = 5, IFHDJGEFOFH = 300002, KOGINPDLJHL = 1, LAOOMFFKKPD = motion
            }, CmdIds.OGNNGDFDGMP, OGNNGDFDGMP.Parser);
            check("boarding sends the requested motion and a live session",
                board.JKCOAIGJMMM == 0 && board.CFDIKLBINHK?.JKIHICLOPKM > 0 &&
                board.CFDIKLBINHK.LAOOMFFKKPD.Equals(motion));
            var entered = await Enter(124, 110003, 7);
            var session = entered.CFDIKLBINHK?.JKIHICLOPKM ?? 0;
            check("the exploration session owns its configured group, game and checkpoint",
                session != 0 && entered.CFDIKLBINHK?.GNIDDPLCHGA == 7 &&
                (await Checkpoint(session, 46)).JKCOAIGJMMM == 0);
            check("an invalid checkpoint or stale session leaves the good checkpoint intact",
                (await Checkpoint(session + 1, 7)).JKCOAIGJMMM != 0 &&
                (await Checkpoint(session, 999999)).JKCOAIGJMMM != 0 && manager.Data.Level.RevivePointId == 46);
            check("foreign levels, stale transfers and stale exits cannot replace this session or move the player",
                (await Enter(83, 110001, 1057)).JKCOAIGJMMM != 0 &&
                (await Transfer(session + 1, 83, 1057)).JKCOAIGJMMM != 0 &&
                (await Leave(session + 1, new APIIFPFJCDF { KLDGMNCPKGO = motion })).JKCOAIGJMMM != 0 &&
                manager.Data.Level.SessionId == session && player.Data.Pos?.X != 101);
            var snapshot = (await Request(CmdIds.GetCurSceneInfoCsReq, new GetCurSceneInfoCsReq(),
                CmdIds.GetCurSceneInfoScRsp, GetCurSceneInfoScRsp.Parser)).Scene.FiveDimGameData.EJNDKHAFIFD;
            check("the scene query resumes the saucer and shooter independently",
                snapshot.HMIIFBIAPPB?.JKIHICLOPKM == board.CFDIKLBINHK?.JKIHICLOPKM &&
                snapshot.BHOFCIGOIEK?.JKIHICLOPKM == session && snapshot.BHOFCIGOIEK?.GNIDDPLCHGA == 46);

            const string chestProperty = "LGAuto_110003_478_PropState";
            const string coinProperty = "LGAuto_110003_17_PropState";
            var coin = Change(124, coinProperty, 1);
            var chest = Change(124, chestProperty, 3);
            var beforeCoins = inventory.GetRemovableCount(450002);
            var beforeJade = player.Data.Hcoin;
            var rejected = await Modify(coin, Change(124, chestProperty, 4));
            check("an out-of-range member cancels the full pickup batch before the first change",
                Last(rejected, CmdIds.UpdateGroupPropertyScRsp, UpdateGroupPropertyScRsp.Parser).Retcode != 0 &&
                scene.GetGroupProperty(124, coinProperty) == 0 && inventory.GetRemovableCount(450002) == beforeCoins);
            var points = config.Pickups.Where(row => row.FloorId == 20601001 && row.GroupId == 124 &&
                row.Type == FlyingSaucerPickupType.TalentPoint).Take(3).Select(row => Change(124, row.Property, row.Value));
            var changes = new[]
            {
                chest, coin, Change(124, "LGAuto_110003_267_PropState", 1), Change(124, "LGAuto_110003_143_PropState", 1)
            }.Concat(points).ToArray();
            var granted = await Modify(changes);
            var response = Last(granted, CmdIds.UpdateGroupPropertyScRsp, UpdateGroupPropertyScRsp.Parser);
            var data = await Global();
            check("the property reply preserves order and precedes the single chest payout",
                response.Retcode == 0 && response.HFOLEJLDEAK.Select(item => item.HMELFPDPCFC)
                    .SequenceEqual(changes.Select(change => change.HMELFPDPCFC)) &&
                granted.FindIndex(row => row.Id == CmdIds.OpenChestScNotify) >
                granted.FindIndex(row => row.Id == CmdIds.UpdateGroupPropertyScRsp) &&
                player.Data.Hcoin > beforeJade && inventory.GetRemovableCount(450002) == beforeCoins + 1);
            check("the batch grants the skill, heart fragment and talent points",
                data.GINCJNMBENC.HILIDBEAMNM.Contains(105u) && data.GINCJNMBENC.DCCPHDHHHHG == 1 &&
                data.GINCJNMBENC.MLBKDEPLJGB == 3);
            var awarded = player.Data.Hcoin;
            var replay = await Modify(changes);
            check("a repeated batch gives neither a second chest nor duplicate pickups",
                player.Data.Hcoin == awarded && inventory.GetRemovableCount(450002) == beforeCoins + 1 &&
                replay.All(row => row.Id != CmdIds.OpenChestScNotify) && (await Global()).Equals(data));
            check("a stale revival cannot spend a coin, and the client's sessionless request can spend one",
                (await Revive(session + 1)).JKCOAIGJMMM != 0 && inventory.GetRemovableCount(450002) == beforeCoins + 1 &&
                (await Revive(0)).JKCOAIGJMMM == 0 && inventory.GetRemovableCount(450002) == beforeCoins);
            check("a failed talent batch preserves the point balance and a valid chain unlocks",
                (await Learn(2001, 2003)).JKCOAIGJMMM != 0 && manager.Data.TalentPoints == 3 &&
                (await Learn(2001, 2002)).JKCOAIGJMMM == 0 && manager.Data.TalentPoints == 1);
            check("an incomplete refund cannot strand dependants and a complete refund pays once",
                (await Reset(2001)).JKCOAIGJMMM != 0 && manager.Data.TalentPoints == 1 &&
                (await Reset(2002, 2001)).JKCOAIGJMMM == 0 && (await Reset(2002, 2001)).JKCOAIGJMMM == 0 &&
                manager.Data.TalentPoints == 3 && manager.Data.SkillIds.Contains(105));

            async Task CheckMap(string scope)
            {
                var map = await Map(20601001);
                var game = map.ChestList.FirstOrDefault(row => (int)row.ChestType == 105);
                var group = map.MazeGroupList.FirstOrDefault(row => row.GroupId == 124);
                check(scope + " shows the Raiden chest bucket, opened id and saved group properties",
                    game is { OpenedNum: 1, ExistNum: 15 } && map.OpenedChestIdList.Count(id => id == 20601641) == 1 &&
                    group?.PropertyMap.TryGetValue(chestProperty, out var value) == true && value == 3);
            }
            await CheckMap("the current floor");
            var exit = await Leave(session, new APIIFPFJCDF { KLDGMNCPKGO = motion });
            check("valid exit preserves the landing position and clears only the completed level",
                exit.JKCOAIGJMMM == 0 && player.Data.Pos?.X == 101 && manager.Data.Level.SessionId == 0 &&
                manager.Data.Saucer.SessionId == board.CFDIKLBINHK?.JKIHICLOPKM);

            missions.Data.EnableMissionOverride = true;
            missions.Data.SetMainMissionStatus(1065008, MissionPhaseEnum.Accept);
            missions.Data.SetSubMissionStatus(106500820, MissionPhaseEnum.Accept);
            await Modify(Change(5, "UFO_Controlloer", 1));
            check("the tower property drives the boarding story gate through its real saved value",
                scene.GetFloorSavedValue("FSV_Raiden02_On") == 1 &&
                missions.GetSubMissionStatus(106500820) == MissionPhaseEnum.Finish);
            missions.Data.EnableMissionOverride = false;
            var center = await player.TryEnterScene(2060201, 0, false);
            check("moving to the fleet drops the previous saucer run", center.Success && manager.Data.Saucer.SessionId == 0);
            await CheckMap("the remote floor");
            var mainStage = await Enter(83, 110001, 1057);
            var old = mainStage.CFDIKLBINHK?.JKIHICLOPKM ?? 0;
            var moved = await Transfer(old, 166, 13);
            check("a valid level transfer changes session, a replay cannot displace the new one",
                old > 0 && moved.JKCOAIGJMMM == 0 && moved.PHDBGKBIKHM == old &&
                moved.CFDIKLBINHK?.JKIHICLOPKM != old && moved.CFDIKLBINHK?.GNIDDPLCHGA == 13 &&
                (await Transfer(old, 83, 1057)).JKCOAIGJMMM != 0 &&
                manager.Data.Level.SessionId == moved.CFDIKLBINHK?.JKIHICLOPKM);

            await inventory.AddItem(450001, 8000, false);
            var currency = inventory.GetRemovableCount(450001);
            Task<BuyGoodsScRsp> Purchase(uint count) => Request(CmdIds.BuyGoodsCsReq,
                new BuyGoodsCsReq { ShopId = 379, GoodsId = 379002, GoodsNum = count, ItemId = 451001 },
                CmdIds.BuyGoodsScRsp, BuyGoodsScRsp.Parser);
            check("a skin purchase rejects bulk requests and charges the table price only once",
                (await Purchase(2)).Retcode != 0 && inventory.GetRemovableCount(450001) == currency &&
                (await Purchase(1)).Retcode == 0 && (await Purchase(1)).Retcode != 0 &&
                inventory.GetRemovableCount(450001) == currency - 4000 && inventory.GetRemovableCount(451001) == 1);
            var shops = await Request(CmdIds.GetShopListCsReq, new GetShopListCsReq { ShopType = 93 },
                CmdIds.GetShopListScRsp, GetShopListScRsp.Parser);
            var skin = await Request(CmdIds.OEOOHKEFALK, new OEOOHKEFALK { NHBMHFEMGKP = 2 },
                CmdIds.FPMMMMGBFIB, FPMMMMGBFIB.Parser);
            check("the store and the saucer reflect the owned appearance",
                shops.ShopList.SelectMany(shop => shop.GoodsList).Any(goods => goods.GoodsId == 379002 && goods.BuyTimes == 1) &&
                skin.JKCOAIGJMMM == 0 && skin.NENIGJMDAME.NHBMHFEMGKP == 2 && skin.NENIGJMDAME.LPCJHKGNMOF.Contains(2u));

            DatabaseHelper.Instance?.SaveDatabase();
            await using var db = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}");
            await db.OpenAsync();
            var saved = EntityStores.Map[typeof(PlayerFlyingSaucerData)].LoadAll(db).OfType<PlayerFlyingSaucerData>()
                .Single(data => data.Uid == player.Uid);
            check("the saved run and exploration ledger agree with the current scene",
                saved.Level.FloorId == 20602001 && saved.Level.SessionId == manager.Data.Level.SessionId &&
                saved.Level.GroupId == 166 && saved.OpenedChestIds.SequenceEqual(new[] { 20601641 }) &&
                saved.CollectedRevivalCoins.Count == 1 && saved.SkinId == 2);
        }
        finally
        {
            player.Connection = null;
            GameData.FlyingSaucerConfig = configured;
        }
    }
}
