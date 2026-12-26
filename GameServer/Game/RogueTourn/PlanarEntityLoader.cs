using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.GameServer.Game.Scene;
using March7thHoney.GameServer.Game.Scene.Entity;

namespace March7thHoney.GameServer.Game.RogueTourn;

/// <summary>The extraction arena uses the authored boss slot, independent of any active DU room.</summary>
internal sealed class PlanarEntityLoader(SceneInstance scene, PlanarStage stage) : SceneEntityLoader(scene)
{
    public override bool PersistsPropState => false;
    public override ValueTask SyncEntity() => ValueTask.CompletedTask;

    public override async ValueTask LoadEntity()
    {
        if (Scene.IsLoaded) return;
        var rules = GameData.PlanarOrnaments;
        if (Scene.FloorInfo?.Groups.GetValueOrDefault(rules.MonsterGroup) is not { } group ||
            group.MonsterList.FirstOrDefault(m => m.ID == rules.MonsterSlot && !m.IsDelete && !m.IsClientOnly) is not { } slot ||
            !GameData.NpcMonsterDataData.TryGetValue(stage.Fight.Monster, out var monster)) return;
        LoadGroups.Add(group.Id);
        Scene.Groups.Add(group.Id);
        var actor = new EntityMonster(Scene, slot.ToPositionProto(), slot.ToRotationProto(), group.Id,
            slot.ID, monster, slot) { EventId = stage.Event, CustomStageId = stage.Event };
        await Scene.AddEntity(actor, false);
        Scene.IsLoaded = true;
    }
}
