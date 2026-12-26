using March7thHoney.Data;
using March7thHoney.Enums.Mission;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Mission;

public partial class MissionManager
{
    private readonly SemaphoreSlim _itemSubmissionLock = new(1, 1);

    /// <summary>
    ///     The inventory sync can yield before the sub-mission changes state. A second handover must
    ///     recheck that state after the first one has finished, even if the player owns two full costs.
    /// </summary>
    public async ValueTask<Retcode> SubmitMissionItems(int subMissionId, ItemList? submitted)
    {
        await _itemSubmissionLock.WaitAsync();
        try
        {
            if (!Enabled || !GameData.SubMissionInfoData.TryGetValue(subMissionId, out var sub) ||
                sub.SubMissionInfo is not { } mission ||
                !GameData.MainMissionData.ContainsKey(sub.MainMissionId) || !CanCompleteTownInteraction(subMissionId) ||
                !CanCompleteAetherHandover(subMissionId))
                return Retcode.RetMissionNotDoing;
            var firstGift = mission.FinishType == MissionFinishTypeEnum.UseSelectedItem &&
                            CanStartTownInteraction(subMissionId);
            if (!firstGift && (GetMainMissionStatus(sub.MainMissionId) != MissionPhaseEnum.Accept ||
                               GetSubMissionStatus(subMissionId) != MissionPhaseEnum.Accept))
                return Retcode.RetMissionNotDoing;

            if (mission.FinishType is not (MissionFinishTypeEnum.ConsumeMissionItem or
                MissionFinishTypeEnum.UseSelectedItem)) return Retcode.RetMissionFinishWayNotMatch;
            if (mission.ParamItemList is not { Count: > 0 } items ||
                items.Any(item => item.ItemID <= 0 || item.ItemNum <= 0)) return Retcode.RetItemNoCost;

            List<(int itemId, long count)> costs = [];
            if (mission.FinishType == MissionFinishTypeEnum.UseSelectedItem)
            {
                // In 4.8.51 ParamInt1 is the number of choices. The selected stack can cost more
                // than one item (401015001 consumes 13). An omitted Num only identifies the choice.
                if (mission.ParamInt1 <= 0 || submitted?.ItemList_ is not { Count: > 0 } selected ||
                    selected.Count != mission.ParamInt1) return Retcode.RetItemCountInvalid;

                var seen = new HashSet<uint>();
                foreach (var choice in selected)
                {
                    if (choice.UniqueId != 0 || !seen.Add(choice.ItemId)) return Retcode.RetItemInvalid;
                    var item = items.Find(candidate => candidate.ItemID == choice.ItemId);
                    if (item == null) return Retcode.RetItemNotInCostList;
                    if (choice.Num != 0 && choice.Num != item.ItemNum) return Retcode.RetItemCountInvalid;
                    costs.Add((item.ItemID, item.ItemNum));
                }
            }
            else
            {
                // The fixed cost comes entirely from the mission, including repeated entries.
                foreach (var item in items) costs.Add((item.ItemID, item.ItemNum));
            }

            if (Player.InventoryManager is not { } inventory) return Retcode.RetItemNotEnough;
            if (firstGift)
            {
                // Do not create the hidden quest for an invalid, cancelled or unaffordable selection.
                if (!inventory.CanAfford(costs)) return Retcode.RetItemNotEnough;
                await AcceptMainMission(sub.MainMissionId);
                if (GetSubMissionStatus(subMissionId) != MissionPhaseEnum.Accept ||
                    !CanCompleteTownInteraction(subMissionId)) return Retcode.RetMissionNotDoing;
            }
            if (!await inventory.TryRemoveItems(costs)) return Retcode.RetItemNotEnough;
            await FinishSubMission(subMissionId);
            return Retcode.RetSucc;
        }
        finally
        {
            _itemSubmissionLock.Release();
        }
    }
}
