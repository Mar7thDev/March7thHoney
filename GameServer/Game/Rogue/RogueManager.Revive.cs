using March7thHoney.Database.Avatar;
using March7thHoney.GameServer.Game.Scene.Entity;
using March7thHoney.GameServer.Server.Packet.Send.Lineup;
using March7thHoney.GameServer.Server.Packet.Send.Rogue;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Rogue;

/// <summary>The Respite room's Reviver: spends Cosmic Fragments to bring downed run avatars back at full HP.</summary>
public partial class RogueManager
{
    internal const int ReviverPropId = 1002;
    private const int ReviveCost = 80;

    private static KCMFAIBMOHB BuildReviveInfo() => new()
    {
        LNIEFKBMIPD = new ItemCostData
        {
            ItemList = { new ItemCost { PileItem = new PileItem { ItemId = CoinItemId, ItemNum = ReviveCost } } }
        }
    };

    /// <summary>Revives the chosen downed avatars of the active run lineup at the Reviver console.</summary>
    public async ValueTask<ReviveRogueAvatarScRsp> ReviveAvatars(List<int> avatarIds, int propEntityId)
    {
        ReviveRogueAvatarScRsp Fail(Retcode code) => new() { PLDKENJLKME = (uint)code };

        if (RogueInstance is not { Status: RogueStatus.Doing } inst || !HasReviver ||
            Player.SceneInstance?.Entities.GetValueOrDefault(propEntityId) is not EntityProp
            {
                PropInfo.PropID: ReviverPropId
            })
            return Fail(Retcode.RetRogueStatusNotMatch);

        if (Player.LineupManager?.GetCurLineup() is not { BaseAvatars: { } slots } lineup || !lineup.IsExtraLineup())
            return Fail(Retcode.RetRogueStatusNotMatch);

        // The active lineup is the run's extra lineup, so its avatars use their separate HP.
        var downed = slots.Where(slot => slot.SpecialAvatarId <= 0)
            .Select(slot => Player.AvatarManager!.GetFormalAvatar(slot.BaseAvatarId)).OfType<BaseAvatarInfo>()
            .Where(avatar => avatar.GetCurHp(true) <= 0 &&
                             (avatarIds.Contains(avatar.AvatarId) || avatarIds.Contains(avatar.BaseAvatarId)))
            .ToList();
        if (downed.Count == 0) return Fail(Retcode.RetRogueStatusNotMatch);

        var cost = ReviveCost * downed.Count;
        if (inst.Coin < cost) return Fail(Retcode.RetRogueCoinNotEnough);

        inst.Coin -= cost;
        foreach (var avatar in downed) avatar.SetCurHp(GameConstants.FULL_HP, true);
        SaveRun();
        await Player.SendPacket(new PacketSyncRogueVirtualItemInfoScNotify(inst.Coin));
        await Player.SendPacket(new PacketSyncLineupNotify(lineup));
        return new ReviveRogueAvatarScRsp { PHNAANFIFGB = BuildReviveInfo() };
    }
}
