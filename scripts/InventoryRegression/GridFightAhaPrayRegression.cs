using System.Reflection;
using March7thHoney.Data;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Avatar;
using March7thHoney.Enums.GridFight;
using March7thHoney.GameServer.Game.GridFight;
using March7thHoney.GameServer.Game.GridFight.Persistence;
using March7thHoney.Proto;
using MemoryPack;

static class GridFightAhaPrayRegression
{
    private const uint Aha4 = 151112;
    private const uint Aha5 = 151122;
    private const uint Aha7 = 151132;
    private const uint ElationRole1 = 150102;
    private const uint ElationRole2 = 150202;
    private const uint ElationRole3 = 150302;
    private const uint BasicEquipA = 350201;
    private const uint BasicEquipB = 350202;
    private const uint CraftEquipA = 35030101;
    private const uint CraftEquipB = 35030102;
    private const uint RadiantEquipA = 35040101;
    private const uint OrdinaryBasicEquip = 350299;

    private static readonly BindingFlags NonPublicInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly BindingFlags NonPublicStatic = BindingFlags.Static | BindingFlags.NonPublic;

    public static void Run(Action<string, bool> check)
    {
        var savedTables = SnapshotGameDataTables();
        try
        {
            SetupSyntheticSeasonTwoTables();
            var catalog = new GridFightResourceCatalog(new Random(42));

            RunAhaSystemChecks(catalog, check);
            RunAhaEquipmentChecks(catalog, check);
            RunPrayQuestChecks(catalog, check);
            RunSnapshotRoundTripChecks(catalog, check);
        }
        finally
        {
            savedTables();
        }
    }

    private static GridFightSession NewPreparingSession(GridFightResourceCatalog catalog)
    {
        var session = new GridFightSession(catalog, season: 2, divisionId: 1, isOverlock: false, uniqueId: 9001);
        typeof(GridFightSession).GetProperty(nameof(GridFightSession.Phase))!
            .SetValue(session, GridFightSessionPhase.Preparing);
        typeof(GridFightSession).GetProperty(nameof(GridFightSession.Gold))!
            .SetValue(session, 100u);
        session.Roles.Clear();
        return session;
    }

    private static void AddActiveElationTeam(GridFightSession session, uint count = 3)
    {
        uint[] ids = [ElationRole1, ElationRole2, ElationRole3];
        for (var i = 0; i < Math.Min(count, ids.Length); i++)
        {
            session.TryAddRole(ids[i], 1, out _);
            session.Roles.Last().Position = (uint)(i + 1);
        }
    }

    private static void AddConsumable(GridFightSession session, uint itemId, uint groupId)
    {
        session.Consumables.Add(new GridFightConsumableState { GroupId = groupId, ItemId = itemId, Count = 1 });
    }

    private static void SetElationSlots(GridFightSession session, uint p0 = BasicEquipA, uint p1 = BasicEquipB, uint p2 = BasicEquipA)
    {
        var field = typeof(GridFightSession).GetField("_elationSlots", NonPublicInstance)!;
        var list = (List<GridFightElationSlotState>)field.GetValue(session)!;
        list.Clear();
        list.Add(new GridFightElationSlotState { PresetEquipmentId = p0 });
        list.Add(new GridFightElationSlotState { PresetEquipmentId = p1 });
        list.Add(new GridFightElationSlotState { PresetEquipmentId = p2 });
    }

    private static T InvokeSession<T>(GridFightSession session, string methodName, params object[] args) =>
        (T)typeof(GridFightSession).GetMethod(methodName, NonPublicInstance)!.Invoke(session, args)!;

    private static void InvokeSessionVoid(GridFightSession session, string methodName, params object[] args) =>
        typeof(GridFightSession).GetMethod(methodName, NonPublicInstance)!.Invoke(session, args);

    private static void RunAhaSystemChecks(GridFightResourceCatalog catalog, Action<string, bool> check)
    {
        check("S2 Aha: glance chance curve matches 0/20/30/35/45%",
            GridFightSession.AhaGlanceChanceForCost(0) == 0.0 &&
            GridFightSession.AhaGlanceChanceForCost(3) == 0.20 &&
            GridFightSession.AhaGlanceChanceForCost(4) == 0.30 &&
            GridFightSession.AhaGlanceChanceForCost(5) == 0.35 &&
            GridFightSession.AhaGlanceChanceForCost(7) == 0.45);

        check("S2 Aha: special good id boundary",
            !GridFightSession.IsAhaGoods(300) && GridFightSession.IsAhaGoods(301) && GridFightSession.IsAhaGoods(466));

        var g466 = GridFightSeasonTwoTables.AhaGoods.First(r => r.Id == 466);
        var g464 = GridFightSeasonTwoTables.AhaGoods.First(r => r.Id == 464);
        var g463 = GridFightSeasonTwoTables.AhaGoods.First(r => r.Id == 463);
        var g301 = GridFightSeasonTwoTables.AhaGoods.First(r => r.Id == 301);
        check("S2 Aha: tiered special good weights keep capstones rare",
            GridFightSession.GetAhaSpecialGoodWeight(g466) == 4 &&
            GridFightSession.GetAhaSpecialGoodWeight(g464) == 8 &&
            GridFightSession.GetAhaSpecialGoodWeight(g463) == 10 &&
            GridFightSession.GetAhaSpecialGoodWeight(g301) == 100);

        var session = NewPreparingSession(catalog);
        check("S2 Aha: glance chance is 0% without a fielded Aha", session.AhaShopGlanceChance == 0.0);

        session.TryAddRole(Aha4, 1, out _);
        session.Roles[0].Position = 1;
        check("S2 Aha: glance chance is 30% with fielded 4-cost Aha", session.AhaShopGlanceChance == 0.30);

        // Special good 301 grants gold, 333 increases MaxLineupHp and heals, 335 unlocks MoonGame trait grant.
        var goldBefore = session.Gold;
        session.Shop.Clear();
        session.Shop.Add(new GridFightShopSlot { Index = 0, SpecialGoodsId = 301, Price = 1 });
        var buy301 = session.BuySpecialGoods([0]);
        check("S2 Aha: buying special good 301 charges price and pays gold",
            buy301.Count == 1 && buy301[0].Application.Success && session.Gold >= goldBefore);

        var maxHpBefore = session.MaxLineupHp;
        session.Shop.Clear();
        session.Shop.Add(new GridFightShopSlot { Index = 0, SpecialGoodsId = 333, Price = 0 });
        var buy333 = session.BuySpecialGoods([0]);
        check("S2 Aha: buying special good 333 raises max lineup HP",
            buy333.Count == 1 && buy333[0].Application.LineupHpChanged && session.MaxLineupHp > maxHpBefore);

        session.Shop.Clear();
        session.Shop.Add(new GridFightShopSlot { Index = 0, SpecialGoodsId = 335, Price = 0 });
        var buy335 = session.BuySpecialGoods([0]);
        check("S2 Aha: buying special good 335 adds MoonGame trait grant and server trait membership",
            buy335.Count == 1 &&
            session.GetAhaTraitGrants().Any(g => g.TraitId == GridFightSession.MoonGameTraitId && g.RoleIds.Contains(Aha4)) &&
            session.ResolveRoleTraitIds(session.Roles[0]).Contains(GridFightSession.MoonGameTraitId));

        session.Shop.Clear();
        session.Shop.Add(new GridFightShopSlot { Index = 0, SpecialGoodsId = 347, Price = 0 });
        var buy347 = session.BuySpecialGoods([0]);
        check("S2 Aha: buying special good 347 adds Trailblaze trait grant and server trait membership",
            buy347.Count == 1 &&
            session.GetAhaTraitGrants().Any(g => g.TraitId == GridFightSession.TrailblazeTraitId && g.RoleIds.Contains(Aha4)) &&
            session.ResolveRoleTraitIds(session.Roles[0]).Contains(GridFightSession.TrailblazeTraitId));

        // Special good 319 applies permanent damage amplification (1014) and damage reduction (1018).
        session.Shop.Clear();
        session.Shop.Add(new GridFightShopSlot { Index = 0, SpecialGoodsId = 319, Price = 0 });
        var buy319 = session.BuySpecialGoods([0]);
        var ahaProps = new Dictionary<uint, uint>();
        session.ApplyInvestmentPropertyScales(ahaProps);
        check("S2 Aha: special good 319 applies damage amp and reduction through ApplyInvestmentPropertyScales",
            buy319.Count == 1 && buy319[0].Application.Success &&
            ahaProps.GetValueOrDefault(1014u) > 0 && ahaProps.GetValueOrDefault(1018u) > 0);

        // Excluded no-op goods 313/315/316/334 must not be offered in ImplementedAhaGoods.
        var implemented = (HashSet<uint>)typeof(GridFightSession)
            .GetField("ImplementedAhaGoods", NonPublicStatic)!.GetValue(null)!;
        check("S2 Aha: unwired goods 313/315/316/334 are excluded from ImplementedAhaGoods",
            !implemented.Contains(313) && !implemented.Contains(315) &&
            !implemented.Contains(316) && !implemented.Contains(334));

        // Full-bench failure on good 338 must NOT record counter 338000u.
        var fullBench = NewPreparingSession(catalog);
        var maxBench = 13u + catalog.BenchSize + catalog.BenchOverflowSize;
        for (uint pos = 14; pos <= maxBench; pos++)
            fullBench.Roles.Add(new GridFightRoleState { UniqueId = 8000 + pos, RoleId = ElationRole1, Star = 1, Position = pos });
        fullBench.Roles.Add(new GridFightRoleState { UniqueId = 8900, RoleId = ElationRole2, Star = 1, Position = 1 });
        fullBench.Shop.Clear();
        fullBench.Shop.Add(new GridFightShopSlot { Index = 0, SpecialGoodsId = 338, Price = 0 });
        var buy338Fail = fullBench.BuySpecialGoods([0]);
        var counters = (Dictionary<uint, uint>)typeof(GridFightSession)
            .GetField("_investmentNodeCounters", NonPublicInstance)!.GetValue(fullBench)!;
        check("S2 Aha: special good 338 failure on full bench leaves 338000u unset",
            buy338Fail.Count == 0 && !counters.ContainsKey(338000u));

        // CanCopyRoleTriggerFullBenchMerge checks matching star and next-star existence.
        var starCheckSession = NewPreparingSession(catalog);
        starCheckSession.Roles.Add(new GridFightRoleState { UniqueId = 9101, RoleId = ElationRole1, Star = 1, Position = 14 });
        starCheckSession.Roles.Add(new GridFightRoleState { UniqueId = 9102, RoleId = ElationRole1, Star = 1, Position = 15 });
        check("S2 Aha: CanCopyRoleTriggerFullBenchMerge requires matching star and next star row",
            InvokeSession<bool>(starCheckSession, "CanCopyRoleTriggerFullBenchMerge", ElationRole1, 1u) &&
            !InvokeSession<bool>(starCheckSession, "CanCopyRoleTriggerFullBenchMerge", ElationRole1, 2u) &&
            !InvokeSession<bool>(starCheckSession, "CanCopyRoleTriggerFullBenchMerge", ElationRole1, 3u));

        // Aha growth absorption: 5 copies of 4-cost Aha absorb into keeper and promote to 5-cost Aha.
        var absorbSession = NewPreparingSession(catalog);
        absorbSession.TryAddRole(Aha4, 1, out _);
        var keeperUid = absorbSession.Roles[0].UniqueId;
        absorbSession.Roles[0].Position = 1;
        for (var i = 0; i < 5; i++)
        {
            absorbSession.TryAddRole(Aha4, 1, out _);
            var absorbed = absorbSession.AbsorbAhaCopies();
            if (i < 4)
                check($"S2 Aha: copy {i + 1} absorbed into growth",
                    absorbed.Absorbed.Count == 1 && absorbSession.AhaGrowth == (uint)(i + 1));
            else
                check("S2 Aha: fifth absorbed copy promotes keeper to 5-cost Aha on same unique id",
                    absorbSession.AhaGrowth == 5 &&
                    absorbSession.Roles.Count == 1 &&
                    absorbSession.Roles[0].UniqueId == keeperUid &&
                    absorbSession.Roles[0].RoleId == Aha5);
        }

        // 3-star 7-cost Aha ultra confirmation grants MoonGame & Elation membership and celebration rewards.
        var ultraSession = NewPreparingSession(catalog);
        ultraSession.Roles.Add(new GridFightRoleState { UniqueId = 500, RoleId = Aha7, Star = 3, Position = 1 });
        var changes = ultraSession.RefreshSeasonTwoTraits();
        check("S2 Aha: 3-star 7-cost Aha starts ultra pending action",
            changes.PendingStarted && ultraSession.SeasonTwoPending?.Kind == GridFightSeasonTwoPendingKind.AhaUltra);
        var finishedPos = ultraSession.ConfirmAhaUltra(ultraSession.SeasonTwoPending!.QueuePosition, out var ultraRewards);
        check("S2 Aha: confirming ultra grants rewards and MoonGame/Elation trait grants",
            finishedPos != 0 && ultraSession.AhaUltraConfirmed && ultraRewards.Success &&
            ultraRewards.AddedOrbs.Count == 2 &&
            ultraSession.GetAhaTraitGrants().Count(g =>
                g.TraitId is GridFightSession.MoonGameTraitId or GridFightSession.ElationTraitId) == 2);

        // Clara 4001 enhancement scales front/back power ratios by +100 permille per stack.
        var claraSession = NewPreparingSession(catalog);
        var claraEnhanceField = typeof(GridFightSession).GetField("_claraEnhancements", NonPublicInstance)!;
        ((List<(uint, uint)>)claraEnhanceField.GetValue(claraSession)!).Add((4001, 2));
        var claraProps = new Dictionary<uint, uint>();
        InvokeSessionVoid(claraSession, "ApplyClaraEnhancePropertyScales", claraProps,
            new GridFightRoleState { UniqueId = 1, RoleId = GridFightSession.ClaraRoleId });
        check("S2 Clara-Aha: enhancement 4001 adds +100 permille per stack to front and back power",
            claraProps[(uint)AvatarPropertyTypeEnum.ExtraFrontPowerAddedRatio1] == 200 &&
            claraProps[(uint)AvatarPropertyTypeEnum.ExtraBackPowerAddedRatio1] == 200);
    }

    private static void RunAhaEquipmentChecks(GridFightResourceCatalog catalog, Action<string, bool> check)
    {
        check("S2 AhaEquip: wire source is 11 for Aha consumables and 0 for ordinary consumables",
            GridFightSession.GetConsumableWireSource(GridFightSession.ElationEquipmentWrenchId) == 11 &&
            GridFightSession.GetConsumableWireSource(GridFightSession.ElationEquipmentFurnaceId) == 11 &&
            GridFightSession.GetConsumableWireSource(GridFightSession.ElationEquipmentPrivilegeCardId) == 11 &&
            GridFightSession.GetConsumableWireSource(350106) == 0);

        var session = NewPreparingSession(catalog);
        SetElationSlots(session);
        AddActiveElationTeam(session, 3);
        var addedPresets = new List<GridFightEquipmentState>();
        session.EnsureElationUnlockedPresets(addedPresets);
        check("S2 AhaEquip: unlocked Elation presets materialize with Elation identity",
            addedPresets.Count == 3 &&
            addedPresets.All(p => p.IsElationEquipment &&
                                  p.Source == GridFightSession.ElationEquipmentSource &&
                                  session.IsEquipmentOnAha(p.UniqueId)) &&
            session.ElationSlots.All(slot => slot.PresetGranted));

        // Base-price selling: on Aha slot without 340401 cannot be sold.
        var slotPreset = addedPresets[0];
        check("S2 AhaEquip: item on Aha slot has 0 sell price without augment 340401",
            session.GetEquipmentSellPrice(slotPreset) == 0 && session.RecycleEquipment(slotPreset.UniqueId) == null);

        // Ordinary DressEquipment rejects Elation equipment without 340401.
        check("S2 AhaEquip: ordinary DressEquipment blocks Elation item without augment 340401",
            !session.DressEquipment(session.Roles[0].UniqueId, slotPreset.UniqueId).Success);

        // Craft an Aha item in slot 0 via DressElationEquipment (BasicEquipA + BasicEquipA -> CraftEquipA).
        session.TryAddEquipment(BasicEquipA, out var dragMat, GridFightSession.ElationEquipmentSource);
        dragMat.IsElationEquipment = true;
        var dressCraft = session.DressElationEquipment(dragMat.UniqueId, out var consumed);
        var crafted = dressCraft.AddedEquipments.SingleOrDefault();
        check("S2 AhaEquip: DressElationEquipment combines basic preset and dragged item into craftable item",
            dressCraft.Success && consumed?.UniqueId == dragMat.UniqueId && crafted != null &&
            crafted.EquipmentId == CraftEquipA && crafted.IsElationEquipment &&
            session.ElationSlots[0].EquipmentUniqueId == crafted.UniqueId);

        // CraftEquipment refuses mixing Elation and non-Elation materials.
        session.TryAddEquipment(BasicEquipA, out var elationBagMat, GridFightSession.ElationEquipmentSource);
        elationBagMat.IsElationEquipment = true;
        session.TryAddEquipment(BasicEquipA, out var ordinaryBagMat, source: 1);
        check("S2 AhaEquip: CraftEquipment rejects mixing Elation and non-Elation equipment",
            !session.CraftEquipment(CraftEquipA, [elationBagMat.UniqueId, ordinaryBagMat.UniqueId],
                GridFightEquipCraftSource.KgridFightEquipCraftSourceManual, 0).Success);

        // Privilege card upgrades CraftEquipA -> RadiantEquipA in place on the Aha slot.
        AddConsumable(session, GridFightSession.ElationEquipmentPrivilegeCardId, groupId: 7001);
        var upgradeRes = session.UseElationEquipmentPrivilegeCard(7001, crafted!.UniqueId);
        var radiant = upgradeRes.AddedEquipments.SingleOrDefault();
        check("S2 AhaEquip: privilege card upgrades craftable Aha slot item to radiant",
            upgradeRes.Success && radiant != null && radiant.EquipmentId == RadiantEquipA &&
            radiant.IsElationEquipment && session.ElationSlots[0].EquipmentUniqueId == radiant.UniqueId);

        // Privilege card must refuse upgrading a Worn item if the Radiant target violates DressRuleUnique.
        var uniqueSession = NewPreparingSession(catalog);
        AddActiveElationTeam(uniqueSession, 1);
        uniqueSession.ActiveInvestmentIds.Add(340401);
        var prevDressRule = GameData.GridFightEquipmentData[RadiantEquipA].DressRule;
        try
        {
            GameData.GridFightEquipmentData[RadiantEquipA].DressRule = GridFightEquipDressTypeEnum.DressRuleUnique;
            uniqueSession.TryAddEquipment(RadiantEquipA, out var existingRadiant, GridFightSession.ElationEquipmentSource);
            existingRadiant.IsElationEquipment = true;
            uniqueSession.Roles[0].EquippedEquipmentUniqueIds.Add(existingRadiant.UniqueId);
            uniqueSession.TryAddEquipment(CraftEquipA, out var wornCraft, GridFightSession.ElationEquipmentSource);
            wornCraft.IsElationEquipment = true;
            uniqueSession.Roles[0].EquippedEquipmentUniqueIds.Add(wornCraft.UniqueId);
            AddConsumable(uniqueSession, GridFightSession.ElationEquipmentPrivilegeCardId, groupId: 7099);
            var blockedUpgrade = uniqueSession.UseElationEquipmentPrivilegeCard(7099, wornCraft.UniqueId);
            check("S2 AhaEquip: privilege card refuses worn upgrade violating DressRuleUnique",
                !blockedUpgrade.Success && uniqueSession.Consumables.Any(c => c.GroupId == 7099));
        }
        finally
        {
            GameData.GridFightEquipmentData[RadiantEquipA].DressRule = prevDressRule;
        }

        // Wrench detaches Aha slot item into bag, keeping Elation identity.
        AddConsumable(session, GridFightSession.ElationEquipmentWrenchId, groupId: 7002);
        var wrenchRes = session.UseElationEquipmentWrench(7002);
        check("S2 AhaEquip: wrench detaches Aha slot item into bag with Elation identity preserved",
            wrenchRes.Success && wrenchRes.UpdatedEquipments.Count == 3 &&
            !session.IsEquipmentOnAha(radiant!.UniqueId) &&
            radiant.IsElationEquipment &&
            wrenchRes.UpdatedEquipments.All(item => item.IsElationEquipment && !session.IsEquipmentOnAha(item.UniqueId)));

        // Base-price selling once in bag (Basic=1, Radiant=4). Ordinary item = 0 without 304701.
        check("S2 AhaEquip: bag Elation items sell at base price; ordinary item cannot sell without 304701",
            session.GetEquipmentSellPrice(elationBagMat) == 1 &&
            session.GetEquipmentSellPrice(radiant!) == 4 &&
            session.GetEquipmentSellPrice(ordinaryBagMat) == 0);

        var goldBeforeSell = session.Gold;
        var sale = session.RecycleEquipment(radiant!.UniqueId);
        check("S2 AhaEquip: RecycleEquipment sells detached Radiant Aha item for 4 gold",
            sale != null && session.Gold == goldBeforeSell + 4 &&
            session.Equipments.All(item => item.UniqueId != radiant.UniqueId));

        // With augment 340401, Aha slot items can be sold directly with +2 bonus gold.
        session.TryAddEquipment(BasicEquipA, out var elationForSlot, GridFightSession.ElationEquipmentSource);
        elationForSlot.IsElationEquipment = true;
        session.DressElationEquipment(elationForSlot.UniqueId, out _);
        session.ActiveInvestmentIds.Add(340401);
        var goldBeforeAugSell = session.Gold;
        check("S2 AhaEquip: augment 340401 unlocks direct Aha slot selling with +2 gold",
            session.GetEquipmentSellPrice(elationForSlot) == 3 &&
            session.RecycleEquipment(elationForSlot.UniqueId) != null &&
            session.Gold == goldBeforeAugSell + 3 &&
            session.ElationSlots[0].EquipmentUniqueId == 0);

        // With augment 304701, ordinary equipment sells at base price (1 gold for basic).
        session.ActiveInvestmentIds.Add(304701);
        check("S2 AhaEquip: augment 304701 allows selling ordinary basic equipment at base price",
            session.GetEquipmentSellPrice(ordinaryBagMat) == 1);

        // Furnace reforge opens ElationReforge pending and replaces target atomically.
        AddConsumable(session, GridFightSession.ElationEquipmentFurnaceId, groupId: 7003);
        session.TryAddEquipment(CraftEquipA, out var reforgeTarget, GridFightSession.ElationEquipmentSource);
        reforgeTarget.IsElationEquipment = true;
        var furnaceStart = session.UseElationEquipmentFurnace(7003, reforgeTarget.UniqueId);
        check("S2 AhaEquip: furnace opens ElationReforge pending action",
            furnaceStart.Success && furnaceStart.ElationReforgeStarted &&
            session.SeasonTwoPending?.Kind == GridFightSeasonTwoPendingKind.ElationReforge &&
            session.SeasonTwoPending.Options.Count > 0);
        var chosenId = session.SeasonTwoPending!.Options[0];
        var reforgeDone = session.CompleteElationEquipmentReforge(
            session.SeasonTwoPending.QueuePosition, chosenId, out var reforgeFinished);
        check("S2 AhaEquip: completing reforge replaces target item with chosen Elation equipment",
            reforgeDone.Success && reforgeFinished != 0 &&
            reforgeDone.AddedEquipments.Single().EquipmentId == chosenId &&
            reforgeDone.AddedEquipments.Single().IsElationEquipment &&
            session.Equipments.All(item => item.UniqueId != reforgeTarget.UniqueId));

        // Aha Delight (240901) recommendation picker and bonus property.
        var delightSession = NewPreparingSession(catalog);
        SetElationSlots(delightSession);
        AddActiveElationTeam(delightSession, 3);
        delightSession.ActiveInvestmentIds.Add(GridFightSession.AhaDelightAugmentId);
        InvokeSessionVoid(delightSession, "ScheduleAhaDelightEquipmentChoice");
        var flushed = InvokeSession<bool>(delightSession, "TryFlushDeferredAhaDelightChoice");
        check("S2 AhaEquip: Aha Delight (240901) opens recommendation choice and grants damage bonus",
            flushed && delightSession.EquipmentRecommendation != null &&
            delightSession.GetElationAdditionalProperties()
                .GetValueOrDefault((uint)AvatarPropertyTypeEnum.ExtraAllDamageTypeAddedRatio1) == 400);
        var pickedPreset = delightSession.EquipmentRecommendation!.EquipmentIds[0];
        var delightSelect = delightSession.SelectRecommendedEquipment(
            delightSession.EquipmentRecommendation.QueuePosition, pickedPreset);
        check("S2 AhaEquip: completing Aha Delight aligns all Elation preset slots",
            delightSelect.Success && delightSelect.AhaDelightApplication != null &&
            delightSession.ElationSlots.All(slot => slot.PresetEquipmentId == pickedPreset));

        // Elation shop purchase path.
        var shopSession = NewPreparingSession(catalog);
        shopSession.Shop.Clear();
        shopSession.Shop.Add(new GridFightShopSlot
        {
            Index = 0,
            ElationItemId = BasicEquipA,
            ElationGoodsId = GridFightSession.ElationEquipmentGoodsId,
            Price = GridFightSession.ElationBasicEquipmentPrice,
        });
        var bought = shopSession.BuyElationEquipment([0]);
        check("S2 AhaEquip: buying Elation shop good deducts gold and grants Elation equipment",
            bought.Count == 1 && bought[0].Application.Success &&
            bought[0].Application.AddedEquipments.Single().IsElationEquipment &&
            shopSession.Shop[0].SoldOut);
    }

    private static void RunPrayQuestChecks(GridFightResourceCatalog catalog, Action<string, bool> check)
    {
        check("S2 PrayQuest: bonfire commission quest id and orb resolution",
            GridFightSession.ResolveBonfireCommissionQuestId(10800402, 4) == 10800404 &&
            GridFightSession.ResolveBonfireCommissionQuestId(10800502, 9) == 10800509 &&
            GridFightSession.ResolveBonfireCommissionRewardOrbId(10800402) == 203 &&
            GridFightSession.ResolveBonfireCommissionRewardOrbId(10800502) == 204);

        var session = NewPreparingSession(catalog);
        check("S2 PrayQuest: unsupported quest and meta-quest with unsupported children are refused",
            !InvokeSession<bool>(session, "AcceptPrayQuest", 7320009u) &&
            !InvokeSession<bool>(session, "AcceptPrayQuest", 7330040u) &&
            session.PrayQuests.Count == 0);

        // Backtrack quest 10800102 (gold >= 50) completes immediately on accept when gold is 100.
        var acceptedGold = InvokeSession<bool>(session, "AcceptPrayQuest", 10800102u);
        var qGold = session.PrayQuests.Single(q => q.QuestId == 10800102);
        check("S2 PrayQuest: backtrack gold quest completes immediately on accept and grants reward orb",
            acceptedGold && qGold.Status == 2 && qGold.Progress == qGold.TargetProgress && session.Orbs.Count == 1);

        // Shop refresh quest 10800105 (10 refreshes).
        var acceptedRefresh = InvokeSession<bool>(session, "AcceptPrayQuest", 10800105u);
        for (var i = 0; i < 9; i++) InvokeSessionVoid(session, "NotifyPrayQuestsShopRefresh");
        var qRefresh = session.PrayQuests.Single(q => q.QuestId == 10800105);
        check("S2 PrayQuest: shop refresh quest tracks incremental progress",
            acceptedRefresh && qRefresh.Status == 1 && qRefresh.Progress == 9);
        InvokeSessionVoid(session, "NotifyPrayQuestsShopRefresh");
        check("S2 PrayQuest: shop refresh quest completes at target and pays orb",
            qRefresh.Status == 2 && qRefresh.Progress == 10 && session.Orbs.Count == 2);

        // Perfect-win streak quest 10800409 (4 consecutive perfect wins).
        InvokeSession<bool>(session, "AcceptPrayQuest", 10800409u);
        var qStreak = session.PrayQuests.Single(q => q.QuestId == 10800409);
        InvokeSessionVoid(session, "NotifyPrayQuestsBattleResolved", false, true, GridFightNodeTypeEnum.CampMonster, 0u);
        InvokeSessionVoid(session, "NotifyPrayQuestsBattleResolved", false, true, GridFightNodeTypeEnum.CampMonster, 0u);
        InvokeSessionVoid(session, "NotifyPrayQuestsBattleResolved", false, false, GridFightNodeTypeEnum.CampMonster, 0u);
        check("S2 PrayQuest: non-perfect win resets perfect-win streak quest",
            qStreak.Status == 1 && qStreak.Progress == 0);
        for (var i = 0; i < 4; i++)
            InvokeSessionVoid(session, "NotifyPrayQuestsBattleResolved", false, true, GridFightNodeTypeEnum.CampMonster, 0u);
        check("S2 PrayQuest: four consecutive perfect wins complete streak quest",
            qStreak.Status == 2 && qStreak.Progress == 4 && session.Orbs.Count == 3);

        // Ordering: newest finished quest must appear first.
        var orderMethod = typeof(GridFightManager).GetMethod("BuildOrderedSettlePrayQuests", NonPublicStatic)!;
        var ordered = ((IEnumerable<AFCBKJEFKPG>)orderMethod.Invoke(null, [session])!).ToList();
        check("S2 PrayQuest: settle ordering puts newest finished quest first",
            ordered.Count == 3 && ordered[0].Id == 10800409 && ordered[0].MHBFIGLMLFG);
    }

    private static void RunSnapshotRoundTripChecks(GridFightResourceCatalog catalog, Action<string, bool> check)
    {
        var session = NewPreparingSession(catalog);
        SetElationSlots(session);
        AddActiveElationTeam(session, 3);
        session.TryAddEquipment(BasicEquipA, out var elationItem, GridFightSession.ElationEquipmentSource);
        elationItem.IsElationEquipment = true;
        session.DressElationEquipment(elationItem.UniqueId, out _);
        session.Shop.Clear();
        session.Shop.Add(new GridFightShopSlot
        {
            Index = 0,
            ElationItemId = BasicEquipB,
            ElationGoodsId = GridFightSession.ElationEquipmentGoodsId,
            Price = 6,
        });
        session.Shop.Add(new GridFightShopSlot { Index = 1, SpecialGoodsId = 335, Price = 0 });
        session.BuySpecialGoods([1]);
        InvokeSession<bool>(session, "AcceptPrayQuest", 10800105u);
        InvokeSessionVoid(session, "NotifyPrayQuestsShopRefresh");
        InvokeSessionVoid(session, "NotifyPrayQuestsShopRefresh");

        var bytes = MemoryPackSerializer.Serialize(session.CaptureSnapshot());
        var restored = GridFightSession.Restore(catalog, MemoryPackSerializer.Deserialize<GridFightRunSnapshot>(bytes)!);
        check("S2 Snapshot: round-trip preserves Aha traits, Elation shop/equipment, and Pray Quests",
            restored.PrayQuests.Single(q => q.QuestId == 10800105).Progress == 2 &&
            restored.Shop[0].ElationItemId == BasicEquipB &&
            restored.Shop[0].ElationGoodsId == GridFightSession.ElationEquipmentGoodsId &&
            restored.ElationSlots[0].PresetGranted &&
            restored.Equipments.Any(e => e.IsElationEquipment && e.Source == GridFightSession.ElationEquipmentSource));

        // Legacy snapshot compatibility: Extension == null must restore cleanly with empty defaults.
        var legacy = session.CaptureSnapshot();
        legacy.Extension = null;
        var legacyBytes = MemoryPackSerializer.Serialize(legacy);
        var restoredLegacy = GridFightSession.Restore(catalog, MemoryPackSerializer.Deserialize<GridFightRunSnapshot>(legacyBytes)!);
        check("S2 Snapshot: legacy save with null Extension restores cleanly without errors",
            restoredLegacy.PrayQuests.Count == 0 && restoredLegacy.ElationReforgeTarget == 0);
    }

    private static Action SnapshotGameDataTables()
    {
        var constValues = new Dictionary<string, GridFightDynamicValue>(GameData.GridFightConstValueData);
        var seasonModules = GameData.GridFightSeasonModuleData.ToDictionary(p => p.Key, p => p.Value);
        var divisionInfo = new Dictionary<uint, GridFightDivisionInfoExcel>(GameData.GridFightDivisionInfoData);
        var divisionStage = new Dictionary<uint, GridFightDivisionStageExcel>(GameData.GridFightDivisionStageData);
        var bossProfiles = GameData.GridFightRewardRulesConfig.BossNodeProfiles.ToDictionary(p => p.Key, p => p.Value);
        var nodeTemplates = new Dictionary<uint, GridFightNodeTemplateExcel>(GameData.GridFightNodeTemplateData);
        var stageRoutes = GameData.GridFightStageRouteData.ToDictionary(
            pair => pair.Key, pair => new Dictionary<uint, GridFightStageRouteExcel>(pair.Value));
        var tutorialNodes = GameData.GridFightTutorialStageNodeData.ToList();
        var monsters = new Dictionary<uint, GridFightMonsterExcel>(GameData.GridFightMonsterData);
        var camps = new Dictionary<uint, GridFightCampExcel>(GameData.GridFightCampData);
        var playerLevels = new Dictionary<uint, GridFightPlayerLevelExcel>(GameData.GridFightPlayerLevelData);
        var roleBasics = new Dictionary<uint, GridFightRoleBasicInfoExcel>(GameData.GridFightRoleBasicInfoData);
        var roleStars = new Dictionary<uint, GridFightRoleStarExcel>(GameData.GridFightRoleStarData);
        var traitParams = GameData.GridFightTraitEffectLayerPaData.ToDictionary(
            pair => pair.Key, pair => new Dictionary<uint, GridFightTraitEffectLayerPaExcel>(pair.Value));
        var traitLayers = GameData.GridFightTraitLayerData.ToDictionary(
            pair => pair.Key, pair => new Dictionary<uint, GridFightTraitLayerExcel>(pair.Value));
        var equipments = new Dictionary<uint, GridFightEquipmentExcel>(GameData.GridFightEquipmentData);
        var seasonItems = GameData.GridFightSeasonItemData.ToDictionary(
            pair => pair.Key, pair => pair.Value.ToList());
        var crafts = new Dictionary<uint, GridFightCraftConfigExcel>(GameData.GridFightCraftConfigData);
        var seasonCrafts = GameData.GridFightSeasonCraftData.ToDictionary(
            pair => pair.Key, pair => pair.Value.ToList());
        var upgrades = new Dictionary<uint, GridFightEquipUpgradeExcel>(GameData.GridFightEquipUpgradeData);
        var consumables = new Dictionary<uint, GridFightConsumablesExcel>(GameData.GridFightConsumablesData);
        var orbs = new Dictionary<uint, GridFightOrbExcel>(GameData.GridFightOrbData);

        return () =>
        {
            void ReplaceDict<TKey, TValue>(Dictionary<TKey, TValue> target, Dictionary<TKey, TValue> source)
                where TKey : notnull
            {
                target.Clear();
                foreach (var (key, value) in source) target[key] = value;
            }

            ReplaceDict(GameData.GridFightConstValueData, constValues);
            ReplaceDict(GameData.GridFightSeasonModuleData, seasonModules);
            ReplaceDict(GameData.GridFightDivisionInfoData, divisionInfo);
            ReplaceDict(GameData.GridFightDivisionStageData, divisionStage);
            ReplaceDict(GameData.GridFightRewardRulesConfig.BossNodeProfiles, bossProfiles);
            ReplaceDict(GameData.GridFightNodeTemplateData, nodeTemplates);
            ReplaceDict(GameData.GridFightStageRouteData, stageRoutes);
            GameData.GridFightTutorialStageNodeData.Clear();
            GameData.GridFightTutorialStageNodeData.AddRange(tutorialNodes);
            ReplaceDict(GameData.GridFightMonsterData, monsters);
            ReplaceDict(GameData.GridFightCampData, camps);
            ReplaceDict(GameData.GridFightPlayerLevelData, playerLevels);
            ReplaceDict(GameData.GridFightRoleBasicInfoData, roleBasics);
            ReplaceDict(GameData.GridFightRoleStarData, roleStars);
            ReplaceDict(GameData.GridFightTraitEffectLayerPaData, traitParams);
            ReplaceDict(GameData.GridFightTraitLayerData, traitLayers);
            ReplaceDict(GameData.GridFightEquipmentData, equipments);
            ReplaceDict(GameData.GridFightSeasonItemData, seasonItems);
            ReplaceDict(GameData.GridFightCraftConfigData, crafts);
            ReplaceDict(GameData.GridFightSeasonCraftData, seasonCrafts);
            ReplaceDict(GameData.GridFightEquipUpgradeData, upgrades);
            ReplaceDict(GameData.GridFightConsumablesData, consumables);
            ReplaceDict(GameData.GridFightOrbData, orbs);
        };
    }

    private static void SetupSyntheticSeasonTwoTables()
    {
        void SetConstInt(string key, long value) =>
            GameData.GridFightConstValueData[key] = new GridFightDynamicValue { IntValue = value };

        void SetConstList(string key, params long[] values) =>
            GameData.GridFightConstValueData[key] = new GridFightDynamicValue
            {
                ArrayValue = values.Select(v => new GridFightDynamicValue { IntValue = v }).ToList(),
            };

        SetConstInt("GridFight_Season_ID", 2);
        SetConstInt("GridFight_Sub_Season_ID", 1);
        SetConstList("GridFight_Aha_No_Star_Role_IDList", 151112, 151122);
        SetConstList("GridFight_SevenPriceRoleIdList", 151132);
        SetConstList("GridFight_InitialExceptRoleIdList");
        SetConstInt("GridFight_InitRandomBonusPool", 1);
        SetConstList("GridFight_TutorialStageList");
        SetConstInt("GridFight_FirstPlay_StageRouteID", 9999);
        SetConstInt("GridFight_LotteryShopStartLevel", 1);
        SetConstInt("GridFight_InitGlobalPlayerHP", 100);
        SetConstInt("GridFight_GainExpWhenWaveEnd", 2);
        SetConstInt("GridFight_BaseSupplyRoleNum", 3);
        SetConstInt("GridFight_Bench_AvatarNum", 10);
        SetConstInt("GridFight_Bench_OverFlow_AvatarNum", 5);
        SetConstInt("GridFight_Back_AvatarInitialNum", 2);
        SetConstInt("GridFight_DepositPerInterest", 10);
        SetConstInt("GridFight_GainInterestMax", 5);
        SetConstInt("GridFight_ExtraSeasonExp_Limit", 1000);
        SetConstInt("GridFight_LotteryRefreshGold", 2);
        SetConstInt("GridFight_LevelUpGold", 4);
        SetConstInt("GridFight_LevelUpExp", 4);
        SetConstInt("GridFight_DefaultPlayerLevelMax", 10);

        GameData.GridFightSeasonModuleData[1] = new GridFightSeasonModuleExcel
        {
            SeasonID = 2,
            SubSeasonID = 1,
            ActivityModuleID = 7110601,
        };
        GameData.GridFightDivisionInfoData[1] = new GridFightDivisionInfoExcel
        {
            ID = 1,
            SeasonID = 2,
            Progress = 1,
        };
        GameData.GridFightDivisionInfoData[2] = new GridFightDivisionInfoExcel
        {
            ID = 2,
            SeasonID = 2,
            Progress = 2,
        };
        GameData.GridFightDivisionStageData[1] = new GridFightDivisionStageExcel
        {
            AffixChooseNumList = [],
        };
        GameData.GridFightRewardRulesConfig.BossNodeProfiles[10] = new() { MonsterTier = 5 };
        GameData.GridFightNodeTemplateData[1] = new GridFightNodeTemplateExcel
        {
            NodeTemplateID = 1,
            StageID = 1,
            NodeType = GridFightNodeTypeEnum.Supply,
            BasicGoldRewardNum = 5,
            PenaltyBonusRuleID = 1,
            ParamList = [],
        };
        GameData.GridFightNodeTemplateData[2] = new GridFightNodeTemplateExcel
        {
            NodeTemplateID = 2,
            StageID = 2,
            NodeType = GridFightNodeTypeEnum.Boss,
            BasicGoldRewardNum = 10,
            PenaltyBonusRuleID = 1,
            ParamList = [10],
        };
        GameData.GridFightNodeTemplateData[3] = new GridFightNodeTemplateExcel
        {
            NodeTemplateID = 3,
            StageID = 3,
            NodeType = GridFightNodeTypeEnum.Monster,
            BasicGoldRewardNum = 5,
            PenaltyBonusRuleID = 1,
            ParamList = [100],
        };
        GameData.GridFightStageRouteData[2100] = new Dictionary<uint, GridFightStageRouteExcel>
        {
            [1] = new() { ID = 2100, ChapterID = 1, SectionID = 1, NodeTemplateID = 1 },
            [2] = new() { ID = 2100, ChapterID = 1, SectionID = 2, NodeTemplateID = 3 },
            [3] = new() { ID = 2100, ChapterID = 1, SectionID = 3, NodeTemplateID = 2 },
        };
        GameData.GridFightTutorialStageNodeData.Add(new GridFightTutorialStageNodeExcel
        {
            DivisionID = 1,
            Unlock = 1,
            UnlockTutorialTask = 1,
        });
        GameData.GridFightMonsterData[1001] = new GridFightMonsterExcel { MonsterID = 1001, MonsterTier = 2 };
        GameData.GridFightMonsterData[1002] = new GridFightMonsterExcel { MonsterID = 1002, MonsterTier = 5 };
        GameData.GridFightCampData[1] = new GridFightCampExcel
        {
            ID = 1,
            IfRandomEnabled = 1,
            MonsterList = [1001, 1002],
        };
        GameData.GridFightCampData[2] = new GridFightCampExcel
        {
            ID = 2,
            IfRandomEnabled = 0,
            InitialRandomCode = 1,
            MonsterList = [1001],
        };
        GameData.GridFightPlayerLevelData[1] = new GridFightPlayerLevelExcel
        {
            PlayerLevel = 1,
            LevelUpExp = 4,
            Rarity1Weight = 100,
        };
        GameData.GridFightPlayerLevelData[2] = new GridFightPlayerLevelExcel
        {
            PlayerLevel = 2,
            LevelUpExp = 0,
            Rarity3Weight = 100,
        };

        void AddRole(uint id, uint avatarId, uint rarity, uint[] traits)
        {
            GameData.GridFightRoleBasicInfoData[id] = new GridFightRoleBasicInfoExcel
            {
                ID = id,
                AvatarID = avatarId,
                SeasonID = 2,
                Rarity = rarity,
                IsInPool = true,
                TraitList = traits.ToList(),
            };
            for (uint star = 1; star <= 3; star++)
                GameData.GridFightRoleStarData[id << 4 | star] = new GridFightRoleStarExcel { ID = id, Star = star };
        }

        AddRole(ElationRole1, 1501, 1, [GridFightSession.ElationTraitId]);
        AddRole(ElationRole2, 1502, 2, [GridFightSession.ElationTraitId]);
        AddRole(ElationRole3, 1503, 3, [GridFightSession.ElationTraitId]);
        AddRole(Aha4, 1511, 4, [GridFightSession.AhaTraitId, GridFightSession.ElationTraitId]);
        AddRole(Aha5, 1511, 5, [GridFightSession.AhaTraitId, GridFightSession.ElationTraitId]);
        AddRole(Aha7, 1511, 7, [GridFightSession.AhaTraitId, GridFightSession.ElationTraitId]);

        GameData.GridFightTraitEffectLayerPaData[GridFightSession.ElationEffectId] = new Dictionary<uint, GridFightTraitEffectLayerPaExcel>
        {
            [1] = new() { ID = GridFightSession.ElationEffectId, Layer = 1, EffectParamList = [new() { Value = 1 }] },
            [2] = new() { ID = GridFightSession.ElationEffectId, Layer = 2, EffectParamList = [new() { Value = 2 }] },
            [3] = new() { ID = GridFightSession.ElationEffectId, Layer = 3, EffectParamList = [new() { Value = 3 }] },
        };
        GameData.GridFightTraitLayerData[GridFightSession.ElationTraitId] = new Dictionary<uint, GridFightTraitLayerExcel>
        {
            [1] = new() { TraitID = GridFightSession.ElationTraitId, Layer = 1 },
            [2] = new() { TraitID = GridFightSession.ElationTraitId, Layer = 2 },
            [3] = new() { TraitID = GridFightSession.ElationTraitId, Layer = 3 },
        };

        void AddEquip(uint id, GridFightEquipCategoryEnum category) =>
            GameData.GridFightEquipmentData[id] = new GridFightEquipmentExcel
            {
                ID = id,
                EquipCategory = category,
                EquipType = GridFightEquipmentTypeEnum.Normal,
                DressRule = GridFightEquipDressTypeEnum.DressRuleNotUnique,
            };

        AddEquip(BasicEquipA, GridFightEquipCategoryEnum.Basic);
        AddEquip(BasicEquipB, GridFightEquipCategoryEnum.Basic);
        AddEquip(OrdinaryBasicEquip, GridFightEquipCategoryEnum.Basic);
        AddEquip(CraftEquipA, GridFightEquipCategoryEnum.Craftable);
        AddEquip(CraftEquipB, GridFightEquipCategoryEnum.Craftable);
        AddEquip(RadiantEquipA, GridFightEquipCategoryEnum.Radiant);
        foreach (var eid in new[] { BasicEquipA, BasicEquipB, OrdinaryBasicEquip, CraftEquipA, CraftEquipB, RadiantEquipA })
            GameData.GridFightSeasonItemData[eid] = [2];
        GameData.GridFightCraftConfigData[1] = new GridFightCraftConfigExcel
        {
            CraftID = 1,
            CraftEquipID = CraftEquipA,
            CostEquipList = [BasicEquipA, BasicEquipA],
        };
        GameData.GridFightSeasonCraftData[1] = [2];
        GameData.GridFightEquipUpgradeData[CraftEquipA] = new GridFightEquipUpgradeExcel
        {
            PreID = CraftEquipA,
            UpgradeID = RadiantEquipA,
        };

        foreach (var cid in new[] { GridFightSession.ElationEquipmentWrenchId, GridFightSession.ElationEquipmentFurnaceId,
                     GridFightSession.ElationEquipmentPrivilegeCardId, 350106u, 350111u })
            GameData.GridFightConsumablesData[cid] = new GridFightConsumablesExcel { ID = cid, IfConsume = true };

        foreach (var oid in new[] { 203u, 204u, 121009u, 123296u, 123297u, 123298u, 123299u })
            GameData.GridFightOrbData[oid] = new GridFightOrbExcel { OrbID = oid };
    }
}
