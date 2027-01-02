using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Database;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Scene.Entity;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

/// <summary>
///     Shared rule of the steps that count defeated scene monsters: every matching defeat is worth one, and the
///     step finishes at its authored Progress (absent or 1 means the first defeat is enough).
/// </summary>
public abstract class MissionKillFinishTypeHandler : MissionFinishTypeHandler
{
    protected abstract bool Matches(SubMissionInfo info, EntityMonster monster);

    /// <summary>True when nothing is left to defeat, so the step must not wait for a count it cannot reach.</summary>
    protected virtual bool NothingLeft(SubMissionInfo info, EntityMonster monster) => false;

    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (arg is not EntityMonster { IsAlive: false, IsGmSpawned: false } monster) return;
        // LevelPlaneID is not compared: 103421110/111 name plane 43311 while their floor belongs to 43301.
        if (info.LevelFloorID > 0 && monster.Scene.FloorId != info.LevelFloorID) return;
        if (!Matches(info, monster)) return;

        var missions = player.MissionManager!;
        if (missions.GetSubMissionStatus(info.ID) != MissionPhaseEnum.Accept) return;
        if (missions.GetMissionProgress(info.ID) + 1 < info.Progress && !NothingLeft(info, monster))
        {
            await missions.AddMissionProgress(info.ID, 1);
            DatabaseHelper.MarkDirty(player.Uid);
            return;
        }

        await missions.FinishSubMission(info.ID);
    }

    public override ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg) => ValueTask.CompletedTask; // No quest uses these types.
}
