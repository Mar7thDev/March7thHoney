using March7thHoney.Enums.Mission;
using March7thHoney.Enums.Scene;
using March7thHoney.GameServer.Game.Scene.Entity;

namespace March7thHoney.GameServer.Game.Scene;

public partial class SceneInstance
{
    private const string SoundCatFinished = "SGP_SCFinish";
    private readonly record struct SoundCat(int Objective, string? FinalValue);

    // The mascot puzzle scripts send Clt_TriggerOpen (111120) on success. Only after the follow-up
    // dialogue sets the saved value to 2 does the group request Clt_TriggerUse (112131).
    private static readonly Dictionary<(int Floor, int Group), SoundCat> SoundCats = new()
    {
        [(10601001, 158)] = new(401022305, "FSV_BopMissionFinish_02"),
        [(10601001, 162)] = new(401022405, "FSV_BopMissionFinish_01"),
        [(20601001, 115)] = new(401022605, "FSV_BopMissionFinish_01"),
        [(20601001, 120)] = new(401022705, "FSV_BopMissionFinish_03"),
        [(20602001, 167)] = new(401022905, "FSV_BopMissionFinish_01"),
        [(20602001, 168)] = new(401026605, "FSV_BopMissionFinish_02"),
        [(20609005, 59)] = new(401026901, "FSV_BopMissionFinish_01"),
        // The story variant unloads through FSV_BopState after the puzzle.
        [(20609001, 44)] = new(206500413, null)
    };

    internal static int SoundCatObjective(int floor, int group) =>
        SoundCats.GetValueOrDefault((floor, group)).Objective;

    internal bool CanSubmitSoundCatProperty(int group, string name, int value) =>
        name != SoundCatFinished || SoundCatObjective(FloorId, group) == 0 ||
        value == 1 && GetGroupProperty(group, name) == 1;

    private bool CanInteractWithSoundCat(EntityProp prop, int interaction)
    {
        if (prop.Excel.ID != 106016 || prop.InstId != 300001 ||
            !SoundCats.TryGetValue((FloorId, prop.GroupId), out var board)) return true;
        if (interaction == 111120)
            return Player.MissionManager is { } missions && (!missions.Enabled ||
                missions.GetSubMissionStatus(board.Objective) == MissionPhaseEnum.Accept);
        return interaction == 112131 && board.FinalValue != null && GetFloorSavedValue(board.FinalValue) == 2;
    }

    private async ValueTask CompleteSoundCatPuzzle(EntityProp prop)
    {
        if (prop.InstId != 300001 || SoundCatObjective(FloorId, prop.GroupId) == 0) return;
        await UpdateGroupProperty(prop.GroupId, SoundCatFinished, 1);
        // With missions switched off there is no follow-up talk to release player control.
        if (Player.MissionManager?.Enabled == false) await prop.SetState(PropStateEnum.ChestUsed);
    }

    internal async ValueTask RestoreSoundCatStates()
    {
        if (FloorId is not (10601001 or 20601001 or 20602001 or 20609005 or 20609001)) return;
        foreach (var ((floor, group), board) in SoundCats)
        {
            if (floor != FloorId || FindProp(group, 300001) is not { } prop ||
                prop.Excel.ID != 106016 || prop.State is not (PropStateEnum.ChestLocked or PropStateEnum.ChestClosed))
                continue;
            var saved = board.FinalValue == null ? 0 : GetFloorSavedValue(board.FinalValue);
            // Winning the optional battle opens the same actor dialogue. It does not report a solved
            // puzzle. The initial snapshot repairs a session interrupted before its final interaction.
            if (saved == 2 && !IsLoaded) await prop.SetState(PropStateEnum.ChestUsed);
            else if (saved == 1 || GetGroupProperty(group, SoundCatFinished) == 1)
                await prop.SetState(PropStateEnum.ChestClosed);
        }
    }
}
