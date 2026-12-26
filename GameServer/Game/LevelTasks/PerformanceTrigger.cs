using March7thHoney.Data;
using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.LevelTasks;

public class PerformanceTrigger(PlayerInstance player)
{
    public PlayerInstance Player { get; } = player;

    public ValueTask TriggerPerformanceE(int performanceEId, SubMissionData subMission)
    {
        return GameData.PerformanceEData.TryGetValue(performanceEId, out var excel)
            ? TriggerPerformanceE(excel, subMission)
            : ValueTask.CompletedTask;
    }

    public ValueTask TriggerPerformanceE(PerformanceEExcel excel, SubMissionData subMission) =>
        TriggerAct(excel.ActInfo, subMission);

    public ValueTask TriggerPerformanceD(int performanceDId, SubMissionData subMission)
    {
        return GameData.PerformanceDData.TryGetValue(performanceDId, out var excel)
            ? TriggerPerformanceD(excel, subMission)
            : ValueTask.CompletedTask;
    }

    public ValueTask TriggerPerformanceD(PerformanceDExcel excel, SubMissionData subMission) =>
        TriggerAct(excel.ActInfo, subMission);

    private ValueTask TriggerAct(LevelGraphConfigInfo? graph, SubMissionData subMission)
    {
        if (graph == null || Player.TaskManager?.LevelTask is not { } levelTask) return ValueTask.CompletedTask;
        return levelTask.TriggerGraph(graph, subMission);
    }
}
