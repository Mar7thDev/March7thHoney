using System.Net;
using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Excel;
using March7thHoney.Database;
using March7thHoney.Database.GridFight;
using March7thHoney.Database.Player;
using March7thHoney.Enums.GridFight;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Battle;
using March7thHoney.GameServer.Game.GridFight;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server;
using March7thHoney.GameServer.Server.Packet.Recv.GridFight;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using March7thHoney.Util;
using Microsoft.Data.Sqlite;

internal static partial class GridFightQuestRegression
{
    private const int PlayerUid = 70102;

    public static void CreateLegacyTable(string directory)
    {
        SQLitePCL.Batteries_V2.Init();
        var path = Path.Combine(directory, ConfigManager.Config.Database.DatabaseName);
        using var connection = new SqliteConnection($"Data Source={path}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE GridFight (Uid INTEGER PRIMARY KEY, RunInstance TEXT, NextSessionUniqueId INTEGER);
            INSERT INTO GridFight VALUES (70102, NULL, 392);
            """;
        command.ExecuteNonQuery();
    }

    public static async Task Run(GridFightResourceCatalog catalog, Action<string, bool> check)
    {
        if (catalog.CurrentSeason != 2 || !GameData.QuestDataData.ContainsKey(7300303))
        {
            Console.WriteLine("SKIP GridFight quest fixtures require season 2 trait and handbook quests.");
            return;
        }

        var config = ConfigManager.Config;
        config.ServerOption.EnableQuest = true;
        config.ServerOption.EnableMission = false;
        config.ServerOption.WelcomeMail.Enabled = false;
        ServerUtils.InitializeHandlers();
        var database = DatabaseHelper.Instance ?? throw new InvalidOperationException("Missing temporary database.");
        check("GridFight migrated the old row without changing its run sequence",
            database.GetInstance<GridFightData>(PlayerUid) is { RunInstance: null, NextSessionUniqueId: 392 });
        var endpoint = new IPEndPoint(IPAddress.Loopback, 60103);
        using var peer = new KcpConversation(endpoint, new DiscardTransport(),
            new KcpConversationOptions { SendQueueSize = 2048, SendWindow = 1024 });
        var connection = new QuestConnection(peer, endpoint);
        var player = await Login(PlayerUid, connection);
        var quests = player.QuestManager ?? throw new InvalidOperationException("Missing quest manager.");
        var manager = player.GridFightManager ?? throw new InvalidOperationException("Missing GridFight manager.");
        bool Done(int id) => quests.GetQuestStatus(id) is QuestStatus.QuestFinish or QuestStatus.QuestClose;
        check("GetData does not rely on pre-completed guide quests", !Done(7302105));
        await new HandlerGridFightGetDataCsReq().OnHandle(connection, [], []);
        check("completed tutorial nodes unlock the guide and its stage objective on the first query",
            Done(7302101) && Done(7302102) && Done(7302105) && Done(7300012) &&
            quests.GetQuestStatus(7300003) == QuestStatus.QuestDoing);
        check("the full lobby catalogue and unlocked divisions grant no progress",
            quests.GetQuestProgress(7301307) == 0 && quests.GetQuestProgress(7301407) == 0 &&
            quests.GetQuestProgress(7301601) == 0 && !Done(7303010) && !Done(7303018));
        connection.QuestUpdates.Clear();
        await new HandlerGridFightGetDataCsReq().OnHandle(connection, [], []);
        check("GetData is idempotent for finished tutorial stages", connection.QuestUpdates.Count == 0);

        var session = await Start(manager, connection, 20101);
        await new HandlerGridFightBuyExpCsReq().OnHandle(connection, [], []);
        check("buying experience before preparation does not count", quests.GetQuestProgress(7300003) == 0);
        var portal = session.PortalOffer.First(id => id != GridFightSession.BlueSeaPortalId);
        var pick = new GridFightHandlePendingActionCsReq
        {
            QueuePosition = session.PendingQueuePosition, PortalSelectAction = new() { PortalId = portal }
        };
        await new HandlerGridFightHandlePendingActionCsReq().OnHandle(connection, [], pick.ToByteArray());
        await new HandlerGridFightHandlePendingActionCsReq().OnHandle(connection, [], pick.ToByteArray());
        var portalCount = GameData.GridFightPortalBuffData[portal].IfInBook ? 1 : 0;
        check("the selected portal counts once, never the offer or last season",
            quests.GetQuestProgress(7301407) == portalCount && quests.GetQuestProgress(7301401) == 0);
        var round = new GridFightHandlePendingActionCsReq
        {
            QueuePosition = session.PendingQueuePosition, RoundBeginAction = new()
        };
        await new HandlerGridFightHandlePendingActionCsReq().OnHandle(connection, [], round.ToByteArray());
        var prepare = new GridFightHandlePendingActionCsReq
        {
            QueuePosition = session.PendingQueuePosition, ReturnPreparationAction = new()
        };
        await new HandlerGridFightHandlePendingActionCsReq().OnHandle(connection, [], prepare.ToByteArray());
        session.AdjustGold(1000);
        for (var i = 0; i < 4; i++)
            await new HandlerGridFightBuyExpCsReq().OnHandle(connection, [], []);
        check("paid experience advances and syncs the guide objective",
            Done(7300003) && connection.QuestUpdates.Any(q => q.Id == 7300003 && q.Status == QuestStatus.QuestFinish));

        var investments = catalog.AugmentPool.Take(2).ToArray();
        session.ActiveInvestmentIds.AddRange([investments[0], investments[0], investments[1]]);
        await new HandlerGridFightGetDataCsReq().OnHandle(connection, [], []);
        await new HandlerGridFightGetDataCsReq().OnHandle(connection, [], []);
        check("a resumed run contributes only distinct active investments",
            quests.GetQuestProgress(7301307) == 2 && quests.GetQuestProgress(7301301) == 0);
        await new HandlerGridFightQuitSettleCsReq().OnHandle(connection, [], []);
        await new HandlerGridFightQuitSettleCsReq().OnHandle(connection, [], []);
        check("quitting counts one finished game, with no victory, rank or trait credit",
            quests.GetQuestProgress(7302108) == 1 && !Done(7303010) && !Done(7300301) && !Done(7310101));

        var first = await Start(manager, connection, 20101);
        var result = await FightBoss(player, first, 4, BattleEndStatus.BattleEndWin);
        await manager.EndBattle(result.Battle, result.Request);
        check("a full win uses the played division and active trait count, excluding the bench",
            Done(7303010) && !Done(7303011) && !Done(7303001) &&
            Done(7300301) && !Done(7300302) && !Done(7300303));
        check("server settlement advances only the current season's level and star objectives",
            Done(7310101) && !Done(7300101) && Done(7310137) && !Done(7300137));
        check("a replayed battle result cannot duplicate settlement progress",
            quests.GetQuestProgress(7302113) == 2);

        var lost = await Start(manager, connection, 20701);
        await FightBoss(player, lost, 6, BattleEndStatus.BattleEndLose);
        check("a lost boss battle earns no victory-only rewards even with full reported progress",
            !Done(7300302) && !Done(7300303) && !Done(7303016));
        var overclock = await Start(manager, connection, 20701, true);
        await FightBoss(player, overclock, 6, BattleEndStatus.BattleEndWin);
        check("overclock counts the common six-member trait only", Done(7300302) && !Done(7300303));
        check("a board with no spotlight cannot satisfy the all-stars objective",
            !Done(7310156) && !Done(7310157) && !Done(7310158));
        var normal = await Start(manager, connection, 20701);
        await FightBoss(player, normal, 6, BattleEndStatus.BattleEndWin, exerciseSpotlights: true);
        check("a ranked victory counts the selected high-cost lead, not bench roles or empty slots", Done(7310156));
        check("the spotlight selection count includes successful replacements across a restored run", Done(7310157));
        check("five different fielded characters carrying the same advanced equipment count", Done(7310158));
        check("standard victory at the threshold credits the ranked trait and matching divisions",
            Done(7300303) && Done(7303015) && Done(7303016) && !Done(7303017) && !Done(7303007));
        check("a victory sync contains the ranked trait and excludes past-season objectives",
            connection.QuestUpdates.Any(q => q.Id == 7300303 && q.Status == QuestStatus.QuestFinish) &&
            connection.QuestUpdates.All(q => q.Id is not (7300101 or 7301301 or 7301401 or 7303007)));

        manager.Persist();
        database.SaveUidData(PlayerUid);
        DatabaseHelper.UidInstanceMap.Clear();
        new DatabaseHelper().Initialize(startSaveThread: false);
        var other = await Login(PlayerUid + 1, connection);
        await new HandlerGridFightGetDataCsReq().OnHandle(connection, [], []);
        check("handbook and division progress are account-specific",
            other.QuestManager?.GetQuestProgress(7301307) == 0 && other.QuestManager.GetQuestProgress(7303010) == 0);
        var restored = await Login(PlayerUid, connection);
        var restoredManager = restored.GridFightManager ?? throw new InvalidOperationException("Missing restored GridFight.");
        var restoredRun = await Start(restoredManager, connection, 20101);
        restoredRun.ActiveInvestmentIds.Add(investments[0]);
        await new HandlerGridFightGetDataCsReq().OnHandle(connection, [], []);
        check("a restart keeps handbook deduplication, ranked progress and the old run sequence",
            restoredRun.UniqueId > 392 && restored.QuestManager?.GetQuestProgress(7301307) == 2 &&
            restored.QuestManager.GetQuestStatus(7303016) == QuestStatus.QuestFinish);

        if (GameData.GridFightEnhanceData.ContainsKey(26) && GameData.GridFightEnhanceData.ContainsKey(27))
            await FireflyFate(connection, check);
        else
            Console.WriteLine("SKIP Firefly fate selection requires the 4.8.51 enhancement group.");
    }

    private static async Task<PlayerInstance> Login(int uid, QuestConnection connection)
    {
        var saved = DatabaseHelper.Instance?.GetInstance<PlayerData>(uid);
        var player = saved == null ? new PlayerInstance(uid) : new PlayerInstance(saved);
        await player.InitializeAsync();
        connection.Player = player;
        player.Connection = connection;
        return player;
    }

    private static async Task<GridFightSession> Start(GridFightManager manager, Connection connection, uint division,
        bool overclock = false)
    {
        var request = new GridFightStartGamePlayCsReq { Season = 2, DivisionId = division, IsOverlock = overclock };
        await new HandlerGridFightStartGamePlayCsReq().OnHandle(connection, [], request.ToByteArray());
        return manager.Session ?? throw new InvalidOperationException($"Cannot start division {division}.");
    }

    // Move the fixture to the last node. Resolve the actual boss result through the manager including its settle
    // notify, quest dispatch and session removal. Two extra copies on the bench must not activate the next layer.
    private static async Task<(BattleInstance Battle, PVEBattleResultCsReq Request)> FightBoss(
        PlayerInstance player, GridFightSession session, int members, BattleEndStatus outcome, bool exerciseSpotlights = false)
    {
        var manager = player.GridFightManager ?? throw new InvalidOperationException("Missing GridFight manager.");
        MoveToFinalBoss(manager, session);
        var roster = GameData.GridFightRoleBasicInfoData.Values
            .Where(role => role.SeasonID == 2 && role.TraitList.Contains(200402) && !role.IsFakeAvatar)
            .OrderByDescending(role => role.Rarity).ThenBy(role => role.ID).Take(members + 2).ToList();
        for (var i = 0; i < roster.Count; i++)
            session.Roles.Add(new GridFightRoleState
            {
                UniqueId = (uint)(10000 + i), RoleId = roster[i].ID, Star = i == 0 ? 3u : 1u,
                Position = i < members ? (uint)i + 1 : (uint)(i + 20)
            });
        if (exerciseSpotlights)
        {
            var itemId = GameData.GridFightEquipmentData.Values.First(item =>
                item.EquipCategory == GridFightEquipCategoryEnum.Craftable).ID;
            foreach (var role in session.Roles.Take(5))
            {
                if (!session.TryAddEquipment(itemId, out var item)) throw new InvalidDataException("Unable to equip a trial board.");
                role.EquippedEquipmentUniqueIds.Add(item.UniqueId);
            }
            var lead = session.Roles.First(r => GameData.GridFightRoleBasicInfoData[r.RoleId].Rarity >= 4 && r.Position <= 13);
            if (!session.StartSpotLightGrant(lead.UniqueId)) throw new InvalidDataException("Unable to offer a spotlight.");
            for (var i = 0; i < 6; i++)
            {
                if (i > 0 && !session.StartSpotLightReplace(session.SpotLights.Single().UniqueId))
                    throw new InvalidDataException("Unable to replace a spotlight.");
                var queue = session.SeasonTwoPending?.QueuePosition ?? 0;
                var pick = session.SpotLightCandidates.First(id => id != GridFightSession.WillInheritanceSpotLightId);
                if (session.SelectSpotLight(queue, pick, lead.RoleId, out _) == null ||
                    session.SelectSpotLight(queue, pick, lead.RoleId, out _) != null)
                    throw new InvalidDataException("A selection must succeed once.");
                if (i == 0 || i == 3)
                {
                    var saved = session.CaptureSnapshot();
                    saved.SpotLightReplaceTotal = 6;
                    var data = DatabaseHelper.Instance?.GetInstance<GridFightData>(player.Uid)
                        ?? throw new InvalidOperationException("Missing account run.");
                    data.RunInstance = Convert.ToBase64String(MemoryPack.MemoryPackSerializer.Serialize(saved));
                    manager = new GridFightManager(player);
                    session = manager.Session ?? throw new InvalidDataException("Lost a saved spotlight.");
                }
            }
        }
        if (!session.EnterBattle()) throw new InvalidOperationException("Cannot enter last GridFight battle.");
        var lineup = player.LineupManager?.GetCurLineup() ?? throw new InvalidOperationException("Missing lineup.");
        var battle = new BattleInstance(player, lineup, new List<StageConfigExcel>()) { GridFightContext = session };
        var request = new PVEBattleResultCsReq
        {
            EndStatus = outcome,
            Stt = new BattleStatistics { RoundCnt = 1, GridFightStatistics = new() { ProgressPercent = 100 } }
        };
        await manager.EndBattle(battle, request);
        return (battle, request);
    }

    private static void MoveToFinalBoss(GridFightManager manager, GridFightSession session)
    {
        var node = manager.Catalog.StandardRoute.Last();
        if (node.NodeType != GridFightNodeTypeEnum.Boss ||
            !session.TryMoveToSection(node.ChapterId, node.SectionId, out _))
            throw new InvalidOperationException("Missing final boss.");
        for (var step = 0; step < 20 && session.Phase != GridFightSessionPhase.Preparing; step++)
        {
            var queue = session.PendingQueuePosition;
            var advanced = session.Phase switch
            {
                GridFightSessionPhase.AwaitingBattleRound =>
                    session.HandlePending(queue, GridFightPendingRequestKind.RoundBegin),
                GridFightSessionPhase.SelectingInvestment => session.SelectInvestment(queue, session.InvestmentOffer.First()),
                GridFightSessionPhase.AwaitingBattleReturn =>
                    session.HandlePending(queue, GridFightPendingRequestKind.ReturnPreparation),
                GridFightSessionPhase.AwaitingBackToPrepare => session.BackToPrepare(),
                _ => false
            };
            if (!advanced) throw new InvalidOperationException($"Unexpected final node phase {session.Phase}.");
        }
        session.AdjustGold(2000);
        while (session.PlayerLevel < 10 && session.BuyExp()) { }
        session.Roles.Clear();
    }

    private sealed class QuestConnection(KcpConversation conversation, IPEndPoint endpoint)
        : Connection(conversation, endpoint)
    {
        public List<Quest> QuestUpdates { get; } = [];
        public List<GridFightSyncData> Updates { get; } = [];
        public uint? PendingRetcode { get; set; }

        protected override Task OnPacketSentAsync(BasePacket packet)
        {
            if (packet.CmdId == CmdIds.GridFightSyncUpdateResultScNotify)
                Updates.AddRange(GridFightSyncUpdateResultScNotify.Parser.ParseFrom(packet.Data)
                    .ResultList.SelectMany(row => row.UpdateDynamicList));
            if (packet.CmdId == CmdIds.GridFightHandlePendingActionScRsp)
                PendingRetcode = GridFightHandlePendingActionScRsp.Parser.ParseFrom(packet.Data).Retcode;
            if (packet.CmdId == CmdIds.PlayerSyncScNotify)
                QuestUpdates.AddRange(PlayerSyncScNotify.Parser.ParseFrom(packet.Data).QuestList);
            return Task.CompletedTask;
        }
    }

    private sealed class DiscardTransport : IKcpTransport
    {
        public ValueTask SendPacketAsync(Memory<byte> packet, IPEndPoint remoteEndpoint,
            CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
