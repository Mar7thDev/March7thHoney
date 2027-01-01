using March7thHoney.GameServer.Server.Packet.Send.Item;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Item;

[Opcode(CmdIds.ComposeItemCsReq)]
public class HandlerComposeItemCsReq : Handler<ComposeItemCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, ComposeItemCsReq req)
    {
        // The client reports the special material it chose in convert_item_list and leaves
        // compose_item_list empty; older builds sent the same choice in compose_item_list.
        var costData = new List<ItemCost>();
        if (req.ConvertItemList is { ItemList.Count: > 0 })
            costData = [.. req.ConvertItemList.ItemList];
        else if (req.ComposeItemList != null)
            costData = [.. req.ComposeItemList.ItemList];

        var (retcode, item) = req.ComposeId > int.MaxValue || req.Count > int.MaxValue
            ? (Retcode.RetFail, null)
            : await player.InventoryManager!.ComposeItem((int)req.ComposeId, (int)req.Count, costData);
        if (item == null)
        {
            await connection.SendPacket(new PacketComposeItemScRsp(retcode == Retcode.RetSucc ? Retcode.RetFail : retcode));
            return;
        }

        await connection.SendPacket(new PacketComposeItemScRsp(req.ComposeId, req.Count, item));
    }
}
