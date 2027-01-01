using March7thHoney.GameServer.Game.Player;
using March7thHoney.Proto;
using March7thHoney.Data;
using March7thHoney.Database.Inventory;
using March7thHoney.Database;
using March7thHoney.Database.Expedition;
using March7thHoney.Util;
using March7thHoney.Enums.Item;

namespace March7thHoney.GameServer.Game.Expedition;

// 4.7.0 expedition harvest: an active expedition pays its hourly reward for every accumulated hour, up to the
// ConstValueCommon.Expedition_Harvest_Store_Max_Hours cap. BJMGDBCHEAN is LastTakeExpeditionRewardTime (when the
// current accumulation started); the client previews floor((now - LastTake) / 3600) hours from it.
public class ExpeditionManager : BasePlayerManager<ExpeditionData>
{
    private const int MaxExpeditionTeamCount = 4;
    private const int DefaultHarvestStoreMaxHours = 30;
    private const string HarvestStoreMaxHoursConst = "Expedition_Harvest_Store_Max_Hours";
    private readonly List<uint> _activeExpeditionIds = [];

    public ExpeditionManager(PlayerInstance player) : base(player)
    {
        if (Data.ActiveExpeditionIds.Count > 0) _activeExpeditionIds.AddRange(Data.ActiveExpeditionIds);
    }

    public long GetRefreshTime()
    {
        return Data.RefreshTime;
    }

    public uint GetTotalExpeditionCount()
    {
        return MaxExpeditionTeamCount;
    }

    public int GetHarvestStoreMaxHours()
    {
        if (GameData.ConstValueCommonData.TryGetValue(HarvestStoreMaxHoursConst, out var value) &&
            value?.IntValue is > 0 and var hours)
            return (int)hours;
        return DefaultHarvestStoreMaxHours;
    }

    public IReadOnlyList<uint> GetAllExpeditionIds()
    {
        return GameData.ExpeditionDataData.Keys
            .OrderBy(id => id)
            .Select(id => (uint)id)
            .ToList();
    }

    public IEnumerable<ExpeditionInfo> GetActiveExpeditionInfo()
    {
        return _activeExpeditionIds.Select(id => new ExpeditionInfo
        {
            Id = id
        });
    }

    // The client truncates the server timestamp to the hour (GetServerStartOfHour) before computing
    // floor((now - hour) / 3600); the server has to use the same base or it pays one hour less than the preview.
    public static long FloorToHour(long timestamp)
    {
        return timestamp - ((timestamp % 3600) + 3600) % 3600;
    }

    // Accumulated full hours, clamped to [0, StoreMaxHours].
    public int GetHarvestHours()
    {
        if (Data.RefreshTime <= 0 || _activeExpeditionIds.Count == 0) return 0;
        var elapsed = Extensions.GetUnixSec() - FloorToHour(Data.RefreshTime);
        if (elapsed < 3600) return 0;
        var max = GetHarvestStoreMaxHours();
        return (int)Math.Min(elapsed / 3600, max);
    }

    // Every active expedition pays its hourly reward (ExpeditionHarvestData.RewardID) times the hour count,
    // merged by item id.
    public List<ItemData> BuildHarvestItems(IEnumerable<uint> expeditionIds, int hours)
    {
        var totals = new Dictionary<int, long>();
        if (hours <= 0) return [];

        void AddPerHour(int itemId, long perHour)
        {
            if (perHour <= 0) return;
            totals[itemId] = totals.GetValueOrDefault(itemId) + perHour * hours;
        }

        foreach (var expeditionId in expeditionIds)
        {
            if (!GameData.ExpeditionHarvestDataData.TryGetValue((int)expeditionId, out var harvest)) continue;
            if (!GameData.RewardDataData.TryGetValue(harvest.RewardID, out var reward)) continue;

            if (reward.Hcoin > 0) AddPerHour((int)VirtualItemEnum.Hcoin, reward.Hcoin);
            foreach (var (itemId, count) in reward.GetItems()) AddPerHour(itemId, count);
        }

        return totals.Select(kv => new ItemData
        {
            ItemId = kv.Key,
            Count = (int)Math.Min(kv.Value, int.MaxValue)
        }).ToList();
    }

    // Changing the expedition first pays what the old team accumulated, then restarts the clock for the new team,
    // matching the client's _OnAcceptMultipleExpeditionScRsp reward/time handling.
    public (List<ExpeditionInfo> Accepted, List<ItemData> Rewards) AcceptMultipleExpedition(
        IEnumerable<ExpeditionInfo> requested)
    {
        var validIds = GetAllExpeditionIds().ToHashSet();
        var next = requested
            .Select(x => x.Id)
            .Where(id => validIds.Contains(id))
            .Distinct()
            .Take(MaxExpeditionTeamCount)
            .ToList();

        if (next.Count == 0) return (GetActiveExpeditionInfo().ToList(), []);

        var rewards = BuildHarvestItems(_activeExpeditionIds, GetHarvestHours());

        _activeExpeditionIds.Clear();
        _activeExpeditionIds.AddRange(next);
        Data.ActiveExpeditionIds = _activeExpeditionIds.ToList();
        Data.RefreshTime = Extensions.GetUnixSec();
        MarkDirty();

        return (_activeExpeditionIds.Select(id => new ExpeditionInfo { Id = id }).ToList(), rewards);
    }

    public bool CanTakeRewardNow()
    {
        return GetHarvestHours() > 0;
    }

    public List<ItemData> BuildTakeRewardItems()
    {
        return BuildHarvestItems(_activeExpeditionIds, GetHarvestHours());
    }

    public void MarkRewardTaken()
    {
        Data.RefreshTime = Extensions.GetUnixSec();
        MarkDirty();
    }
}
