using March7thHoney.Database.Inventory;
using March7thHoney.Database.Scene;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.GameServer.Server.Packet.Send.Raid;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Raid;

public partial class RaidManager
{
    private readonly Lock _activityGate = new();

    // Use a wider key than the in-memory RaidConfig index. 44305003 * 100 overflows an int.
    private static long ClearKey(int id, int level) => (long)id * 100 + level;
    private static bool IsActivityRaid(int id) => id is 4400101 or 44305001 or 44305002 or 44305003;

    public bool HasCleared(int raidId, int worldLevel = 0) =>
        GetRaidStatus(raidId, worldLevel) == RaidStatus.Finish ||
        (worldLevel is >= 0 and < 100 && Data.ActivityFirstClears?.Contains(ClearKey(raidId, worldLevel)) == true);

    internal IEnumerable<(int Raid, int Level)> CompletedRaids()
    {
        var seen = new HashSet<(int, int)>();
        foreach (var levels in Data.RaidRecordDatas.Values)
        foreach (var record in levels.Values)
            if (record.Status == RaidStatus.Finish && seen.Add((record.RaidId, record.WorldLevel)))
                yield return (record.RaidId, record.WorldLevel);
        foreach (var key in Data.ActivityFirstClears ?? [])
        {
            var raid = (int)(key / 100);
            var level = (int)(key % 100);
            if (IsActivityRaid(raid) && seen.Add((raid, level))) yield return (raid, level);
        }
    }

    private void RememberActivityClear(int id, int level)
    {
        var key = ClearKey(id, level);
        if (Data.ActivityFirstClears?.Contains(key) != true)
            Data.ActivityFirstClears = [.. Data.ActivityFirstClears ?? [], key];
    }

    private bool CanStartInvestigation(int level) =>
        level is >= 0 and <= 2 && MissionManager.IsActivityModuleScheduled(3000801) &&
        Player.BattleInstance == null && Player.MissionManager is { } missions &&
        (!missions.Enabled || missions.GetMainMissionStatus(8016202) == MissionPhaseEnum.Finish) &&
        (level == 0 || HasCleared(4400101, level - 1) || HasCleared(4400101, level));

    private async ValueTask FinishActivityRaid(RaidRecord record, IReadOnlyList<int> rewards)
    {
        if (Player.InventoryManager is not { } inventory) return;
        List<ItemData> items = [];
        lock (_activityGate)
        {
            if (record.Status == RaidStatus.Finish || !ReferenceEquals(record, GetCurrentRecord())) return;
            var oldStatus = record.Status;
            var oldTime = record.FinishTimeStamp;
            var previous = Data.ActivityFirstClears;
            void Commit()
            {
                record.Status = RaidStatus.Finish;
                record.FinishTimeStamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                RememberActivityClear(record.RaidId, record.WorldLevel);
            }
            void Undo()
            {
                record.Status = oldStatus;
                record.FinishTimeStamp = oldTime;
                Data.ActivityFirstClears = previous;
            }
            if (HasCleared(record.RaidId, record.WorldLevel))
            {
                Commit();
                MarkDirty();
            }
            else
            {
                var rc = inventory.CommitFixedRewards(rewards, Data, Commit, Undo, out items);
                if (rc != Retcode.RetSucc)
                {
                    Logger.Warn($"Could not settle raid {record.RaidId}/{record.WorldLevel} for UID {Player.Uid}: {rc}");
                    return;
                }
            }
        }
        if (items.Count > 0) await inventory.NotifyFixedRewards(items);
        await Player.SendPacket(new PacketRaidInfoNotify(record, items));
    }
}
