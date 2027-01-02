using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.GameServer.Game.GridFight;
using March7thHoney.Proto;

static class ElationUiRegression
{
    public static void Run(Func<uint?, GridFightManager> newRun, GridFightResourceCatalog catalog,
        Action<string, bool> check)
    {
        if (catalog.CurrentSeason != 2) return;
        var manager = newRun(101);
        var run = manager.Session!;
        run.Roles.Clear();
        var members = catalog.GetRolesByTrait(GridFightSession.ElationTraitId).Take(3).ToList();
        foreach (var member in members)
        {
            run.TryAddRole(member.ID, 1, out _);
            run.Roles.Last().Position = (uint)run.Roles.Count;
        }

        HDCJJFDLHIO WireSlots()
        {
            var info = GridFightGameTraitInfo.Parser.ParseFrom(manager.BuildGameTraitInfo().ToByteArray());
            return info.GridFightTraitInfo.Single(trait => trait.TraitId == GridFightSession.ElationTraitId)
                .TraitEffectList.Single(effect => effect.EffectId == GridFightSession.ElationEffectId).IFDICIIOHHI;
        }

        var unlockedCount = (int)run.ResolveElationUnlockedSlots();
        var presetsAdded = new List<GridFightEquipmentState>();
        run.EnsureElationUnlockedPresets(presetsAdded);
        var initial = WireSlots().POJGKJENENA;
        check("Elation Aha: unlocked presets materialize with Source=11 and report equipment unique IDs",
            initial.Count == 3 &&
            presetsAdded.Count == unlockedCount &&
            presetsAdded.All(item => item.IsElationEquipment && item.Source == GridFightSession.ElationEquipmentSource) &&
            initial.Take(unlockedCount).All(slot =>
                slot.ACAPGLCONJH != 0 &&
                run.Equipments.Any(item => item.UniqueId == slot.ACAPGLCONJH &&
                                           item.EquipmentId == slot.NHLBAOGCIAN &&
                                           item.Source == GridFightSession.ElationEquipmentSource)));
        check("Elation Aha: unlock flags follow the active bond and locked slots stay unmaterialized",
            initial.Count(slot => slot.IsUnlock) == unlockedCount &&
            initial.Skip(unlockedCount).All(slot => slot.ACAPGLCONJH == 0 && slot.NHLBAOGCIAN != 0));

        var preset = run.ElationSlots[0].PresetEquipmentId;
        run.TryAddEquipment(preset, out var ordinaryMaterial, source: 1);
        var rejected = run.DressElationEquipment(ordinaryMaterial.UniqueId, out var rejectedConsumed);
        check("Elation Aha: ordinary Source=1 equipment is rejected by DressElationEquipment",
            !rejected.Success && rejectedConsumed == null &&
            run.Equipments.Any(item => item.UniqueId == ordinaryMaterial.UniqueId));

        run.TryAddEquipment(preset, out var elationMaterial, GridFightSession.ElationEquipmentSource);
        elationMaterial.IsElationEquipment = true;
        var craft = run.DressElationEquipment(elationMaterial.UniqueId, out var consumed);
        var advanced = craft.AddedEquipments.SingleOrDefault();
        check("Elation Aha: preset and dragged Elation basic equipment craft one advanced item",
            craft.Success && consumed?.UniqueId == elationMaterial.UniqueId && advanced != null &&
            advanced.IsElationEquipment && advanced.Source == GridFightSession.ElationEquipmentSource &&
            run.Equipments.All(item => item.UniqueId != elationMaterial.UniqueId));
        if (advanced == null) return;
        var craftedSlot = WireSlots().POJGKJENENA[0];
        check("Elation Aha: crafted slot sends materialized equipment unique ID matching the inventory item",
            craftedSlot.NHLBAOGCIAN == preset && craftedSlot.ACAPGLCONJH == advanced.UniqueId &&
            run.Equipments.Single(item => item.UniqueId == craftedSlot.ACAPGLCONJH).EquipmentId == advanced.EquipmentId);
        var battleEquipment = run.GetElationBattleEquipment();
        check("Elation Aha: battle equipment matches the crafted slot item",
            battleEquipment[0].EquipmentId == advanced.EquipmentId &&
            battleEquipment[0].UniqueId == craftedSlot.ACAPGLCONJH);
        var restored = SnapshotProbe.RoundTrip(catalog, run);
        check("Elation Aha: crafting survives restore",
            restored.ElationSlots[0].EquipmentUniqueId == advanced.UniqueId &&
            restored.GetElationBattleEquipment()[0].EquipmentId == advanced.EquipmentId);
    }
}
