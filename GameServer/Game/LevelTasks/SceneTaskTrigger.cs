using March7thHoney.Data;
using March7thHoney.Data.Excel;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Scene;

namespace March7thHoney.GameServer.Game.LevelTasks;

public class SceneTaskTrigger(PlayerInstance player)
{
    public PlayerInstance Player { get; } = player;

    public async ValueTask TriggerFloor(int planeId, int floorId, SceneInstance? scene)
    {
        // A finish action can write another floor. Group ids alone cannot identify the active scene.
        if (scene == null || scene.PlaneId != planeId || scene.FloorId != floorId ||
            Player.TaskManager?.LevelTask is not { } levelTask) return;
        GameData.GetFloorInfo(planeId, floorId, out var floor);
        if (floor == null) return;

        foreach (var group in floor.Groups.Values)
        {
            if (Player.SceneInstance != scene) return; // A previous graph transferred the player.
            if (!scene.Groups.Contains(group.Id) || group.LevelGraphConfig is not { } graph) continue;
            await levelTask.TriggerGraph(graph, new SubMissionData(0), group);
        }
    }

    public async ValueTask TriggerGroup(int planeId, int floorId, int groupId)
    {
        if (Player.SceneInstance is not { } scene || scene.PlaneId != planeId || scene.FloorId != floorId ||
            Player.TaskManager?.LevelTask is not { } levelTask) return;
        GameData.GetFloorInfo(planeId, floorId, out var floor);
        if (floor == null || !floor.Groups.TryGetValue(groupId, out var group) ||
            group.LevelGraphConfig is not { } graph) return;
        await levelTask.TriggerGraph(graph, new SubMissionData(0), group);
    }
}
