using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.GameServer.Game.GridFight;
using March7thHoney.GameServer.Game.GridFight.Battle;
using March7thHoney.GameServer.Server.Packet.Recv.GridFight;
using March7thHoney.Proto;

internal static partial class GridFightQuestRegression
{
    private static async Task FireflyFate(QuestConnection connection, Action<string, bool> check)
    {
        const uint original = 131002;
        const uint finality = 160102;
        static GridFightGameShopInfo Shop(GridFightManager manager) =>
            manager.BuildCurrentInfo()?.GameInfoList.Single(info => info.ShopInfo != null).ShopInfo ??
            throw new InvalidOperationException("Missing shop snapshot.");
        async Task<uint?> Choose(uint queue, uint option)
        {
            connection.PendingRetcode = null;
            connection.Updates.Clear();
            var request = new GridFightHandlePendingActionCsReq
            {
                QueuePosition = queue,
                TraitEffectSelectEnhanceAction = new GridFightTraitEffectSelectEnhanceActionRequest
                    { EnhanceOptionId = option }
            };
            await new HandlerGridFightHandlePendingActionCsReq().OnHandle(connection, [], request.ToByteArray());
            return connection.PendingRetcode;
        }

        foreach (var (uid, choice, otherBreaker) in new[]
                 {
                     (70104, 26u, true), (70105, 27u, false), (70106, 27u, true)
                 })
        {
            var player = await Login(uid, connection);
            var manager = player.GridFightManager ?? throw new InvalidOperationException("Missing GridFight.");
            await new HandlerGridFightGetDataCsReq().OnHandle(connection, [], []);
            var run = await Start(manager, connection, 20701);
            MoveToFinalBoss(manager, run);
            check("the initial shop excludes Finality and leaves ordinary Firefly unlocked",
                Shop(manager).RolePoolList.Contains(finality) && !Shop(manager).RolePoolList.Contains(original));
            if (!run.TryAddRole(original, 1, out var first) || !run.TryAddEquipment(350201, out var gear))
                throw new InvalidDataException("No Firefly role or equipment row.");
            var role = first.AcquiredRoles.Single();
            role.Position = 1;
            role.EquippedEquipmentUniqueIds.Add(gear.UniqueId);
            if (!run.TryAddRole(100502, 1, out var hunter)) throw new InvalidDataException("Missing Hunter.");
            hunter.AcquiredRoles.Single().Position = 2;
            if (otherBreaker)
            {
                if (!run.TryAddRole(121402, 1, out var breaker)) throw new InvalidDataException("Missing Break role.");
                breaker.AcquiredRoles.Single().Position = 3;
            }
            run.Shop.Clear();
            for (uint i = 1; i <= 3; i++)
                run.Shop.Add(new GridFightShopSlot { Index = i, RoleId = original, Star = 1, Price = 2 });
            await new HandlerGridFightBuyGoodsCsReq().OnHandle(connection, [],
                new GridFightBuyGoodsCsReq { GoodsIndexList = { 1u, 2u } }.ToByteArray());
            var offer = manager.BuildPendingAction();
            check("a real two-star merge offers the two authored choices on Firefly and blocks battle",
                offer?.TraitEffectSelectEnhanceAction is { KGHDNKONLNH: original } options &&
                options.EnhanceOptionIdList.SequenceEqual([26u, 27u]) && !run.EnterBattle());
            if (offer?.TraitEffectSelectEnhanceAction == null) continue;
            var merged = run.Roles.Single(candidate => candidate.RoleId == original);
            var queue = offer.QueuePosition;
            check("a pending Firefly keeps the merged role, queue and equipment through a snapshot",
                SnapshotProbe.CompareSessions(run, SnapshotProbe.RoundTrip(manager.Catalog, run)) == null &&
                merged.Star == 2 && merged.EquippedEquipmentUniqueIds.Contains(gear.UniqueId));
            check("a stale selection and an unrelated enhancement cannot alter Firefly",
                await Choose(queue + 1, 27) is > 0 && await Choose(queue, 1) is > 0 &&
                manager.BuildPendingAction()?.QueuePosition == queue && merged.RoleId == original && merged.Star == 2);

            var changed = choice == 27;
            var active = changed ? finality : original;
            var excluded = changed ? original : finality;
            var code = await Choose(queue, choice);
            check("the fate choice finishes its prompt and preserves position, unique ID and equipped item",
                code == 0 && connection.Updates.Any(update => update.FinishPendingActionPos == queue) &&
                manager.BuildPendingAction()?.TraitEffectSelectEnhanceAction == null &&
                merged.RoleId == active && merged.Star == (changed ? 1u : 2u) && merged.Position == 1 &&
                merged.EquippedEquipmentUniqueIds.Contains(gear.UniqueId));
            if (changed)
                check("the transformation publishes the exclusion change, role swap and current shop",
                    connection.Updates.Any(update => update.PPJFPNMIFHL?.GridFightAvatarList.Contains(original) == true) &&
                    connection.Updates.Any(update => update.UpdateRoleInfo?.UniqueId == merged.UniqueId) &&
                    connection.Updates.Any(update => update.ShopInfo != null) &&
                    run.Shop.Single(slot => !slot.SoldOut).RoleId == finality);
            check("a second answer cannot reverse the decision or replay the pending action",
                await Choose(queue, changed ? 26u : 27u) is > 0 && merged.RoleId == active &&
                manager.BuildPendingAction()?.TraitEffectSelectEnhanceAction == null);
            var identity = merged.UniqueId;
            manager.Persist();
            player = await Login(uid, connection);
            manager = player.GridFightManager ?? throw new InvalidOperationException("Missing restored GridFight.");
            run = manager.Session ?? throw new InvalidOperationException("The Firefly run was lost.");
            var shop = Shop(manager);
            check("shop, leaderboard and restored board share one unlocked form",
                shop.RolePoolList.Contains(excluded) && !shop.RolePoolList.Contains(active) &&
                manager.BuildSettleNotify(GridFightSettleReason.Victory).FinishInfo.AvatarInfo.GridFightAvatarList
                    .SequenceEqual(shop.RolePoolList) &&
                run.Roles.Single(candidate => candidate.UniqueId == identity).RoleId == active &&
                run.TryAddRole(original, 1, out var extra) && extra.AcquiredRoles.Single().RoleId == active);
            for (var refresh = 0; refresh < 24; refresh++)
            {
                run.RefreshShop(false);
                if (run.Shop.Any(slot => slot.RoleId == excluded))
                    throw new InvalidDataException("The excluded Firefly form returned to the shop.");
            }

            // An ordinary recipe with no two confirmed reverse effects must never award the Hunter craft quest.
            run.TryAddEquipment(350201, out var left);
            run.TryAddEquipment(350201, out var right);
            await new HandlerGridFightEquipCraftCsReq().OnHandle(connection, [],
                new GridFightEquipCraftCsReq { MaterialUniqueIdList = { left.UniqueId, right.UniqueId } }.ToByteArray());
            check("an ordinary craft never earns the double reverse-effect objective",
                player.QuestManager?.GetQuestProgress(7310153) == 0);

            if (!run.EnterBattle()) throw new InvalidOperationException("The resolved Firefly prompt still blocks combat.");
            var battle = GridFightBattleModule.StartBattle(player, run, manager.Catalog) ??
                throw new InvalidOperationException("Cannot start the Firefly battle.");
            var envelope = SceneBattleInfo.Parser.ParseFrom(battle.ToProto().ToByteArray());
            var trait = envelope.BattleGridFightData.GridFightTraitInfo.Single(row => row.TraitId == 200502);
            check("the combat message carries Break's active child and its own threshold, not the parent layer",
                trait.BPJKHDNBPOE == (changed ? 2005022u : 2005021u) && trait.ADONFGKMCMM == (otherBreaker ? 2u : 0u) &&
                trait.MemberList.Any(member => member.MemberRoleId == active));
            await manager.EndBattle(battle, new PVEBattleResultCsReq
            {
                EndStatus = BattleEndStatus.BattleEndWin,
                Stt = new BattleStatistics { RoundCnt = 1, GridFightStatistics = new() { ProgressPercent = 100 } }
            });
            player.BattleInstance = null;
            check("only a victory with both active Stellaron Hunters and the Finality Break sub-trait earns 7310146",
                (player.QuestManager?.GetQuestStatus(7310146) == QuestStatus.QuestFinish) == (changed && otherBreaker) &&
                player.QuestManager?.GetQuestProgress(7310153) == 0);
        }
    }
}
