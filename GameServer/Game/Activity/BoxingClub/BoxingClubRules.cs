using March7thHoney.Data;
using March7thHoney.Enums.Mission;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Activity.BoxingClub;

public sealed record BoxingClubRound(int EventId, int RewardBuff = 0, int[]? Options = null);

public sealed record BoxingClubChallenge(int Id, int Module, int Previous, int Group, int CoreBuff, int Reward,
    int[] Trials, BoxingClubRound[] Rounds)
{
    public bool Exhibition => Id >= 6;
    public int TrialModule => Exhibition ? 4000301 : 5000001;
}

// The positional cache omits BoxingClubChallenge, BoxingClubStageGroup and BoxingClubStage.
// These are their gameplay references for OSBETAWin4.8.51. Leave enemy formations, skills,
// world-level scaling and reward contents to the matching live tables.
public static class BoxingClubRules
{
    public const int RoundLimit = 20;
    public static readonly IReadOnlyList<BoxingClubChallenge> Challenges =
    [
        // Each league division has exactly one positive-weight group (9999). Its four opponents
        // are ordered. The other display candidates belong to the client's draw animation.
        new(1, 5000002, 0, 10, 3100037, 139011, [3051204],
            [new(304004, 3100041), new(304002, 3100042), new(304009, 3100040), new(304010)]),
        new(2, 5000003, 1, 20, 3100043, 139012, [3051109],
            [new(304034, 3100045), new(304021, 3100044), new(304031, 3100046), new(304030)]),
        new(3, 5000004, 2, 30, 3100047, 139013, [3051103],
            [new(304051, 3100048), new(304044, 3100049), new(304052, 3100050), new(304050)]),
        new(4, 5000005, 3, 40, 3100033, 139014, [3051104],
            [new(304061, 3100034), new(304065, 3100035), new(304064, 3100036), new(304072)]),
        new(5, 5000006, 4, 50, 3100037, 139015, [3051003],
            [new(304081, 3100038), new(304085, 3100039), new(304084, 3100040), new(304093)]),

        // StageBuffAndGroupMap associates the core technique with a fixed exhibition group.
        // Optional techniques belong to the next encounter, not the one that just ended.
        new(6, 4000301, 0, 58, 3101091, 100, [3071302, 3071111],
            [new(412311), new(412312, Options: [3101093, 3101092]), new(412313, Options: [3101094, 3101095])]),
        new(7, 4000302, 6, 64, 3101051, 100, [3071212, 3071106],
            [new(412511), new(412512, Options: [3101052, 3101053]), new(412513, Options: [3101054, 3101055])]),
        new(8, 4000303, 7, 56, 3101081, 100, [3071210, 3071009],
            [new(412111), new(412112, Options: [3101082, 3101083]), new(412113, Options: [3101084, 3101085])]),
        new(9, 4000304, 8, 57, 3101071, 100, [3071108, 3071005],
            [new(412211), new(412212, Options: [3101072, 3101073]), new(412213, Options: [3101074, 3101075])]),
        new(10, 4000305, 9, 59, 3101061, 100, [3071006, 3071102],
            [new(412411), new(412412, Options: [3101062, 3101063]), new(412413, Options: [3101065, 3101064])]),
        new(11, 4000306, 10, 60, 3101101, 100, [3071004, 3071213],
            [new(412611), new(412612, Options: [3101104, 3101105]), new(412613, Options: [3101102, 3101103])]),
        new(12, 4000307, 11, 61, 3101111, 100, [3071204, 3071008],
            [new(412711), new(412712, Options: [3101112, 3101113]), new(412713, Options: [3101114, 3101115])])
    ];

    internal static bool Scheduled(PlayerInstance player, int module)
    {
        var now = ServerTimeProvider.GetServerUnixSec(player.Data);
        return GameData.ActivityConfig.ScheduleData.Any(entry =>
            entry.ActivityId == module && entry.BeginTime <= now && now <= entry.EndTime);
    }

    // The sandbag graph in floor 10102004 group 27 listens for 801520101_Extra. The correct
    // combination first finishes 801520102. The wrong branch only finishes 801520103.
    internal static bool AllowsStoryEvent(PlayerInstance player, uint id)
    {
        const int sandbag = 412000;
        if (id != sandbag && id is not (>= 4120000 and <= 4120006)) return true;
        // Without the story system neither the puzzle step nor its saved value can ever be reached.
        if (!player.MissionEnabled) return true;
        if (player.MissionManager?.Data.GetSubMissionStatus(801520102) != MissionPhaseEnum.Finish ||
            player.SceneInstance is not { FloorId: 10102004 } scene || !scene.Groups.Contains(27) ||
            player.SceneData?.FloorSavedData.GetValueOrDefault(10102004)?.GetValueOrDefault("BoxClub2Hide") != 1 ||
            player.LineupManager is not { } teams)
            return false;
        var world = teams.StageResolveWorldLevel();
        return GameData.PlaneEventData.TryGetValue(sandbag * 10 + world, out var stage) &&
            stage.EventID == sandbag && (id == sandbag || id == stage.StageID);
    }

    // Only the retired limited-time tasks use these ranges. Persistent exhibition tasks
    // reuse several of their FinishWay IDs, so the distinction must use the actual quest ID.
    internal static bool QuestEnabled(PlayerInstance player, int id) => id switch
    {
        >= 6000060 and <= 6000080 => Scheduled(player, 5000001),
        >= 6000369 and <= 6000397 => Scheduled(player, 4000308),
        6000398 or >= 6000405 and <= 6000435 => ConfigManager.Config.ServerOption.EnableQuest &&
            Scheduled(player, 4000301),
        _ => true
    };
}
