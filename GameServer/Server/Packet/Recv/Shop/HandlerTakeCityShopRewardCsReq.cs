using March7thHoney.Data;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.Shop;

[Opcode(CmdIds.TakeCityShopRewardCsReq)]
public class HandlerTakeCityShopRewardCsReq : Handler<TakeCityShopRewardCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, TakeCityShopRewardCsReq req)
    {
        var shops = player.ShopManager!;
        var (retcode, items) = await shops.TakeCityReward((int)req.ShopId, (int)req.Level);
        if (retcode == Retcode.RetSucc && GameData.CityShopConfigData.TryGetValue((int)req.ShopId, out var city))
        {
            var (level, exp) = shops.GetCityLevel(city);
            var notify = BasePacket.Create(CmdIds.CityShopInfoScNotify, new CityShopInfoScNotify
            {
                ShopId = req.ShopId,
                Level = (uint)level,
                Exp = (uint)exp,
                TakenLevelReward = shops.GetCityTaken((int)req.ShopId)
            });
            await connection.SendPacket(notify);
        }

        await connection.SendPacket(BasePacket.Create(CmdIds.TakeCityShopRewardScRsp, new TakeCityShopRewardScRsp
        {
            Retcode = (uint)retcode,
            ShopId = req.ShopId,
            Level = req.Level,
            Reward = new ItemList { ItemList_ = { items.Select(item => item.ToProto()) } }
        }));
    }
}
