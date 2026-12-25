using March7thHoney.Data;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Archive;

public class PacketGetArchiveDataScRsp : BasePacket
{
    public PacketGetArchiveDataScRsp(PlayerInstance player) : base(CmdIds.GetArchiveDataScRsp)
    {
        SetData(new GetArchiveDataScRsp { ArchiveData = Build(player) });
    }

    /// <summary>The Data Bank contents; also the reply to GetUpdatedArchiveDataCsReq, sent when the page is reopened.</summary>
    public static ArchiveData Build(PlayerInstance player)
    {
        var info = new ArchiveData();

        // Story accounts (missions on) see only the monsters they have beaten; the sandbox lists every monster.
        var monsterIds = player.MissionEnabled
            ? player.PlayerUnlockData?.ArchiveMonsters ?? []
            : GameData.MonsterConfigData.Values.Select(monster => monster.GetId()).ToList();
        foreach (var monsterId in monsterIds)
            info.KillMonsterList.Add(new MonsterList
            {
                MonsterId = (uint)monsterId,
                Num = 1
            });

        info.ArchiveAvatarIdList.Add(23027);

        foreach (var equipment in player.InventoryManager!.Data.EquipmentItems)
            if (!info.ArchiveEquipmentIdList.Contains((uint)equipment.ItemId))
                info.ArchiveEquipmentIdList.Add((uint)equipment.ItemId);
        ;

        foreach (var item in player.InventoryManager!.Data.RelicItems)
        {
            GameData.RelicConfigData.TryGetValue(item.ItemId, out var relic);
            if (relic != null)
                info.RelicList.Add(new RelicList
                {
                    SetId = (uint)relic.SetID,
                    Type = (uint)relic.Type
                });
        }

        ;

        return info;
    }
}
