using March7thHoney.Data;
using March7thHoney.Enums.Item;
using March7thHoney.GameServer.Game.Activity.SpaceZoo;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Sync;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Item;

public class PacketGetBagScRsp : BasePacket
{
    public PacketGetBagScRsp(PlayerInstance player) : base(CmdIds.GetBagScRsp)
    {
        var proto = new GetBagScRsp();

        // Critter Pick reads its progress through InventoryModule, even on a fresh login.
        var zoo = player.GetComponentOrDefault<SpaceZooManager>();
        if (zoo?.Collection.Points > 0)
            proto.MaterialList.Add(new Material { Tid = SpaceZooManager.ResearchItem, Num = (uint)zoo.Collection.Points });
        player.InventoryManager!.Data.MaterialItems.ForEach(item =>
        {
            if (zoo != null && item.ItemId == SpaceZooManager.ResearchItem) return;
            // Pet items are sent only as instances in GetPetDataScRsp; see ItemSyncData.
            if (GameData.ItemConfigData.TryGetValue(item.ItemId, out var config) &&
                (config.ItemMainType == ItemMainTypeEnum.Pet || ItemSyncData.IsAetherItem(config))) return;
            proto.MaterialList.Add(item.ToMaterialProto());
        });

        player.InventoryManager.Data.RelicItems.ForEach(item => { proto.RelicList.Add(item.ToRelicProto()); });

        player.InventoryManager.Data.EquipmentItems.ForEach(item =>
        {
            proto.EquipmentList.Add(item.ToEquipmentProto());
        });

        SetData(proto);
    }
}
