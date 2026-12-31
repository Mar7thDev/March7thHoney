using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Config.Scene;
using March7thHoney.Data.Excel;
using March7thHoney.GameServer.Game.Battle;
using March7thHoney.GameServer.Game.Inventory;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Scene.Entity;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using March7thHoney.Util;

/// <summary>
///     Stagnant Shadows started from the guide, fought again from the map and swept, against the shadow that stands
///     on the current map.
/// </summary>
internal static class FarmElementRegression
{
    public static async Task Run(KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        // The 4.8.0 capture names shadow 1124. Its map event is 101224, one world level digit short of the stage.
        const int Shadow = 1124, Level = 5, Runs = 8, GroupId = 990001, InstId = 990002;
        var player = new PlayerInstance(60830);
        await player.InitializeAsync();
        var connection = new ProbeConnection(peer) { Player = player };
        player.Connection = connection;
        async Task<T> Send<T>(int cmd, IMessage request, int reply, MessageParser<T> parser) where T : IMessage<T>
        {
            var handler = HandlerManager.GetHandler(cmd) ?? throw new InvalidDataException($"No handler for {cmd}");
            var frames = await capture(() => handler.OnHandle(connection, [], request.ToByteArray()));
            return parser.ParseFrom(frames.Single(frame => frame.Id == reply).Body);
        }
        Task<QuickStartFarmElementScRsp> Guide(int id, uint count) => Send(CmdIds.QuickStartFarmElementCsReq,
            new QuickStartFarmElementCsReq { PAOFHFLFFHD = (uint)id, WorldLevel = Level, HECCOBFBJFI = count },
            CmdIds.QuickStartFarmElementScRsp, QuickStartFarmElementScRsp.Parser);
        Task<ReEnterLastElementStageScRsp> Again(int stage) => Send(CmdIds.ReEnterLastElementStageCsReq,
            new ReEnterLastElementStageCsReq { StageId = (uint)stage },
            CmdIds.ReEnterLastElementStageScRsp, ReEnterLastElementStageScRsp.Parser);
        Task<FarmElementSweepScRsp> Sweep(int id) => Send(CmdIds.FarmElementSweepCsReq,
            new FarmElementSweepCsReq { PAOFHFLFFHD = (uint)id, WorldLevel = Level },
            CmdIds.FarmElementSweepScRsp, FarmElementSweepScRsp.Parser);
        // Trailblaze EXP is paid once per run, so it counts the runs whatever the drop rolls give.
        static long Exp(ItemList? list) => list?.ItemList_.Where(item => item.ItemId == 22).Sum(item => (long)item.Num) ?? 0;
        async Task<(long Exp, int MonsterDrops)> Win()
        {
            var battle = player.BattleInstance ?? throw new InvalidDataException("No shadow battle.");
            var result = await Send(CmdIds.PVEBattleResultCsReq, new PVEBattleResultCsReq
            {
                StageId = (uint)battle.StageId, BattleId = (uint)battle.BattleId,
                EndStatus = BattleEndStatus.BattleEndWin, Stt = new BattleStatistics()
            }, CmdIds.PVEBattleResultScRsp, PVEBattleResultScRsp.Parser);
            return (Exp(result.DropData), battle.MonsterDropItems.Count);
        }

        var row = FarmElementConfigExcel.Find(Shadow, Level) ?? throw new InvalidDataException("Missing shadow row.");
        await capture(async () => await player.TryEnterScene(1000101, 0, false));
        // At the level cap the runs' EXP cannot level the player up, which would recompute the world level the scene's
        // monsters resolve their stage with.
        player.Data.Level = 70;
        player.Data.WorldLevel = Level;
        var scene = player.SceneInstance ?? throw new InvalidDataException("No scene.");
        var npc = GameData.NpcMonsterDataData.Values.First(monster =>
            GameData.MonsterDropData.GetValueOrDefault(monster.ID * 10 + Level) is { DropItemList.Count: > 0 });
        var standing = new EntityMonster(scene, new Position(), new Position(), GroupId, InstId, npc,
            new MonsterInfo { ID = InstId, NPCMonsterID = npc.ID, EventID = row.StageID / 10 });
        try
        {
            await capture(async () => await scene.AddEntity(standing));
            bool Stands() => standing.IsAlive && scene.Entities.ContainsKey(standing.EntityId) &&
                             player.SceneData?.DefeatedMonsters.Any(defeat => defeat.GroupId == GroupId) != true;
            check("the shadow on the map belongs to the same stage as the guide's",
                BattleManager.TryResolveStartStage(standing.GetStageId(), Level, out var stage) &&
                stage?.StageID == row.StageID);
            var perRun = InventoryManager.ClearExp(row.MappingInfoID, Level);

            player.Data.Stamina = row.StaminaCost * Runs;
            var started = await Guide(Shadow, Runs);
            check("a guide request for eight attempts opens the shadow's own stage",
                started is { Retcode: 0, PAOFHFLFFHD: Shadow, WorldLevel: Level } && started.BattleInfo.StageId == row.StageID);
            var won = await Win();
            check("eight attempts spend 240 stamina and pay eight runs",
                perRun > 0 && won.Exp == perRun * Runs && player.Data.Stamina == 0);
            check("the shadow on the current map survives a guide fight and pays no drop of its own",
                won.MonsterDrops == 0 && Stands());

            player.Data.Stamina = row.StaminaCost;
            check("more attempts than the stamina covers and an unknown shadow start nothing",
                (await Guide(Shadow, 2)).Retcode != 0 && (await Guide(1012290, 1)).Retcode != 0 &&
                player.BattleInstance == null && player.Data.Stamina == row.StaminaCost);
            check("fighting on after a guide fight leaves the shadow on the map alone",
                (await Again(row.StageID)).Retcode == 0 && (await Win()).MonsterDrops == 0 && Stands());

            player.Data.Stamina = row.StaminaCost * 2;
            player.ActiveFarmElementEntityId = (uint)standing.EntityId;
            check("a guide fight next to an activated shadow still pays no drop of it",
                (await Guide(Shadow, 1)).Retcode == 0 && (await Win()).MonsterDrops == 0 && Stands());
            check("fighting on at an activated shadow pays its drop and keeps it",
                (await Again(row.StageID)).Retcode == 0 && (await Win()).MonsterDrops > 0 && Stands());
            player.ActiveFarmElementEntityId = 0;

            player.Data.Stamina = row.StaminaCost * 2;
            var swept = await Sweep(Shadow);
            check("a sweep finds the shadow by its ID and pays every run the stamina covers",
                swept is { Retcode: 0, PAOFHFLFFHD: Shadow } && Exp(swept.MultipleDropData) == perRun * 2 &&
                player.Data.Stamina == 0 && (await Sweep(row.StageID)).Retcode != 0);

            player.Data.Stamina = row.StaminaCost;
            var other = FarmElementConfigExcel.Find(1129, Level);
            check("shadow 1129 opens and settles with its own rewards",
                other != null && (await Guide(1129, 1)).Retcode == 0 &&
                player.BattleInstance?.MappingInfoId == 1129 && (await Win()).Exp > 0);

            // 1129 and 1903 share this stage, and a request to fight again names nothing else.
            player.Data.Stamina = row.StaminaCost * 4;
            check("fighting shadow 1129 again pays its own rewards, not those of 1903 on the same stage",
                other != null && (await Again(other.StageID)).Retcode == 0 &&
                player.BattleInstance?.MappingInfoId == 1129 && (await Win()).Exp > 0);
            check("fighting shadow 1903 again after it pays the rewards of 1903",
                other != null && (await Guide(1903, 1)).Retcode == 0 && (await Win()).Exp > 0 &&
                (await Again(other.StageID)).Retcode == 0 && player.BattleInstance?.MappingInfoId == 1903 &&
                (await Win()).Exp > 0);
            standing.Info.FarmElementID = 1129;
            player.ActiveFarmElementEntityId = (uint)standing.EntityId;
            check("the shadow activated on the map decides over the last one started from the guide",
                other != null && (await Again(other.StageID)).Retcode == 0 &&
                player.BattleInstance?.MappingInfoId == 1129 && (await Win()).Exp > 0);
        }
        finally
        {
            player.ActiveFarmElementEntityId = 0;
            player.Connection = null;
        }
    }
}
