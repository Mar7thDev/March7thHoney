using March7thHoney.Enums.Scene;
using March7thHoney.GameServer.Game.Scene.Entity;

namespace March7thHoney.GameServer.Game.Scene;

/// <summary>
///     Server half of the group graphs of world 701. The client asks for a group property or uses a console and then
///     waits for a floor saved value or a door; the server nodes in between (LoopWaitServerGroupPropertyChangeV2,
///     LoopWaitServerPropStateChange, LoopWaitEntityServerEvent) are in the export without their contents.
/// </summary>
public partial class SceneInstance
{
    /// <summary>
    ///     A group property that reaches <paramref name="Value" /> raises a floor saved value to
    ///     <paramref name="SavedTo" />. A null <paramref name="Value" /> copies every value of the property.
    /// </summary>
    private readonly record struct PropertyLink(int FloorId, int GroupId, string Property, int? Value,
        string SavedValue, int SavedTo = 1);

    private static readonly PropertyLink[] PropertyLinks =
    [
        // Sub-mission 106500105. Same name on both sides; requested by the "Over" event of the flying saucer game.
        new(40601001, 6, "FinishRaiden", 1, "FSV_FinishRaiden"),

        // Subs 106500813, 106500820 and 106500832. The property is requested when the player boards the saucer; the
        // graphs number their boarding flags Loc_Raiden01..03. Sub 106500820 also points at prop 5/300002.
        new(20601001, 41, "RiadenOn", 1, "FSV_Raiden01_On"),
        new(20601001, 5, "UFO_Controlloer", 1, "FSV_Raiden02_On"),
        new(20601001, 32, "Raiden03_On", 1, "FSV_Raiden03_On"),

        // Sub 106500822 points at the gravity ball board 43/300004, whose solution requests this property.
        new(20601001, 43, "GravityPuzzle", 1, "FSV_GravityBall_Puzzle"),

        // The group repeats its line until the value is set, and requests the property after it.
        new(20601001, 5, "MissionTalk", 1, "FSV_FindMissile"),

        // Formation boards: 1 = shown, 2 = solved, 3 = done. Subs 106500322 and 106500326 point at groups 80 and 81.
        new(20602001, 80, "SGP_PuzzleState", 2, "FSV_C002FM_02", 2),
        new(20602001, 81, "SGP_PuzzleState", 2, "FSV_C002FM_03", 2),

        // The formation in use. The init sequence of the same graph restores the property from this value.
        new(20602001, 80, "SGP_CurFormation", null, "FSV_C002FM"),
        new(20602001, 81, "SGP_CurFormation", null, "FSV_C002FM"),

        // The condition is in the graph of group 83, only the SetFloorSavedValue below it is empty. Sub 401026806
        // waits for 2.
        new(20602001, 83, "LGAuto_110001_5693_BattleFinished", 1, "FSV_C002FinalBossUFOUnlocked"),
        new(20602001, 83, "LGAuto_110001_7483_BattleFinished", 1, "FSV_C002SideQuestLiuhe", 2),
        new(20602001, 83, "C002MainCenterActive", null, "FSV_C002InMainCenter")
    ];

    /// <summary>
    ///     A console that opens a door of its group once it is Open. <paramref name="UnlockedBy" /> is the floor saved
    ///     value that takes the console out of its authored Locked state.
    /// </summary>
    private readonly record struct ConsoleLink(int FloorId, int GroupId, int ConsoleId, int DoorId,
        string? SavedValue = null, string? Property = null, string? UnlockedBy = null);

    private static readonly ConsoleLink[] ConsoleLinks =
    [
        // Sub 106500826 points at this console and waits for the value. The door is the only closed one of the group.
        new(20601001, 19, 300004, 300001, "FSV_Outpost_Door"),
        // Sub 106500845 waits for the property; 106500815 sets the unlocking value.
        new(20601001, 35, 300002, 300001, Property: "GateOpened", UnlockedBy: "FSV_Island02_Gate"),
        // The only console and the only closed door of the group.
        new(20601001, 21, 300013, 300012)
    ];

    private async ValueTask ApplyPropertyLinks(int groupId, string propertyName, int value)
    {
        foreach (var link in PropertyLinks)
        {
            if (link.FloorId != FloorId || link.GroupId != groupId || link.Property != propertyName) continue;

            var current = GetFloorSavedValue(link.SavedValue);
            if (link.Value == null)
            {
                if (current != value) await UpdateFloorSavedValue(link.SavedValue, value);
            }
            else if (link.Value == value && current < link.SavedTo)
            {
                await UpdateFloorSavedValue(link.SavedValue, link.SavedTo);
            }
        }
    }

    /// <summary>
    ///     Applies the console links of this floor. Runs after a console is used and on every group sync, so a console
    ///     whose unlocking value was set by a mission, or in an earlier session, is caught up too.
    /// </summary>
    public async ValueTask ApplyConsoleLinks()
    {
        foreach (var link in ConsoleLinks)
        {
            if (link.FloorId != FloorId) continue;
            var console = GetEntitiesInGroup<EntityProp>(link.GroupId).Find(x => x.InstId == link.ConsoleId);
            if (console == null) continue;

            if (console.State == PropStateEnum.Locked && link.UnlockedBy != null &&
                GetFloorSavedValue(link.UnlockedBy) > 0)
                await console.SetState(PropStateEnum.Closed);
            if (console.State != PropStateEnum.Open) continue;

            var door = GetEntitiesInGroup<EntityProp>(link.GroupId).Find(x => x.InstId == link.DoorId);
            if (door != null) await door.SetState(PropStateEnum.Open);

            // Both setters can finish a sub-mission, which syncs the groups again; the checks end that recursion.
            if (link.Property != null && GetGroupProperty(link.GroupId, link.Property) == 0)
                await UpdateGroupProperty(link.GroupId, link.Property, 1);
            if (link.SavedValue != null && GetFloorSavedValue(link.SavedValue) == 0)
                await UpdateFloorSavedValue(link.SavedValue, 1);
        }
    }
}
