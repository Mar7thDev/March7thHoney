using March7thHoney.Data;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Item;
using March7thHoney.Proto;
using static March7thHoney.GameServer.Game.Activity.PlayerReturn.PlayerReturnRules;

namespace March7thHoney.GameServer.Game.Activity.PlayerReturn;

public sealed partial class PlayerReturnManager
{
    public async ValueTask<(Retcode Code, List<ItemData> Items)> TakeGift()
    {
        if (Player.InventoryManager is not { } inventory) return (Retcode.RetFail, []);
        List<ItemData> items;
        lock (Data)
        {
            if (Refresh() is not { } window) return (Retcode.RetPlayerReturnNotOpen, []);
            if (window.GiftTaken) return (Retcode.RetPlayerReturnRewardTaken, []);
            var code = inventory.CommitFixedRewards(ReturnRewards, Data,
                () => window.GiftTaken = true, () => window.GiftTaken = false, out items);
            if (code != Retcode.RetSucc) return (code, []);
        }
        await inventory.NotifyReturnRewards(items);
        return (Retcode.RetSucc, items);
    }

    // PlayerReturnSign uses the same pair as OptionalReward. Field 5 is the one-based day
    // and field 3 is a RewardData ID from the configured box, never a client-chosen item ID.
    public async ValueTask<(Retcode Code, List<List<ItemData>> Rewards)> Sign(PlayerReturnSignCsReq request)
    {
        if (Player.InventoryManager is not { } inventory) return (Retcode.RetFail, []);
        if (request.AALGEFBLHEA.Count < 1 || request.AALGEFBLHEA.Count > SignRewards.Length + 1)
            return (Retcode.RetReqParaInvalid, []);

        List<ItemData> items;
        var results = new List<List<ItemData>>();
        lock (Data)
        {
            if (Refresh() is not { } window) return (Retcode.RetPlayerReturnNotOpen, []);
            var oldSigned = window.SignedDays;
            var oldOptional = window.OptionalDays;
            var signed = new List<uint>(oldSigned);
            var optional = new List<uint>(oldOptional);
            var rewards = new List<int>();
            var coneId = 0;
            var coneIndex = -1;
            foreach (var entry in request.AALGEFBLHEA)
            {
                var day = entry.AIBJEFAPGMN;
                if (day == 0 || day > SignRewards.Length || day > window.LoginDays)
                    return (Retcode.RetPlayerReturnConditionInvalid, []);
                switch ((int)entry.AuthkeyVer)
                {
                    case 1:
                    {
                        if (entry.DACCGMCONBP != 0) return (Retcode.RetPlayerReturnOptionalGiftInvalid, []);
                        if (signed.Contains(day)) return (Retcode.RetPlayerReturnHasSigned, []);
                        var rewardId = SignRewards[(int)day - 1];
                        if (!GameData.RewardDataData.TryGetValue(rewardId, out var row))
                            return (Retcode.RetPlayerReturnConfigError, []);
                        var receipt = row.GetItems().Select(pair =>
                            new ItemData { ItemId = pair.Item1, Count = pair.Item2 }).ToList();
                        if (row.Hcoin > 0)
                            receipt.Add(new ItemData { ItemId = (int)VirtualItemEnum.Hcoin, Count = row.Hcoin });
                        results.Add(receipt);
                        rewards.Add(rewardId);
                        signed.Add(day);
                        break;
                    }
                    case 2:
                    {
                        if (day != OptionalDay) return (Retcode.RetPlayerReturnOptionalGiftNotExist, []);
                        if (optional.Contains(day)) return (Retcode.RetPlayerReturnRewardTaken, []);
                        if (entry.DACCGMCONBP > int.MaxValue ||
                            !GameData.ItemUseDataData.TryGetValue(OptionalGift, out var box) ||
                            !box.UseParam.Contains((int)entry.DACCGMCONBP))
                            return (Retcode.RetPlayerReturnOptionalGiftInvalid, []);
                        if (!GameData.RewardDataData.TryGetValue((int)entry.DACCGMCONBP, out var choice) ||
                            choice.Hcoin != 0 || choice.GetItems() is not [(> 0, 1)])
                            return (Retcode.RetPlayerReturnConfigError, []);
                        coneId = choice.GetItems()[0].Item1;
                        coneIndex = results.Count;
                        results.Add([]);
                        optional.Add(day);
                        break;
                    }
                    default:
                        return (Retcode.RetPlayerReturnSignTypeInvalid, []);
                }
            }

            var result = inventory.CommitReturnRewards(rewards, coneId, 0, Data,
                () => (window.SignedDays, window.OptionalDays) = (signed, optional),
                () => (window.SignedDays, window.OptionalDays) = (oldSigned, oldOptional), out items);
            if (result != Retcode.RetSucc) return (result, []);
            if (coneIndex >= 0) results[coneIndex].AddRange(items.Where(item => item.UniqueId > 0));
        }
        await inventory.NotifyReturnRewards(items);
        return (Retcode.RetSucc, results);
    }

    // Period 32 has an empty KeyPointID list. Group 7 spends Trailblaze Power and has no
    // PlayerReturnPoint reward. Earlier periods' key points cannot be redeemed here.
    public Retcode CheckPointClaim() => IsOpen
        ? Retcode.RetPlayerReturnConditionInvalid
        : Retcode.RetPlayerReturnNotOpen;
}
