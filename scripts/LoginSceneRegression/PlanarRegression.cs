using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using Newtonsoft.Json;
using March7thHoney.Database;
using March7thHoney.Database.RogueTourn;
using March7thHoney.Database.Generated;
using March7thHoney.Database.Inventory;
using March7thHoney.Database.PlayerReturn;
using March7thHoney.GameServer.Game.RogueCommon;
using March7thHoney.Util;
using Microsoft.Data.Sqlite;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;

internal static class PlanarRegression
{
    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        // Use the real archive saved by the DU flow earlier in this process.
        var sourceArchive = DatabaseHelper.Instance?.GetInstance<RogueTournData>(60301)?.Archives.FirstOrDefault();
        if (sourceArchive == null) throw new InvalidDataException("No archive from RogueTournRegression.");
        var source = MemoryPack.MemoryPackSerializer.Deserialize<RogueTournArchiveData>(
            MemoryPack.MemoryPackSerializer.Serialize(sourceArchive)) ?? throw new InvalidDataException("Cannot copy archive.");
        var schedule = GameData.ActivityConfig;
        var oldRate = ConfigManager.Config.ServerOption.FarmingDropRate;
        var oldConfig = GameData.PlanarOrnaments;
        var player = new PlayerInstance(60848);
        await player.InitializeAsync();
        var manager = player.RogueTournManager ?? throw new InvalidOperationException("No DU manager.");
        var inventory = player.InventoryManager ?? throw new InvalidOperationException("No inventory.");
        var avatars = player.AvatarManager ?? throw new InvalidOperationException("No roster.");
        if (avatars.GetFormalAvatar(1001) == null) await avatars.AddAvatar(1001, false, false);
        player.Data.Level = 70;
        player.Data.WorldLevel = 6;
        player.Data.Stamina = 240;
        var connection = new ProbeConnection(peer) { Player = player };
        async Task<T> Send<T>(int cmd, IMessage request, int reply, MessageParser<T> parser) where T : IMessage<T>
        {
            var handler = HandlerManager.GetHandler(cmd) ?? throw new InvalidOperationException($"Missing {cmd}.");
            var frames = await capture(() => handler.OnHandle(connection, [], request.ToByteArray()));
            return parser.ParseFrom(frames.Single(f => f.Id == reply).Body);
        }
        Task<RogueTournEnterRogueCocoonSceneScRsp> Enter(uint id, uint level, uint count, uint slot = 1,
            AvatarType type = AvatarType.AvatarFormalType) =>
            Send(CmdIds.RogueTournEnterRogueCocoonSceneCsReq, new RogueTournEnterRogueCocoonSceneCsReq
            {
                NBLMAGLGCGN = id, Difficulty = level, HECCOBFBJFI = count, DCNNFJLABPL = slot,
                AvatarList = { new AvatarIdentifier { Id = 1001, AvatarType = type } }
            }, CmdIds.RogueTournEnterRogueCocoonSceneScRsp, RogueTournEnterRogueCocoonSceneScRsp.Parser);
        Task<RogueTournGetCurRogueCocoonInfoScRsp> Current() =>
            Send(CmdIds.RogueTournGetCurRogueCocoonInfoCsReq, new RogueTournGetCurRogueCocoonInfoCsReq(),
                CmdIds.RogueTournGetCurRogueCocoonInfoScRsp, RogueTournGetCurRogueCocoonInfoScRsp.Parser);
        Task<RogueTournLeaveRogueCocoonSceneScRsp> Leave() =>
            Send(CmdIds.RogueTournLeaveRogueCocoonSceneCsReq, new RogueTournLeaveRogueCocoonSceneCsReq(),
                CmdIds.RogueTournLeaveRogueCocoonSceneScRsp, RogueTournLeaveRogueCocoonSceneScRsp.Parser);
        Task<RogueTournReEnterRogueCocoonStageScRsp> Retry() =>
            Send(CmdIds.RogueTournReEnterRogueCocoonStageCsReq, new RogueTournReEnterRogueCocoonStageCsReq(),
                CmdIds.RogueTournReEnterRogueCocoonStageScRsp, RogueTournReEnterRogueCocoonStageScRsp.Parser);
        Task<RogueTournDeleteArchiveScRsp> Delete() => Send(CmdIds.RogueTournDeleteArchiveCsReq,
            new RogueTournDeleteArchiveCsReq { NPHAJEKCBKF = 1 }, CmdIds.RogueTournDeleteArchiveScRsp, RogueTournDeleteArchiveScRsp.Parser);
        Task<ExchangeRogueRewardKeyScRsp> Exchange(uint count) => Send(CmdIds.ExchangeRogueRewardKeyCsReq,
            new ExchangeRogueRewardKeyCsReq { Count = count }, CmdIds.ExchangeRogueRewardKeyScRsp, ExchangeRogueRewardKeyScRsp.Parser);
        Task<RogueTournUseSuperRewardKeyScRsp> Quick(uint count) => Send(CmdIds.RogueTournUseSuperRewardKeyCsReq,
            new RogueTournUseSuperRewardKeyCsReq { CocoonId = 1016, Difficulty = 5, Count = count },
            CmdIds.RogueTournUseSuperRewardKeyScRsp, RogueTournUseSuperRewardKeyScRsp.Parser);
        async Task<uint> Remaining() => (await Send(CmdIds.GetMultipleDropInfoCsReq, new GetMultipleDropInfoCsReq(),
            CmdIds.GetMultipleDropInfoScRsp, GetMultipleDropInfoScRsp.Parser)).MOPAGKNEMOD.Single(x => x.Id == 30003).CLLFACKFNBO;
        async Task<SceneBattleInfo> Attack(SceneInfo scene)
        {
            var target = scene.EntityGroupList.SelectMany(g => g.EntityList).Single(e => e.NpcMonster != null);
            var result = await Send(CmdIds.SceneCastSkillCsReq, new SceneCastSkillCsReq
            {
                AttackedByEntityId = scene.LeaderEntityId, AssistMonsterEntityIdList = { target.EntityId },
                SkillExtraTags = { SkillExtraTag.SceneCastSkillProjectileHit, SkillExtraTag.SceneCastSkillProjectileLifetimeFinish }
            }, CmdIds.SceneCastSkillScRsp, SceneCastSkillScRsp.Parser);
            return result.BattleInfo ?? throw new InvalidDataException($"No battle for {target.NpcMonster.EventId}.");
        }
        Task<PVEBattleResultScRsp> Report(SceneBattleInfo fight, BattleEndStatus end, uint offset = 0) =>
            Send(CmdIds.PVEBattleResultCsReq, new PVEBattleResultCsReq
            {
                BattleId = fight.BattleId + offset, StageId = fight.StageId, EndStatus = end,
                Stt = new BattleStatistics { RoundCnt = 1 }
            }, CmdIds.PVEBattleResultScRsp, PVEBattleResultScRsp.Parser);
        const BattleEndStatus win = BattleEndStatus.BattleEndWin;
        try
        {
            ConfigManager.Config.ServerOption.FarmingDropRate = 1;
            GameData.ActivityConfig = JsonConvert.DeserializeObject<ActivityConfig>(
                File.ReadAllText(Path.Combine(repository, "Config/Custom/ActivityConfig.json"))) ?? new ActivityConfig();
            GameData.PlanarOrnaments = JsonConvert.DeserializeObject<PlanarOrnamentConfig>(
                File.ReadAllText(Path.Combine(repository, "Config/Custom/PlanarOrnaments.json"))) ?? new PlanarOrnamentConfig();
            await player.TryEnterScene(1034102, 0, false);
            player.Connection = connection;
            check("a missing archive cannot enter planar extraction", (await Enter(1001, 1, 1)).Retcode != 0);
            manager.Data.Archives.Add(source);
            var entry = await Enter(1001, 1, 1);
            check("a valid DU archive enters planar extraction with a target and a team",
                entry.Retcode == 0 && entry.IDCMACCPCBH?.Scene?.EntityGroupList.SelectMany(g => g.EntityList)
                    .Any(e => e.NpcMonster?.MonsterId == 1004021 && e.NpcMonster.EventId == 80300031) == true &&
                entry.IDCMACCPCBH.Lineup?.AvatarList.Count > 0);
            if (entry.IDCMACCPCBH?.Scene is not { } scene) return;
            var state = await Current();
            check("the client can recover the selected encounter, archive, difficulty, count and lineup",
                state is { NBLMAGLGCGN: 1001, Difficulty: 1, DCNNFJLABPL: 1, HECCOBFBJFI: 1 } &&
                scene.GameModeType == 18 && entry.IDCMACCPCBH.Lineup?.ExtraLineupType == ExtraLineupType.LineupRelicRogue &&
                player.Data.Stamina == 240 && (await Retry()).Retcode != 0 && (await Delete()).Retcode != 0);
            var first = await Attack(scene);
            RogueRunBlob.TryLoad<RogueTournRunData>(source.Data, out var stored);
            check("the actor enters the configured fight with the saved blessings",
                first.StageId == 80300031 && first.BattleAvatarList.Count > 0 && first.MonsterWaveList.Count > 0 &&
                stored != null && stored.Buffs.All(pair => first.BuffList.Any(b => b.Id == pair.Key && b.Level == pair.Value)));
            check("a stale settlement and an in-battle leave both preserve the current attempt",
                (await Report(first, win, 1)).Retcode != 0 && (await Leave()).Retcode != 0 &&
                player.BattleInstance?.BattleId == first.BattleId && await Remaining() == 12);
            var lost = await Report(first, BattleEndStatus.BattleEndLose);
            check("a loss consumes neither power nor bonus attempts", lost.Retcode == 0 &&
                lost.DropData.ItemList_.Count == 0 && player.Data.Stamina == 240 && await Remaining() == 12);
            var retry = (await Retry()).BattleInfo ?? throw new InvalidDataException("No retry.");
            var paid = await Report(retry, win);
            var relics = inventory.Data.RelicItems;
            check($"paid extraction commits two sets of drops from the chosen pair (ret {paid.Retcode}, bag {relics.Count})",
                paid.Retcode == 0 && retry.BattleId != first.BattleId && player.Data.Stamina == 200 &&
                paid.DropData.ItemList_.Count(i => i.UniqueId > 0) == 8 && paid.MultipleDropData.ItemList_.Count(i => i.UniqueId > 0) == 8 &&
                paid.DropData.ItemList_.Single(i => i.ItemId == 22).Num == 200 &&
                paid.MultipleDropData.ItemList_.All(i => i.ItemId != 22) && await Remaining() == 11 &&
                relics.Count == 16 && relics.All(i => GameData.RelicConfigData[i.ItemId].SetID is 301 or 302 && i.MainAffix > 0) &&
                relics.Select(i => i.UniqueId).Distinct().Count() == relics.Count);
            check("a duplicate result cannot grant a second batch or consume more power",
                (await Report(retry, win)).Retcode != 0 && player.Data.Stamina == 200 && await Remaining() == 11);
            var back = await Leave();
            check("leaving restores the original map, lineup and empty current-extraction response",
                back.IDCMACCPCBH?.Scene?.EntryId == 1034102 && back.IDCMACCPCBH.Lineup.ExtraLineupType == ExtraLineupType.LineupNone &&
                (await Current()).CalculateSize() == 0 && (await Retry()).Retcode != 0);
            check("bad run counts and unaffordable key exchanges preserve the balance",
                (await Enter(1001, 1, 0)).Retcode != 0 && (await Enter(1001, 1, 7)).Retcode != 0 &&
                (await Enter(9999, 1, 1)).Retcode != 0 && (await Exchange(0)).Retcode != 0 &&
                (await Exchange(uint.MaxValue)).Retcode != 0 && (await Exchange(6)).Retcode != 0 && player.Data.Stamina == 200);
            check("the Simulated Universe exchange converts 40 power to one saved Immersifier",
                (await Exchange(1)).Count == 1 && inventory.GetItem(33)?.Count == 1 && player.Data.Stamina == 160);
            var mixed = await Enter(1016, 5, 2, type: AvatarType.AvatarUpgradeAvailableType);
            check("an own avatar the client offers at full level can enter an extraction", mixed.Retcode == 0);
            if (mixed.IDCMACCPCBH?.Scene is not { } mixedScene) throw new InvalidDataException("No mixed extraction.");
            var last = await Attack(mixedScene);
            var result = await Report(last, win);
            check("a multi-claim uses the Immersifier before power and pays only the selected top-tier ornaments",
                last.StageId == 80300185 && result.Retcode == 0 && player.Data.Stamina == 120 &&
                inventory.GetItem(33)?.Count == 0 && result.DropData.ItemList_.Count(i => i.UniqueId > 0) == 14 &&
                result.DropData.ItemList_.Where(i => i.UniqueId > 0).All(i =>
                    GameData.RelicConfigData[(int)i.ItemId].SetID is 331 or 332) && await Remaining() == 9);
            await Leave();
            check("quick extraction needs a Deep Immersifier", (await Quick(1)).Retcode != 0);
            await capture(async () => await inventory.AddItem(34, 2, false));
            var before = inventory.Data.RelicItems;
            inventory.Data.RelicItems = Enumerable.Repeat(new ItemData(), GameConstants.INVENTORY_MAX_RELIC).ToList();
            check("full storage cannot consume a key or bonus quota",
                (await Enter(1001, 1, 1)).Retcode == (uint)Retcode.RetRelicExceedLimit &&
                (await Quick(1)).Retcode == (uint)Retcode.RetRelicExceedLimit && inventory.GetItem(34)?.Count == 2 &&
                await Remaining() == 9);
            inventory.Data.RelicItems = before;
            var quick = await Quick(2);
            check("quick extraction spends only Deep Immersifiers and shares the same bonus pool",
                quick.Retcode == 0 && quick.DropData.ItemList_.Count(i => i.UniqueId > 0) == 14 &&
                quick.Reward.ItemList_.Count(i => i.UniqueId > 0) == 14 && inventory.GetItem(34)?.Count == 0 &&
                (await Quick(2)).Retcode != 0 && await Remaining() == 7 && player.Data.Stamina == 120);
            player.Data.WorldLevel = 1;
            check("extraction difficulty respects the configured Equilibrium requirement",
                (await Enter(1016, 5, 1)).Retcode != 0 && player.SceneInstance?.EntryId == 1034102);
            player.Data.WorldLevel = 6;
            var rules = GameData.PlanarOrnaments;
            check("all client extraction encounters have levels, available set pieces, monsters and events",
                rules.Encounters.Count == 16 && rules.Difficulties.Count == 5 &&
                rules.Encounters.Values.All(fight => fight.Events.Length == rules.Difficulties.Count &&
                    fight.Events.All(GameData.StageConfigData.ContainsKey) && GameData.NpcMonsterDataData.ContainsKey(fight.Monster) &&
                    fight.Sets.Length == 2 && fight.Sets.All(set => GameData.RelicConfigData.Values
                        .Count(row => row.SetID == set && GameData.ItemConfigData.ContainsKey(row.ID)) == 8)));
            foreach (var (id, encounter) in rules.Encounters)
            foreach (var (level, tier) in rules.Difficulties)
            {
                var response = await Enter((uint)id, (uint)level, 1);
                if (response.IDCMACCPCBH?.Scene is not { } arena)
                    throw new InvalidDataException($"No scene for {id} difficulty {level}, retcode {response.Retcode}.");
                var active = arena.EntityGroupList.SelectMany(g => g.EntityList).Single(e => e.NpcMonster != null);
                var played = await Attack(arena);
                if (played.StageId != encounter.Events[level - 1] || played.WorldLevel != tier.WorldLevel ||
                    !played.MonsterWaveList.Any(w => w.MonsterList.Count > 0) ||
                    active.NpcMonster.MonsterId != encounter.Monster || played.BattleAvatarList.Count == 0 ||
                    (await Report(played, BattleEndStatus.BattleEndQuit)).Retcode != 0 || (await Leave()).Retcode != 0)
                    throw new InvalidDataException($"Encounter {id} difficulty {level} cannot start and exit.");
            }
            check("the entire extraction catalog can fight and quit without a drop or debit",
                player.Data.Stamina == 120 && await Remaining() == 7 && player.BattleInstance == null);
            var rejoin = await Enter(1016, 5, 2);
            if (rejoin.IDCMACCPCBH?.Scene == null) throw new InvalidDataException("Missing rejoin arena.");
            await capture(async () => await player.OnLogin());
            check("logging back into a pending extraction rebuilds the boss and its dedicated party",
                (await Current()).NBLMAGLGCGN == 1016 && player.SceneInstance?.ToProto().EntityGroupList
                    .SelectMany(group => group.EntityList).Any(entity => entity.NpcMonster?.EventId == 80300185) == true &&
                player.LineupManager?.GetCurLineup()?.LineupType == (int)ExtraLineupType.LineupRelicRogue &&
                (await Leave()).IDCMACCPCBH?.Scene?.EntryId == 1034102);
            var fill = await Enter(1016, 5, 1);
            var blocked = await Attack(fill.IDCMACCPCBH.Scene);
            var kept = inventory.Data.RelicItems;
            inventory.Data.RelicItems = Enumerable.Repeat(new ItemData(), GameConstants.INVENTORY_MAX_RELIC).ToList();
            check("a bag that fills in combat rejects the payout but leaves the exit available",
                (await Report(blocked, win)).Retcode == (uint)Retcode.RetRelicExceedLimit &&
                player.BattleInstance == null && await Remaining() == 7 && player.Data.Stamina == 120);
            inventory.Data.RelicItems = kept;
            check("after the rejected payout the player can still return to the original map",
                (await Leave()).IDCMACCPCBH?.Scene?.EntryId == 1034102);
            var account = DatabaseHelper.Instance?.GetInstance<PlayerReturnData>(player.Uid)
                ?? throw new InvalidOperationException("Missing return ledger.");
            var now = ServerTimeProvider.GetServerUnixSec(player.Data);
            account.Current = new ReturnWindow
            {
                ReturnId = 32, Start = now - 120, End = now + 7200, LoginDays = 1,
                LastLoginDay = ServerTimeProvider.GetResetDay(player.Data)
            };
            var version = player.ActivityManager?.Data.MultipleDropCounts?[30003]
                ?? throw new InvalidOperationException("No version allowance.");
            version.Used = 11;
            await capture(async () => await inventory.AddItem(34, 6, false));
            var split = await Quick(6);
            check("a multi-claim crosses the event boundary and consumes the shared returning-player balance once",
                split.Retcode == 0 && split.DropData.ItemList_.Count(item => item.UniqueId > 0) == 42 &&
                split.Reward.ItemList_.Count(item => item.UniqueId > 0) == 35 && await Remaining() == 0 &&
                account.Current.RelicUsed == 4 && inventory.GetItem(34)?.Count == 0);
            var rename = await Send(CmdIds.RogueTournRenameArchiveCsReq,
                new RogueTournRenameArchiveCsReq { NPHAJEKCBKF = 1, Name = "My DU build" },
                CmdIds.RogueTournRenameArchiveScRsp, RogueTournRenameArchiveScRsp.Parser);
            check("the inactive slot can be renamed", rename.Retcode == 0 && manager.ArchiveOf(1)?.Name == "My DU build");
            DatabaseHelper.Instance?.SaveDatabase();
            await using var db = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}");
            await db.OpenAsync();
            var saved = EntityStores.Map[typeof(InventoryData)].LoadAll(db).OfType<InventoryData>()
                .Single(row => row.Uid == player.Uid);
            check("planar relic IDs and exhausted keys survive SQLite",
                saved.RelicItems.Select(i => i.UniqueId).SequenceEqual(inventory.Data.RelicItems.Select(i => i.UniqueId)) &&
                saved.MaterialItems.All(i => i.ItemId is not (33 or 34)));
            check("deleting the archive makes it unavailable for future battles",
                (await Delete()).Retcode == 0 && manager.ArchiveOf(1) == null && (await Enter(1001, 1, 1)).Retcode != 0);
        }
        catch (Exception error)
        {
            check($"Planar extraction stopped on {player.Data.FloorId}: {error}", false);
        }
        finally
        {
            player.Connection = null;
            ConfigManager.Config.ServerOption.FarmingDropRate = oldRate;
            GameData.ActivityConfig = schedule;
            GameData.PlanarOrnaments = oldConfig;
        }
    }
}
