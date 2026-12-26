using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Generated;
using March7thHoney.Database.SpaceZoo;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.SpaceZoo;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using March7thHoney.Util;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;

internal static class SpaceZooRegression
{
    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        var old = GameData.SpaceZooConfig;
        var schedule = GameData.ActivityConfig;
        var enabled = ConfigManager.Config.ServerOption.EnableQuest;
        var player = new PlayerInstance(60847);
        await player.InitializeAsync();
        var link = new ProbeConnection(peer) { Player = player };
        var missions = player.MissionManager ?? throw new InvalidOperationException("Missing missions.");
        var zoo = player.GetComponent<SpaceZooManager>();
        var bag = player.InventoryManager ?? throw new InvalidOperationException("Missing inventory.");
        Task<List<(ushort Id, byte[] Body)>> Frames(int cmd, IMessage request)
        {
            var handler = HandlerManager.GetHandler(cmd) ?? throw new InvalidOperationException($"Missing {cmd}.");
            return capture(() => handler.OnHandle(link, [], request.ToByteArray()));
        }
        async Task<T> Send<T>(int cmd, IMessage request, int response, MessageParser<T> parser) where T : IMessage<T> =>
            parser.ParseFrom((await Frames(cmd, request)).Single(f => f.Id == response).Body);

        Task<SpaceZooDataScRsp> Query() => Send(CmdIds.SpaceZooDataCsReq, new SpaceZooDataCsReq(),
            CmdIds.SpaceZooDataScRsp, SpaceZooDataScRsp.Parser);
        Task<SpaceZooBornScRsp> Breed(uint a, uint b) => Send(CmdIds.SpaceZooBornCsReq,
            new SpaceZooBornCsReq { MOAOBPPHLDC = { a, b } }, CmdIds.SpaceZooBornScRsp, SpaceZooBornScRsp.Parser);
        Task<SpaceZooMutateScRsp> Mutate(uint id, uint item) => Send(CmdIds.SpaceZooMutateCsReq,
            new SpaceZooMutateCsReq { ONIAFLNBNPN = id, ItemId = item }, CmdIds.SpaceZooMutateScRsp, SpaceZooMutateScRsp.Parser);
        Task<SpaceZooExchangeItemScRsp> Buy(uint item) => Send(CmdIds.SpaceZooExchangeItemCsReq,
            new SpaceZooExchangeItemCsReq { ItemId = item }, CmdIds.SpaceZooExchangeItemScRsp, SpaceZooExchangeItemScRsp.Parser);
        Task<SpaceZooOpCatteryScRsp> Place(uint a, uint b, uint op = 1) => Send(CmdIds.SpaceZooOpCatteryCsReq,
            new SpaceZooOpCatteryCsReq { OpType = op, FEPDLPHPHGI = a, OCKGDJCGKLH = b },
            CmdIds.SpaceZooOpCatteryScRsp, SpaceZooOpCatteryScRsp.Parser);
        Task<SpaceZooDeleteCatScRsp> Delete(params uint[] ids) => Send(CmdIds.SpaceZooDeleteCatCsReq,
            new SpaceZooDeleteCatCsReq { GBIEAFKKAPI = { ids } }, CmdIds.SpaceZooDeleteCatScRsp, SpaceZooDeleteCatScRsp.Parser);
        Task<TakeQuestRewardScRsp> Claim(uint id) => Send(CmdIds.TakeQuestRewardCsReq,
            new EMHALMBFHKG { ODJIJFJCHHB = { id } }, CmdIds.TakeQuestRewardScRsp, TakeQuestRewardScRsp.Parser);
        bool Running(int id) => missions.GetSubMissionStatus(id) == MissionPhaseEnum.Accept;
        uint Parent(uint template) => zoo.Collection.Cats.Single(cat => cat.Template == template).Id;
        async Task Talk(int id)
        {
            if (!Running(id)) throw new InvalidOperationException($"Missing talk {id}.");
            await Frames(CmdIds.FinishTalkMissionCsReq, new FinishTalkMissionCsReq
                { SubMissionId = (uint)id, TalkStr = $"Mission_{id}" });
        }

        async Task Rare(uint a, uint b, uint target)
        {
            for (var i = 0; i < GameData.SpaceZooConfig.MutationLimit; i++)
            {
                var born = await Breed(a, b);
                var cat = born.DLMJNMIPDCO ?? throw new InvalidOperationException($"Could not breed {target}: {born.Retcode}.");
                if (cat.ItemList.Count == 0) continue;
                var material = cat.PKKAJKHKBMN ? cat.ItemList.Single() : 0;
                if (material != 0 && (await Buy(material)).Retcode != 0)
                    throw new InvalidOperationException($"Could not exchange {material} for {target}.");
                var result = await Mutate(cat.UniqueId, material);
                if (result.Retcode != 0) throw new InvalidOperationException($"Could not resolve event for {target}.");
                if (result.KIIPGCDJPBO.BBMELNJBGAL == target) return;
            }
            throw new InvalidOperationException($"The mutation limit did not guarantee {target}.");
        }

        try
        {
            ConfigManager.Config.ServerOption.EnableQuest = true;
            Directory.CreateDirectory(Path.Combine(scratch, "Custom"));
            File.Copy(Path.Combine(repository, "Config/Custom/SpaceZoo.json"), Path.Combine(scratch, "Custom/SpaceZoo.json"), true);
            GameData.SpaceZooConfig = ResourceManager.LoadCustomFile<SpaceZooConfig>("Critter Pick", "SpaceZoo")
                ?? throw new InvalidDataException("Missing SpaceZoo.json");
            GameData.ActivityConfig = JsonConvert.DeserializeObject<ActivityConfig>(
                File.ReadAllText(Path.Combine(repository, "Config/Custom/ActivityConfig.json"))) ?? new ActivityConfig();
            var config = GameData.SpaceZooConfig;
            check("Critter Pick has valid material IDs, feature types and reachable research levels",
                config is { Templates.Count: 11, Materials.Count: 15, Specials.Count: 10, SlotMissions.Length: 9 } &&
                config.Templates.Values.All(t => t.Features.Length == 6 && t.Features.All(config.Features.ContainsKey)) && config.Materials.All(x =>
                    GameData.ItemConfigData.ContainsKey((int)x.Key) && config.Features.ContainsKey(x.Value.Feature)) &&
                config.Specials.Values.All(r => r.Pattern.Length == 6 && config.Materials.ContainsKey(r.Item)) &&
                config.Features.Values.Sum() + config.Specials.Values.Sum(s => s.Points) >= config.Levels.Max());
            player.Data.Level = 21;
            missions.Data.EnableMissionOverride = true;
            missions.Data.SetMainMissionStatus(2001001, MissionPhaseEnum.Finish);
            var lobby = await player.TryEnterScene(2000401, 0, false);
            player.Connection = link;
            check("the Critter Pick login query before the introductory talk grants no cats",
                lobby.Success && (await Query()).NFIGGHNNJAP.Count == 0 && (await Breed(1001, 1002)).Retcode != 0);
            await capture(async () =>
            {
                await missions.AcceptMainMission(8016201);
                await missions.AcceptMainMission(8016204);
            });
            await Frames(CmdIds.FinishSectionIdCsReq, new FinishSectionIdCsReq { SectionId = 1221200 });
            await Talk(801620103);
            var initial = await Query();
            var a = Parent(100);
            var b = Parent(101);
            check("opening the device grants the two founding parents and activates the Seclusion Zone entry",
                initial.NFIGGHNNJAP.Count == 2 && initial.NFIGGHNNJAP.All(c => c.DLPCPDGEADG.Count == 6) &&
                initial.MDFEBNNOKLG.SequenceEqual(new uint[9]) && initial.ENGEBGICPPB.Count == 4 &&
                player.SceneInstance?.BuildClientFloorSavedData().GetValueOrDefault("SpaceZooEntrance") == 1);
            await Talk(801620111);
            check("Critter Pick rejects invalid parents, locked catteries and early rewards",
                (await Breed(a, a)).Retcode != 0 && (await Breed(a, uint.MaxValue)).Retcode != 0 &&
                (await Place(7, a)).Retcode != 0 && (await Claim(6016181)).Retcode != 0 && Running(801620104));
            var first = (await Breed(a, b)).DLMJNMIPDCO;
            check("the first hybrid uses the tutorial channels, counts once and opens the next dialogue",
                first.DLPCPDGEADG.SequenceEqual(config.Tutorial[0]) && Running(801620105) &&
                (await Breed(a, b)).Retcode != 0 && zoo.Collection.Born == 1);
            foreach (var step in new[] { 801620105, 801620110, 801620106, 801620107 }) await Talk(step);
            var second = (await Breed(a, b)).DLMJNMIPDCO;
            var third = (await Breed(a, b)).DLMJNMIPDCO;
            var pending = await Query();
            check("the special event persists until answered and cannot be replaced by another birth",
                second.DLPCPDGEADG.SequenceEqual(config.Tutorial[1]) && third.DLPCPDGEADG.SequenceEqual(config.Tutorial[2]) &&
                third.PKKAJKHKBMN && third.ItemList.SequenceEqual([408001u]) && Running(801620108) &&
                pending.NFIGGHNNJAP.Single(c => c.UniqueId == third.UniqueId).ItemList.SequenceEqual([408001u]) &&
                (await Breed(a, b)).Retcode != 0 && (await Delete(third.UniqueId)).Retcode != 0);
            player.Data.Scoin = 199;
            check("wrong ingredients and insufficient credits leave the pending event intact",
                (await Buy(181009)).Retcode != 0 && (await Buy(408001)).Retcode != 0 &&
                (await Mutate(third.UniqueId, 181009)).Retcode != 0 && (await Mutate(third.UniqueId, 408001)).Retcode != 0 &&
                player.Data.Scoin == 199 && Running(801620108));
            player.Data.Scoin = 100000;
            check("buying the offered ingredient spends exactly its configured credit cost",
                (await Buy(408001)).Retcode == 0 && (await Buy(408001)).Retcode != 0 &&
                player.Data.Scoin == 99800 && bag.GetRemovableCount(408001) == 1);
            var rare = await Mutate(third.UniqueId, 408001);
            check("mutation consumes the offered item once and records the matching species",
                rare.Retcode == 0 && rare.KIIPGCDJPBO.BBMELNJBGAL == 10001 && rare.KIIPGCDJPBO.DLPCPDGEADG[4] == 502 &&
                bag.GetRemovableCount(408001) == 0 && Running(801620102) && zoo.Collection.Points == 160 &&
                (await Mutate(third.UniqueId, 408001)).Retcode != 0 && (await Buy(408001)).Retcode != 0);
            var fullBag = await Send(CmdIds.GetBagCsReq, new GetBagCsReq(), CmdIds.GetBagScRsp, GetBagScRsp.Parser);
            check("the client reads research EXP from the same virtual item on relog",
                fullBag.MaterialList.Single(row => row.Tid == SpaceZooManager.ResearchItem).Num == 160 &&
                bag.GetItem(SpaceZooManager.ResearchItem)?.Count == 160);
            var claim = await Claim(6016181);
            check("research rewards use the resident quest track and cannot be replayed",
                claim.Retcode == 0 && claim.Reward.ItemList_.Any(i => i.ItemId == 213 && i.Num == 5) &&
                (await Claim(6016181)).Retcode != 0);
            await Talk(801620102);
            await Rare(Parent(101), Parent(102), 10008);
            await Rare(Parent(100), Parent(103), 10002);
            check("discovering the early species unlocks their photo messages and completes research phase one",
                Running(801620418) && Running(801620412) && missions.GetMainMissionStatus(8016201) == MissionPhaseEnum.Finish);
            await capture(async () => await missions.AcceptMainMission(8016202));
            await Talk(801620201);
            check("the first placement area has its world interaction and cannot edit the later slots",
                player.SceneInstance?.Entities.Values.Any(e => e.GroupId == 166 && e.ToProto().InstId == 300005) == true &&
                (await Place(1, a)).Retcode != 0);
            await Place(7, a);
            await Place(7, a);
            await Place(8, b);
            check("repeated placement cannot satisfy the three-slot objective", Running(801620202));
            var placed = await Place(9, first.UniqueId);
            check("the third occupied slot advances the cattery guide",
                placed.Retcode == 0 && placed.MDFEBNNOKLG.Skip(6).SequenceEqual([a, b, first.UniqueId]) && Running(801620211));
            check("invalid bulk releases do not erase a template, a displayed cat or unrelated offspring",
                (await Delete(a, second.UniqueId)).Retcode != 0 && (await Delete(first.UniqueId)).Retcode != 0 &&
                (await Delete(second.UniqueId, second.UniqueId)).Retcode != 0 &&
                (await Delete(second.UniqueId)).ANHNMANNAEP.SequenceEqual([second.UniqueId]));
            foreach (var step in new[] { 211, 212, 203, 205, 209, 206, 210, 208, 207 }) await Talk(801620000 + step);
            check("the placement tutorial opens the remaining slots and the next parents",
                Parent(200) > 0 && Parent(202) > 0 && (await Place(1, third.UniqueId)).Retcode == 0 &&
                (await Place(1, 7, 2)).MDFEBNNOKLG[0] == a && Running(801620204));
            var invalid = await Send(CmdIds.SpaceZooTakeCsReq, new SpaceZooTakeCsReq { KIFKGLGCLEJ = 1 },
                CmdIds.SpaceZooTakeScRsp, SpaceZooTakeScRsp.Parser);
            check("a channel without a reward table cannot substitute for a research quest", invalid.Retcode != 0);

            async Task Message(uint section)
            {
                await Frames(CmdIds.FinishPerformSectionIdCsReq, new FinishPerformSectionIdCsReq
                    { HBMLBLAJKKL = new FPDBFGBJOFD { MGPGDLIJKLM = section } });
            }

            async Task<uint> ParentWith(uint left, uint right, params uint[] required)
            {
                for (var attempt = 0; attempt < 8; attempt++)
                {
                    var match = zoo.Collection.Cats.FirstOrDefault(c => required.All(c.Features.Contains));
                    if (match != null) return match.Id;
                    var offspring = (await Breed(left, right)).DLMJNMIPDCO;
                    if (offspring == null) throw new InvalidOperationException("No inherited combination.");
                    if (offspring.ItemList.Count != 0) await Mutate(offspring.UniqueId, 0);
                }
                return zoo.Collection.Cats.First(c => required.All(c.Features.Contains)).Id;
            }

            async Task Normal(uint left, uint right)
            {
                var child = (await Breed(left, right)).DLMJNMIPDCO;
                if (child == null) throw new InvalidOperationException("No normal mutation.");
                var item = child.ItemList.FirstOrDefault(id => !zoo.Collection.Features.Contains(config.Materials[id].Feature));
                if (item != 0 && bag.GetRemovableCount((int)item) == 0) await Buy(item);
                if (child.ItemList.Count > 0 && (await Mutate(child.UniqueId, item)).Retcode != 0)
                    throw new InvalidOperationException("Ordinary mutation failed.");
            }

            async Task Battle(uint eventId)
            {
                var response = await Send(CmdIds.SceneEnterStageCsReq, new SceneEnterStageCsReq { EventId = eventId },
                    CmdIds.SceneEnterStageScRsp, SceneEnterStageScRsp.Parser);
                var battle = response.BattleInfo ?? throw new InvalidOperationException($"No stage for {eventId}.");
                check($"the critter encounter {eventId} has a playable team and waves",
                    battle.BattleAvatarList.Count > 0 && battle.MonsterWaveList.Any(w => w.MonsterList.Count > 0));
                await Frames(CmdIds.PVEBattleResultCsReq, new PVEBattleResultCsReq
                {
                    BattleId = battle.BattleId, StageId = battle.StageId, EndStatus = BattleEndStatus.BattleEndWin,
                    Stt = new BattleStatistics { RoundCnt = 1 }
                });
            }

            Task<StartRaidScRsp> Raid(uint difficulty) => Send(CmdIds.StartRaidCsReq, new StartRaidCsReq
            {
                RaidId = 4400101, WorldLevel = difficulty, AvatarIdentifierList = { new AvatarIdentifier { Id = 1001 } }
            }, CmdIds.StartRaidScRsp, StartRaidScRsp.Parser);
            async Task Clear(uint difficulty)
            {
                var result = await Raid(difficulty);
                var floor = 44001001 + difficulty;
                if (result.Retcode != 0 || result.Scene?.SceneInfo?.FloorId != floor)
                    throw new InvalidOperationException($"Raid {difficulty} returned {result.Retcode} on {player.Data.FloorId}.");
                switch (difficulty)
                {
                    case 0:
                        await Battle(44001001);
                        foreach (var step in new[] { 102, 105, 103, 107, 104, 106 }) await Talk(407001000 + step);
                        break;
                    case 1:
                        await Battle(44001002);
                        foreach (var step in new[] { 202, 204, 203, 206, 205, 208 }) await Talk(407001000 + step);
                        break;
                    case 2:
                        foreach (var step in new[] { 312, 301, 302, 303, 308, 304, 305, 306, 307 }) await Talk(407001000 + step);
                        await Battle(44001003);
                        await Talk(407001310);
                        break;
                }
                check($"raid {difficulty} is settled before the return to the device",
                    player.RaidManager?.GetRaidStatus(4400101, (int)difficulty) == RaidStatus.Finish);
                await Frames(CmdIds.LeaveRaidCsReq, new LeaveRaidCsReq { RaidId = 4400101 });
                check($"raid {difficulty} returns to the Seclusion Zone", player.SceneInstance?.FloorId == 20004001);
            }

            var roster = player.AvatarManager ?? throw new InvalidOperationException("Missing roster.");
            if (roster.GetFormalAvatar(1001) == null) await roster.AddAvatar(1001, false, false);
            await Message(1221400);
            await Message(1221500);
            await Rare(Parent(200), Parent(101), 10004);
            await Rare(Parent(200), Parent(201), 10006);
            var hybrid = await ParentWith(Parent(201), Parent(202), 206, 305);
            await Rare(hybrid, Parent(103), 10007);
            await Normal(Parent(100), Parent(102));
            foreach (var id in new uint[] { 1221700, 1221900, 1222100 }) await Message(id);
            check("compatible hybrids and the three photo messages open the investigation",
                missions.GetMainMissionStatus(8016202) == MissionPhaseEnum.Finish &&
                player.SceneInstance?.BuildClientFloorSavedData().GetValueOrDefault("RaidCondition") == 1 &&
                Running(801621001));
            await Message(1221300);
            var premature = await Send(CmdIds.AcceptMainMissionCsReq, new AcceptMainMissionCsReq { MainMissionId = 4070013 },
                CmdIds.AcceptMainMissionScRsp, AcceptMainMissionScRsp.Parser);
            check("the final investigation is not accessible by direct mission accept or before lower difficulties",
                premature.Retcode != 0 && (await Raid(2)).Retcode != 0 && player.SceneInstance?.FloorId == 20004001);
            var beforeClear = player.Data.Scoin;
            await Clear(0);
            var credits = player.Data.Scoin;
            check("the first investigation actually grants the configured credits",
                credits == beforeClear + 30000 && player.RaidManager?.HasCleared(4400101) == true);
            // Model an account from before the independent first-clear receipt existed.
            var raid = player.RaidManager ?? throw new InvalidOperationException("Missing raid manager.");
            raid.Data.ActivityFirstClears = [];
            await Clear(0);
            check("replaying a Critter Pick investigation does not grant the first-clear reward again",
                player.Data.Scoin == credits);
            await Clear(1);
            await Clear(2);
            var clears = await Send(CmdIds.GetRaidInfoCsReq, new GetRaidInfoCsReq(),
                CmdIds.GetRaidInfoScRsp, GetRaidInfoScRsp.Parser);
            check("all cleared investigations are listed independently and without duplicates",
                clears.FinishedRaidInfoList.Where(r => r.RaidId == 4400101).Select(r => r.WorldLevel).Order()
                    .SequenceEqual([0u, 1u, 2u]));
            check("the final investigation advances the original story and opens the last phase",
                missions.GetMainMissionStatus(8016210) == MissionPhaseEnum.Finish && Running(801620310));
            await Message(1222400);
            await Talk(801620304);
            var thirdBase = await ParentWith(Parent(300), Parent(301), 103, 202, 302);
            await Rare(thirdBase, Parent(103), 10003);
            await Rare(thirdBase, Parent(102), 10005);
            await Rare(Parent(302), Parent(301), 10010);
            foreach (var id in new uint[] { 1221600, 1221800, 1222500 }) await Message(id);
            check("the hidden creation is reserved for the rescue encounter",
                !zoo.Collection.Specials.Contains(10009u) && Running(414011901));
            await Battle(20004201);
            await Talk(414011902);
            await Message(1222000);
            check("the rescue grants the hidden template and its camera dialogue",
                zoo.Collection.Specials.Contains(10009u) && Parent(401) > 0 && Running(801620312));
            await Talk(801620312);
            // These pairs have the same hat, so each ordinary mutation can discover another feature.
            foreach (var pair in new[] { (101u, 103u), (102u, 200u), (100u, 401u), (201u, 201u), (301u, 301u) })
            {
                var left = Parent(pair.Item1);
                var hat = zoo.Collection.Cats.Single(c => c.Id == left).Features[2];
                var right = pair.Item1 == pair.Item2
                    ? zoo.Collection.Cats.First(c => c.Id != left && c.Features[2] == hat).Id : Parent(pair.Item2);
                for (var i = 0; i < 6 && zoo.Collection.Points < 1100; i++) await Normal(left, right);
            }
            check($"the final research milestone opens the last dialogue ({zoo.Collection.Points})",
                zoo.Collection.Points >= 1100 && Running(801620306) && zoo.Collection.Specials.Length == 10);
            foreach (var id in new[] { 801620306, 801620309, 801620302 }) await Talk(id);
            await Message(1222200);
            check("the final photo scene, conclusion and resident chat bubble reward are reachable",
                missions.GetMainMissionStatus(8016203) == MissionPhaseEnum.Finish &&
                (await Claim(6016186)).Reward.ItemList_.Any(i => i.ItemId == 220003) &&
                (await Claim(6016186)).Retcode != 0);

            DatabaseHelper.Instance?.SaveDatabase();
            await using var db = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}");
            await db.OpenAsync();
            var runs = EntityStores.Map[typeof(March7thHoney.Database.Scene.RaidData)].LoadAll(db)
                .OfType<March7thHoney.Database.Scene.RaidData>().Single(row => row.Uid == player.Uid);
            check("the first-clear receipts survive the database round-trip",
                runs.ActivityFirstClears.Order().SequenceEqual([440010100L, 440010101L, 440010102L]));
            var stored = EntityStores.Map[typeof(PlayerSpaceZooData)].LoadAll(db).OfType<PlayerSpaceZooData>()
                .Single(row => row.Uid == player.Uid).Collection;
            check("Critter Pick saves the cattery, discoveries, research and remaining specimens together",
                stored.Cattery.SequenceEqual(zoo.Collection.Cattery) && stored.Features.SequenceEqual(zoo.Collection.Features) &&
                stored.Points == zoo.Collection.Points && stored.Cats.All(c => c.Id != second.UniqueId) &&
                stored.Specials.Order().SequenceEqual(Enumerable.Range(10001, 10).Select(i => (uint)i)));
        }
        catch (Exception error)
        {
            check($"Critter Pick stopped on {player.SceneInstance?.FloorId}: {error}", false);
        }
        finally
        {
            ConfigManager.Config.ServerOption.EnableQuest = enabled;
            GameData.ActivityConfig = schedule;
            GameData.SpaceZooConfig = old;
            player.Connection = null;
        }
    }
}
