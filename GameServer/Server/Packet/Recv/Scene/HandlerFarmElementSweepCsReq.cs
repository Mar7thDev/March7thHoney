using March7thHoney.Data.Excel;
using March7thHoney.Database.Inventory;
using March7thHoney.GameServer.Server.Packet.Send.Scene;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Scene;

[Opcode(CmdIds.FarmElementSweepCsReq)]
public class HandlerFarmElementSweepCsReq : Handler<FarmElementSweepCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, FarmElementSweepCsReq req)
    {
        // PAOFHFLFFHD is the shadow's ID, as in QuickStartFarmElementCsReq (4.8.0 capture: 1124), not a stage.
        var id = (int)req.PAOFHFLFFHD;
        var config = FarmElementConfigExcel.Find(id, (int)req.WorldLevel);
        if (config == null || config.StaminaCost <= 0)
        {
            await connection.SendPacket(new PacketFarmElementSweepScRsp(Retcode.RetReqParaInvalid, id));
            return;
        }

        var count = player.Data.Stamina / config.StaminaCost;
        if (count <= 0)
        {
            await connection.SendPacket(new PacketFarmElementSweepScRsp(Retcode.RetLackStamina, id));
            return;
        }

        var drops = new List<ItemData>();
        for (var i = 0; i < count; i++)
            drops.AddRange(await player.InventoryManager!.HandleMappingInfo(config.MappingInfoID, config.WorldLevel));

        await player.SpendStamina(count * config.StaminaCost);

        await connection.SendPacket(new PacketFarmElementSweepScRsp(id, drops));
    }
}
