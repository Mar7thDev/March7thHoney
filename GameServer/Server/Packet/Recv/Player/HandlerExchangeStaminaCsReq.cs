using March7thHoney.Data;
using March7thHoney.Database;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet.Send.Player;
using March7thHoney.GameServer.Server.Packet.Send.PlayerSync;
using March7thHoney.Kcp;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Server.Packet.Recv.Player;

[Opcode(CmdIds.ExchangeStaminaCsReq)]
public class HandlerExchangeStaminaCsReq : Handler<ExchangeStaminaCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, ExchangeStaminaCsReq req)
    {
        if (player?.InventoryManager == null) return;
        var data = player.Data;
        player.EnsureStaminaExchangeReset();
        var times = data.StaminaExchangeTimes;

        // The next step in the daily ladder; no row left means all exchanges for today are used up.
        if (!GameData.StaminaSaleConfigData.TryGetValue(times + 1, out var sale) || sale.Price.Count == 0)
        {
            await connection.SendPacket(new PacketExchangeStaminaScRsp(Retcode.RetLackExchangeStaminaTimes, times));
            return;
        }

        if (data.Stamina >= GameConstants.MAX_STAMINA)
        {
            await connection.SendPacket(new PacketExchangeStaminaScRsp(Retcode.RetStaminaFull, times));
            return;
        }

        List<(int itemId, long count)> costs = sale.Price
            .Where(cost => cost.Key > 0 && cost.Value > 0)
            .Select(cost => (cost.Key, (long)cost.Value))
            .ToList();
        if (costs.Count == 0 || !await player.InventoryManager.TryRemoveItems(costs, sync: false))
        {
            await connection.SendPacket(new PacketExchangeStaminaScRsp(Retcode.RetItemNotEnough, times));
            return;
        }

        // Trailblaze Power above the cap (e.g. 280 + 60) rolls into Reserve Trailblaze Power, the same overflow
        // rule the refill items follow; a full bar is rejected above, matching the dialog's "already full" state.
        var total = data.Stamina + sale.ToStamina;
        data.Stamina = Math.Min(total, GameConstants.MAX_STAMINA);
        if (total > GameConstants.MAX_STAMINA)
            data.StaminaReserve = Math.Min(GameConstants.MAX_STAMINA_RESERVE,
                data.StaminaReserve + (total - GameConstants.MAX_STAMINA));
        data.StaminaExchangeTimes = times + 1;
        DatabaseHelper.MarkDirty(player.Uid);

        await player.SendPacket(new PacketPlayerSyncScNotify(player.ToProto()));
        await player.SendPacket(new PacketStaminaInfoScNotify(player));
        await connection.SendPacket(new PacketExchangeStaminaScRsp(Retcode.RetSucc, data.StaminaExchangeTimes, sale,
            LastRecoverTime(player)));
    }

    /// <summary>
    ///     Time the current recovery interval began: one interval before the next tick the server reports in
    ///     StaminaInfoScNotify / GetBasicInfoScRsp. The client derives its recovery countdown from it.
    /// </summary>
    private static long LastRecoverTime(PlayerInstance player)
    {
        var interval = player.Data.Stamina >= GameConstants.MAX_STAMINA
            ? GameConstants.STAMINA_RESERVE_RECOVERY_TIME
            : GameConstants.STAMINA_RECOVERY_TIME;
        return Math.Max(0, player.Data.NextStaminaRecover - interval);
    }
}
