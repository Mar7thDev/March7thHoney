using March7thHoney.Data;
using March7thHoney.Data.Excel;
using March7thHoney.Database;
using March7thHoney.Database.BattlePass;
using March7thHoney.Database.Inventory;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.GameServer.Server.Packet.Send.BattlePass;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.BattlePass;

/// <summary>Nameless Honor. The tables are optional, so no pass is advertised without level and EXP data.</summary>
public sealed class BattlePassManager(PlayerInstance player) : BasePlayerComponent(player)
{
    private readonly Lazy<BattlePassData> _data = new(() =>
        (DatabaseHelper.Instance ?? throw new InvalidOperationException("Database is unavailable"))
            .GetInstanceOrCreateNew<BattlePassData>(player.Uid));

    private BattlePassData Data => _data.Value;

    // The distribution contains one active configuration at the highest ID. Never fall back to an older
    // reward group on incomplete input, as that would reopen already claimed levels.
    private static BattlePassConfigExcel? Config => GameData.BattlePassConfigData.Values.MaxBy(c => c.ID);

    public bool Available => Config is { ID: > 0, GroupID: > 0 } config &&
        GameData.BattlePassWeekConfigData.GetValueOrDefault(config.BattlePassWeekID) is { BPLevelExp: > 0 } &&
        GameData.BattlePassLevelData.ContainsKey(config.GroupID * 1000 + 1) && Data.ConfigId <= config.ID;

    private static int Level(BattlePassConfigExcel config, int exp)
    {
        var step = GameData.BattlePassWeekConfigData[config.BattlePassWeekID].BPLevelExp;
        var max = GameData.BattlePassLevelData.Values.Where(row => row.GroupID == config.GroupID).Max(row => row.Level);
        return (int)Math.Min(max, Math.Max(0, exp) / (long)step + 1);
    }

    private static void SelectPeriod(BattlePassData data, int id)
    {
        if (data.ConfigId == id) return;
        data.ConfigId = id;
        data.Exp = 0;
        data.Tier = (int)BpTierType.Free;
        data.ClaimedFree = [];
        data.ClaimedPremium1 = [];
        DatabaseHelper.MarkDirty(data.Uid);
    }

    public async ValueTask OnLogin()
    {
        if (Available) await Player.SendPacket(new PacketBattlePassInfoNotify(this));
    }

    public async ValueTask<bool> AddExp(int amount)
    {
        if (amount <= 0 || !Available || Config is not { } config) return false;
        var data = Data;
        lock (data)
        {
            SelectPeriod(data, config.ID);
            if (amount > int.MaxValue - data.Exp) return false;
            data.Exp += amount;
            DatabaseHelper.MarkDirty(Player.Uid);
        }
        await Player.SendPacket(new PacketBattlePassInfoNotify(this));
        return true;
    }

    public BattlePassInfoNotify ToProto()
    {
        if (!Available || Config is not { } config) return new BattlePassInfoNotify();
        var data = Data;
        lock (data)
        {
            SelectPeriod(data, config.ID);
            return new BattlePassInfoNotify
            {
                Exp = (uint)data.Exp,
                Level = (uint)Level(config, data.Exp),
                DELEGHOCLMO = (BpTierType)data.Tier,
                OKPOHIHPOKI = Mask(data.ClaimedFree),
                ICPCCGPEJMP = Mask(data.ClaimedPremium1)
            };
        }
    }

    // Only the first 64 bits of each track have a verified wire field. Keep the entire claim list on disk.
    private static ulong Mask(IEnumerable<int> levels)
    {
        ulong mask = 0;
        foreach (var level in levels)
            if (level is >= 1 and <= 64) mask |= 1UL << (level - 1);
        return mask;
    }

    public ValueTask<(Retcode Code, List<ItemData> Items)> TakeReward(uint level, BpRewardType type) =>
        Claim(level, type);

    public ValueTask<(Retcode Code, List<ItemData> Items)> TakeAllRewards() => Claim(null, default);

    private async ValueTask<(Retcode Code, List<ItemData> Items)> Claim(uint? requested, BpRewardType type)
    {
        if (!Available || Config is not { } config || Player.InventoryManager is not { } inventory)
            return (Retcode.RetFail, []);

        var data = Data;
        List<ItemData> items;
        lock (data)
        {
            SelectPeriod(data, config.ID);
            var level = Level(config, data.Exp);
            if (requested == 0 || requested > level) return (Retcode.RetFail, []);
            var free = new List<int>(data.ClaimedFree);
            var premium = new List<int>(data.ClaimedPremium1);
            var rewards = new List<int>();
            foreach (var row in GameData.BattlePassLevelData.Values.OrderBy(r => r.Level))
            {
                if (row.GroupID != config.GroupID || row.Level < 1 || row.Level > level ||
                    requested.HasValue && row.Level != requested) continue;
                if ((!requested.HasValue || type == BpRewardType.BpRewaradTypeFree) &&
                    row.FreeReward > 0 && !free.Contains(row.Level))
                {
                    free.Add(row.Level);
                    rewards.Add(row.FreeReward);
                }
                // No separate Premium2 or optional reward column is verified. Never pay Premium1 twice.
                if (data.Tier >= (int)BpTierType.Premium1 &&
                    (!requested.HasValue || type == BpRewardType.BpRewaradTypePremium1) &&
                    row.PremiumFixedReward1 > 0 && !premium.Contains(row.Level))
                {
                    premium.Add(row.Level);
                    rewards.Add(row.PremiumFixedReward1);
                }
            }
            if (rewards.Count == 0) return (Retcode.RetFail, []);
            var oldFree = data.ClaimedFree;
            var oldPremium = data.ClaimedPremium1;
            var code = inventory.CommitPassRewards(rewards, data,
                () => (data.ClaimedFree, data.ClaimedPremium1) = (free, premium),
                () => (data.ClaimedFree, data.ClaimedPremium1) = (oldFree, oldPremium), out items);
            if (code != Retcode.RetSucc) return (code, []);
        }
        await inventory.NotifyPassRewards(items);
        await Player.SendPacket(new PacketBattlePassInfoNotify(this));
        return (Retcode.RetSucc, items);
    }
}
