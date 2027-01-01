using March7thHoney.Database.Inventory;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Expedition;

public class PacketAcceptMultipleExpeditionScRsp : BasePacket
{
    public PacketAcceptMultipleExpeditionScRsp(PlayerInstance player, IEnumerable<ExpeditionInfo> accepted,
        List<ItemData>? rewards = null)
        : base(CmdIds.AcceptMultipleExpeditionScRsp)
    {
        var proto = new AcceptMultipleExpeditionScRsp
        {
            BJMGDBCHEAN = player.ExpeditionManager!.GetRefreshTime(), // 4.3: KAMBBFDEBAM -> BJMGDBCHEAN
            Retcode = (uint)Retcode.RetSucc
        };

        proto.AcceptMultiExpedition.Add(accepted);

        if (rewards != null && rewards.Count > 0)
        {
            var itemList = new ItemList();
            itemList.ItemList_.Add(rewards.Select(x => x.ToProto()));
            proto.DJOBNPIAEJP.Add(itemList);
        }

        SetData(proto);
    }
}
