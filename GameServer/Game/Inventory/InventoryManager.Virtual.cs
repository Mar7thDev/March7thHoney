using March7thHoney.Util;
using March7thHoney.Data.Excel;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Item;
using March7thHoney.GameServer.Game.Activity.PlayerReturn;
using March7thHoney.GameServer.Game.Activity.SpaceZoo;
using March7thHoney.GameServer.Game.DailyActive;
using March7thHoney.GameServer.Server.Packet.Send.Player;
using March7thHoney.GameServer.Server.Packet.Send.PlayerSync;

namespace March7thHoney.GameServer.Game.Inventory;

public partial class InventoryManager
{
    private async ValueTask<ItemData?> AddVirtualItem(int itemId, int count, ItemConfigExcel itemConfig)
    {
        var levelBefore = Player.Data.Level;
        var staminaChanged = false;
        switch ((VirtualItemEnum)itemConfig.ID)
        {
            case VirtualItemEnum.Hcoin:
                Player.Data.Hcoin += count;
                if (count > 0 && Player.GetComponentOrDefault<PlayerReturnManager>() is { } returning)
                    await returning.RecordJade(count);
                break;
            case VirtualItemEnum.Scoin:
                Player.Data.Scoin += count;
                break;
            case VirtualItemEnum.Mcoin:
                Player.Data.Mcoin += count;
                break;
            case VirtualItemEnum.Stamina:
            {
                // Trailblaze Power past the cap (e.g. using Fuel at 280/300) rolls into Reserve Trailblaze Power
                // instead of pushing the bar over 300.
                var total = Player.Data.Stamina + count;
                Player.Data.Stamina = Math.Min(total, GameConstants.MAX_STAMINA);
                if (total > GameConstants.MAX_STAMINA)
                    Player.Data.StaminaReserve = Math.Min(GameConstants.MAX_STAMINA_RESERVE,
                        Player.Data.StaminaReserve + (total - GameConstants.MAX_STAMINA));
                staminaChanged = true;
                break;
            }
            case VirtualItemEnum.PlayerExp:
                Player.Data.Exp += count;
                Player.OnAddExp();
                break;
            case VirtualItemEnum.RogueRewardKey:
            case VirtualItemEnum.RogueSuperRewardKey:
                // The bag, not PlayerBasicInfo, holds both kinds of Immersifier.
                if (count <= 0 || (long)(GetVirtualItemCount(itemId) ?? 0) + count > itemConfig.PileLimit)
                    return null;
                return await PutItem(itemId, count);
            case VirtualItemEnum.TalentPoint:
                Player.Data.TalentPoints += count;
                break;
            case VirtualItemEnum.DailyActivePoint:
                // Daily active points: today's window, not a stored item.
                Player.GetComponentOrDefault<DailyActiveManager>()?.AddPoint(count *
                    ConfigManager.Config.ServerOption.DailyTraining.ValidPointMultiplier());
                break;
        }

        // Read before the level-up handling below, which can roll the daily window.
        var actualCount = GetVirtualItemCount(itemConfig.ID) ?? 0;

        if (count != 0)
        {
            await Player.SendPacket(new PacketPlayerSyncScNotify(Player.ToProto()));
            // The stamina bar listens for StaminaInfoScNotify, not the basic-info sync: refilling with Fuel (a
            // use-item reward) only moved the bar on the next unrelated sync without this push.
            if (staminaChanged) await Player.SendPacket(new PacketStaminaInfoScNotify(Player));
            if (Player.Data.Level > levelBefore) await Player.OnLevelUp();
            return new ItemData
            {
                ItemId = itemId,
                Count = actualCount
            };
        }

        return null;
    }

    /// <summary>The balance of a player-counter virtual item, or null when the ID is not one.</summary>
    private int? GetVirtualItemCount(int itemId)
    {
        if (itemId == SpaceZooManager.ResearchItem) return Player.GetComponentOrDefault<SpaceZooManager>()?.Collection.Points;
        return (VirtualItemEnum)itemId switch
        {
            VirtualItemEnum.Hcoin => Player.Data.Hcoin,
            VirtualItemEnum.Scoin => Player.Data.Scoin,
            VirtualItemEnum.Mcoin => Player.Data.Mcoin,
            VirtualItemEnum.Stamina => Player.Data.Stamina,
            VirtualItemEnum.PlayerExp => Player.Data.Exp,
            VirtualItemEnum.TalentPoint => Player.Data.TalentPoints,
            VirtualItemEnum.RogueRewardKey or VirtualItemEnum.RogueSuperRewardKey =>
                Data.MaterialItems.Find(item => item.ItemId == itemId)?.Count ?? 0,
            VirtualItemEnum.DailyActivePoint => Player.GetComponentOrDefault<DailyActiveManager>()?.Point ?? 0,
            _ => null
        };
    }
}
