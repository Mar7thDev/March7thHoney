using March7thHoney.Data;
using March7thHoney.GameServer.Game.Activity.ChallengeChief;
using March7thHoney.GameServer.Game.Activity.ChallengeHoriz;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.Badge;

/// <summary>
///     Both BadgeModule response paths replace the owned list. Build a complete snapshot from durable
///     challenge progress so existing accounts need no separate badge migration.
/// </summary>
internal static class ChallengeBadges
{
    // BadgeModule._IsPermanent tests expiry > 0xfffffffe. All other timestamps are Unix seconds.
    private const long Permanent = uint.MaxValue;
    private const int HorizModule = 5016401;
    private const int HorizGroup = 4001;
    private static readonly (int Stars, uint Item)[] ChiefThresholds =
        [(6, 230903), (18, 230904), (36, 230905), (48, 230906)];

    internal static int ChiefStars(ChallengeChiefManager manager) => GameData.ChallengeChiefConfig.Challenges
        .Sum(challenge => manager.Data.Challenges.TryGetValue(challenge.ChallengeId, out var record)
            ? record.AchievedTargets.Intersect(challenge.BattleTargetList).Count()
            : 0);

    internal static bool EarnedChiefBadge(int before, int after) =>
        ChiefThresholds.Any(row => before < row.Stars && row.Stars <= after);

    internal static JEGMGPOFHGG Snapshot(PlayerInstance player)
    {
        var snapshot = new JEGMGPOFHGG();
        void Add(uint id, long expiry) => snapshot.CPMCCCODGAB.Add(
            new FGLAJHMCJLL { EIKLMFPMJJD = id, ExpireTime = expiry });
        if (player.GetComponentOrDefault<ChallengeChiefManager>() is { } chief)
        {
            var stars = ChiefStars(chief);
            foreach (var row in ChiefThresholds)
                if (row.Stars <= stars) Add(row.Item, Permanent);
        }

        var journey = player.GetComponentOrDefault<ChallengeHorizManager>()?.Data.Seasons.GetValueOrDefault(HorizGroup);
        if (journey == null) return snapshot;
        if (journey.HasPermanentBadge) Add(230801, Permanent);
        if (journey.HasLimitedBadge && GameData.ChallengeHorizConfig.CurrentGroup?.GroupId == HorizGroup)
        {
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var schedule = GameData.ActivityConfig.ScheduleData.FirstOrDefault(row =>
                row.ActivityId == HorizModule && row.BeginTime <= now && now < row.EndTime);
            if (schedule != null) Add(230800, Math.Min(schedule.EndTime, Permanent - 1));
        }
        return snapshot;
    }
}
