using March7thHoney.Database.Inventory;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.PlayerReturn;

internal static class PlayerReturnPackets
{
    private static ItemList Pack(List<ItemData> items)
    {
        var proto = new ItemList();
        proto.ItemList_.AddRange(items.Select(item => item.ToProto()));
        return proto;
    }

    internal static BasePacket Sign(PlayerReturnSignCsReq request, Retcode code, List<List<ItemData>> rewards)
    {
        var response = new PlayerReturnSignScRsp { Retcode = (uint)code };
        if (code == Retcode.RetSucc)
        {
            response.AALGEFBLHEA.AddRange(request.AALGEFBLHEA);
            response.GPFMEDKPEAJ.AddRange(rewards.Select(Pack));
        }
        return BasePacket.Create(CmdIds.PlayerReturnSignScRsp, response);
    }

    internal static BasePacket Gift(Retcode code, List<ItemData> items) =>
        BasePacket.Create(CmdIds.PlayerReturnTakeRewardScRsp, new PlayerReturnTakeRewardScRsp
        {
            Retcode = (uint)code, GPFMEDKPEAJ = Pack(items)
        });

    internal static BasePacket ExtraJade(Retcode code, uint taken, List<ItemData> items) =>
        BasePacket.Create(CmdIds.TakeReturnExtraHcoinRewardScRsp, new TakeReturnExtraHcoinRewardScRsp
        {
            Retcode = (uint)code, CFCNIPLEKON = taken, Reward = Pack(items)
        });
}
