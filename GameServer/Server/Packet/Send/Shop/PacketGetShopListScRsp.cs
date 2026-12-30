using March7thHoney.Data;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Shop;

public class PacketGetShopListScRsp : BasePacket
{
    public PacketGetShopListScRsp(uint shopType, PlayerInstance? player = null) : base(CmdIds.GetShopListScRsp)
    {
        var proto = new GetShopListScRsp
        {
            ShopType = shopType
        };

        foreach (var item in GameData.ShopConfigData.Values)
            if (item.ShopType == shopType && item.Goods.Count > 0)
            {
                var shop = new Proto.Shop
                {
                    ShopId = (uint)item.ShopID,
                    CityLevel = 1,
                    EndTime = uint.MaxValue,
                    GoodsList =
                    {
                        item.Goods.Where(x => x.ItemID != 0).Select(goods =>
                        {
                            var entry = goods.ToProto(player?.ShopManager?.GetGoodsBuyTimes(goods.GoodsID) ?? 0);
                            if (player?.ShopManager?.OwnsSaucerSkin(goods.ItemID) == true) entry.BuyTimes = 1;
                            return entry;
                        })
                    }
                };
                if (player?.ShopManager is { } shops &&
                    GameData.CityShopConfigData.TryGetValue(item.ShopID, out var city))
                {
                    var (level, exp) = shops.GetCityLevel(city);
                    shop.CityLevel = (uint)level;
                    shop.CityExp = (uint)exp;
                    shop.CityTakenLevelReward = shops.GetCityTaken(item.ShopID);
                }

                proto.ShopList.Add(shop);
            }

        SetData(proto);
    }
}
