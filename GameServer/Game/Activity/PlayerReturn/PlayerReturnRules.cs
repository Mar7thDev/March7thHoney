using March7thHoney.Data;
using March7thHoney.Enums.Item;
using March7thHoney.Enums.Mission;
using March7thHoney.Enums.Quest;

namespace March7thHoney.GameServer.Game.Activity.PlayerReturn;

// The resource snapshot does not include the PlayerReturn tables. These are the 4.8.51
// PlayerReturnConfig, PlayerReturnLoginReward and PlayerReturnQuest group 7 references.
// Actual drops, optional gift choices and quest thresholds still come from the loaded snapshot.
internal static class PlayerReturnRules
{
    internal const int Id = 32;
    internal const int Module = 1020201;
    internal const int RequiredMission = 1010403;
    internal const int RequiredLevel = 10;
    internal const int InactiveDays = 14;
    internal const int Cooldown = 40;
    internal const int Duration = 21;
    internal const int PassBonusPercent = 50;
    internal const int ExtraJadeDays = 90;
    internal const int DaySeconds = 86400;
    internal const int OptionalDay = 2;
    internal const int OptionalGift = 300018;
    internal const int CalyxRow = 20002;
    internal const int RelicRow = 20003;
    internal const int CalyxMax = 42;
    internal const int RelicMax = 4;
    internal static readonly int[] ReturnRewards = [160005, 160007];
    internal static readonly int[] SignRewards = [160111, 160112, 160113];
    internal static readonly int[] Quests = [7000023, 7000024, 7000025];
    internal static readonly (int Threshold, int Jade, int Reward)[] ExtraJade =
        [(0, 0, 160008), (100, 100, 0), (300, 200, 0), (700, 400, 0), (1600, 900, 0)];

    internal static bool MatchesQuest(int id) => Quests.Contains(id) &&
        GameData.QuestDataData.GetValueOrDefault(id) is { UnlockType: QuestUnlockTypeEnum.ManualUnlock } row &&
        GameData.FinishWayData.GetValueOrDefault(row.FinishWayID) is
        { FinishType: MissionFinishTypeEnum.UseItem, ParamInt1: (int)VirtualItemEnum.Stamina, Progress: > 0 };
}
