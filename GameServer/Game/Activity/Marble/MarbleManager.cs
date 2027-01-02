using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Marble;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.Marble;

/// <summary>
///     Seal Slammers. The client plays the whole match; it only reports a win, so the server keeps which matches
///     were won and which seals are owned and shown.
/// </summary>
public sealed class MarbleManager(PlayerInstance player) : BasePlayerComponent(player)
{
    private readonly PlayerMarbleData _data =
        DatabaseHelper.Instance!.GetInstanceOrCreateNew<PlayerMarbleData>(player.Uid);
    private readonly SemaphoreSlim _operations = new(1, 1);
    private static MarbleConfig Rules => GameData.MarbleConfig;
    public PlayerMarbleData Data => _data;

    private bool Finished(int subMissionId) =>
        Player.MissionManager?.GetSubMissionStatus(subMissionId) == MissionPhaseEnum.Finish;

    public List<int> OwnedSeals() => Rules.Seals
        .Where(seal => _data.BoughtSeals.Contains(seal.Id) ||
                       (seal.UnlockSubMissionId > 0 && Finished(seal.UnlockSubMissionId)))
        .Select(seal => seal.Id).ToList();

    public async ValueTask<bool> Buy(IReadOnlyCollection<int> ids)
    {
        await _operations.WaitAsync();
        try
        {
            var owned = OwnedSeals();
            var seals = ids.Distinct().Select(id => Rules.Seals.FirstOrDefault(seal => seal.Id == id)).ToList();
            if (seals.Count == 0 || seals.Any(seal => seal == null || seal.Price <= 0 || owned.Contains(seal.Id) ||
                                                      !Finished(seal.BuySubMissionId))) return false;
            var cost = seals.Sum(seal => seal!.Price);
            var inventory = Player.InventoryManager!;
            if (inventory.GetRemovableCount(Rules.ShopItemId) < cost) return false;

            using var hold = DatabaseHelper.HoldFlush(Player.Uid);
            await inventory.RemoveItem(Rules.ShopItemId, cost);
            _data.BoughtSeals.AddRange(seals.Select(seal => seal!.Id));
            DatabaseHelper.MarkDirty(Player.Uid);
        }
        finally
        {
            _operations.Release();
        }

        await Player.MissionManager!.HandleFinishType(MissionFinishTypeEnum.MarbleGetSeal);
        return true;
    }

    public bool Show(IReadOnlyList<int> ids)
    {
        var owned = OwnedSeals();
        if (ids.Count > Rules.MaxShownSeals || ids.Distinct().Count() != ids.Count || ids.Any(id => !owned.Contains(id)))
            return false;
        _data.ShownSeals = [.. ids];
        DatabaseHelper.MarkDirty(Player.Uid);
        return true;
    }

    /// <summary>The first win of a match pays its reward; a replay only counts for the mission step.</summary>
    public async ValueTask<bool> FinishMatch(int matchId)
    {
        if (!Rules.Matches.TryGetValue(matchId, out var reward)) return false;
        await _operations.WaitAsync();
        try
        {
            if (!_data.FinishedMatches.Contains(matchId))
            {
                using var hold = DatabaseHelper.HoldFlush(Player.Uid);
                _data.FinishedMatches.Add(matchId);
                foreach (var item in reward) await Player.InventoryManager!.AddItem(item.Item, item.Count);
                DatabaseHelper.MarkDirty(Player.Uid);
            }
        }
        finally
        {
            _operations.Release();
        }

        await Player.MissionManager!.HandleFinishType(MissionFinishTypeEnum.MarbleFinishMatch);
        return true;
    }

    public async ValueTask OnMissionFinished(int subMissionId)
    {
        var unlocked = Rules.Seals.Where(seal => seal.UnlockSubMissionId == subMissionId).ToList();
        if (unlocked.Count == 0) return;
        var notify = new MarbleUnlockSealScNotify();
        notify.EGCLLKDHIAE.AddRange(OwnedSeals().Select(id => (uint)id));
        await Player.SendPacket(BasePacket.Create(CmdIds.MarbleUnlockSealScNotify, notify));
    }
}
