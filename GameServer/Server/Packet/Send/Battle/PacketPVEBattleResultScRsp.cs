using March7thHoney.Database.Avatar;
using March7thHoney.GameServer.Game.Battle;
using March7thHoney.GameServer.Game.GridFight.Battle;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Battle;

public class PacketPVEBattleResultScRsp : BasePacket
{
    public PacketPVEBattleResultScRsp(Retcode result = Retcode.RetFail) : base(CmdIds.PVEBattleResultScRsp)
    {
        var proto = new PVEBattleResultScRsp
        {
            Retcode = (uint)result
        };

        SetData(proto);
    }

    public PacketPVEBattleResultScRsp(PVEBattleResultCsReq req, PlayerInstance player, BattleInstance battle,
        ItemList dropItemList) : base(
        CmdIds.PVEBattleResultScRsp)
    {
        var proto = new PVEBattleResultScRsp
        {
            // The client puts the items of drop_data (field 15) in BattleResultInfo.MultipleDropItems, which it
            // marks 额外, and multiple_drop_data (field 4) in DropItems, the normal list: the opposite of the field
            // names. Send the bonus runs in drop_data and the base drops in multiple_drop_data.
            DropData = battle.BonusDrops,
            StageId = req.StageId,
            BattleId = req.BattleId,
            EndStatus = req.EndStatus,
            CheckIdentical = true,
            ItemListUnk1 = new ItemList(),
            ItemListUnk2 = new ItemList(),
            MultipleDropData = dropItemList,
            EventId = (uint)battle.EventId
        };

        if (battle.GridFightContext != null)
        {
            var collection = new PlayerDataCollection(player.Data, player.InventoryManager!.Data, battle.Lineup);
            foreach (var avatar in GridFightBattleProtoBuilder.BuildBattleAvatars(battle, battle.GridFightContext))
                proto.BattleAvatarList.Add(GridFightBattleProtoBuilder.BuildBattleAvatarProto(avatar, collection));
        }
        else
        {
            // Wire parity: the official result ALWAYS echoes the fight roster; the client's mission battle-end
            // chain settles off it (a bare result left the prologue looping the same battle).
            try
            {
                proto.BattleAvatarList.AddRange(battle.BuildResultBattleAvatars());
            }
            catch
            {
                // A roster that cannot be rebuilt (stage row gone) must not swallow the result itself.
            }
        }

        SetData(proto);
    }
}
