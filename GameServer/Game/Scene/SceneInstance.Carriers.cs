using March7thHoney.Data;
using March7thHoney.Data.Config.Scene;
using March7thHoney.Data.Custom;
using March7thHoney.Data.Excel;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Scene.Entity;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Scene;

public partial class SceneInstance
{
    // The formation that the loaded entities currently stand in.
    private int? _formation;

    /// <summary>Turns the authored pose of an entity of a carried group into the pose the client expects.</summary>
    public (Position Position, Position Rotation) PlaceInGroup(int groupId, Position position, Position rotation)
    {
        if (!GameData.GroupCarriers.Floors.TryGetValue(FloorId, out var floor)) return (position, rotation);
        SyncCarriers();
        return floor.Find(groupId, _formation ?? 0) is { } pose
            ? (pose.ToWorld(position), pose.TurnToWorld(rotation))
            : (position, rotation);
    }

    /// <summary>The same for an anchor, which can belong to a floor whose scene does not exist yet.</summary>
    public static (Position Position, Position Rotation) PlaceAnchor(PlayerInstance player, int planeId, FloorInfo floor,
        AnchorInfo anchor)
    {
        var position = anchor.ToPositionProto();
        var rotation = anchor.ToRotationProto();
        if (!GameData.GroupCarriers.Floors.TryGetValue(floor.FloorID, out var carriers) ||
            !GameData.MazePlaneData.TryGetValue(planeId, out var plane)) return (position, rotation);
        var groupId = floor.Groups.FirstOrDefault(group => group.Value.AnchorList.Contains(anchor)).Key;
        return carriers.Find(groupId, CurrentFormation(player, plane, floor, carriers)) is { } pose
            ? (pose.ToWorld(position), pose.TurnToWorld(rotation))
            : (position, rotation);
    }

    // The carriers move at once when the saved value changes. Their entities move with them, and an entity that
    // left its authored spot keeps its place on the deck.
    private void SyncCarriers()
    {
        if (FloorInfo == null || !GameData.GroupCarriers.Floors.TryGetValue(FloorId, out var floor)) return;
        var next = CurrentFormation(Player, Excel, FloorInfo, floor);
        var previous = _formation;
        if (previous == next) return;
        _formation = next;
        if (previous is not { } last) return;

        foreach (var entity in Entities.Values)
        {
            if (floor.Find(entity.GroupId, last) is not { } from || floor.Find(entity.GroupId, next) is not { } to)
                continue;
            switch (entity)
            {
                case EntityMonster monster:
                    monster.Position = to.ToWorld(from.ToLocal(monster.Position));
                    monster.Rotation = to.TurnToWorld(from.TurnToLocal(monster.Rotation));
                    break;
                case EntityProp prop:
                    prop.Position = to.ToWorld(from.ToLocal(prop.Position));
                    prop.Rotation = to.TurnToWorld(from.TurnToLocal(prop.Rotation));
                    break;
                case EntityNpc npc:
                    npc.Position = to.ToWorld(from.ToLocal(npc.Position));
                    npc.Rotation = to.TurnToWorld(from.TurnToLocal(npc.Rotation));
                    break;
            }
        }
    }

    // Has to agree with BuildClientFloorSavedData, which is what the client places its own groups by.
    private static int CurrentFormation(PlayerInstance player, MazePlaneExcel plane, FloorInfo floor,
        FloorGroupCarriers carriers)
    {
        if (player.SceneData?.FloorSavedData.GetValueOrDefault(floor.FloorID)
                ?.TryGetValue(carriers.SavedValue, out var saved) == true) return saved;
        var value = floor.FloorSavedValue.Find(row => row.Name == carriers.SavedValue)?.DefaultValue ?? 0;
        return value == 0 && ExposesActivityEntries(plane, floor.FloorID) ? 1 : value;
    }
}
