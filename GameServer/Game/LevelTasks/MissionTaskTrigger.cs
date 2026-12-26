using March7thHoney.Data;
using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.LevelTasks;

public class MissionTaskTrigger(PlayerInstance player)
{
    public PlayerInstance Player { get; } = player;

    public ValueTask TriggerMissionTask(int missionId)
    {
        if (!GameData.SubMissionInfoData.TryGetValue(missionId, out var subMission) ||
            subMission.SubMissionTaskInfo is not { } graph) return ValueTask.CompletedTask;
        return TriggerMissionTask(graph, subMission);
    }

    public ValueTask TriggerMissionTask(LevelGraphConfigInfo graph, SubMissionData subMission)
    {
        if (Player.TaskManager?.LevelTask is not { } levelTask) return ValueTask.CompletedTask;
        return LevelTask.RunMissionGraph(() => levelTask.TriggerGraph(graph, subMission));
    }
}
