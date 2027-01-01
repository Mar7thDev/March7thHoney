using March7thHoney.Data;

namespace March7thHoney.GameServer.Game.Raid;

public partial class RaidManager
{
    /// <summary>
    ///     Same rule as the client's RaidCollectionUtils.IsCollectionUnlocked: a collection is open once finished, or
    ///     when its group is open and it is the first unfinished collection of that group. A group is open when it has
    ///     no UnlockGroupID or the group it names is completely finished.
    /// </summary>
    public bool IsRaidCollectionUnlocked(int collectionId)
    {
        var cleared = CompletedRaids().Select(x => x.Raid).ToHashSet();
        bool Finished(int id) =>
            GameData.ActivityRaidCollectionData.TryGetValue(id, out var row) && cleared.Contains(row.RaidID);

        if (Finished(collectionId)) return true;

        var group = GameData.ActivityRaidCollectionGroupData.Values
            .FirstOrDefault(x => x.RaidCollectionList.Contains(collectionId));
        if (group == null) return false;

        if (group.UnlockGroupID != 0)
        {
            if (!GameData.ActivityRaidCollectionGroupData.TryGetValue(group.UnlockGroupID, out var previous))
                return false;
            if (!previous.RaidCollectionList.All(Finished)) return false;
        }

        // The index of the first collection that is not finished yet.
        var firstOpen = group.RaidCollectionList.FindIndex(x => !Finished(x));
        return firstOpen == group.RaidCollectionList.IndexOf(collectionId);
    }
}
