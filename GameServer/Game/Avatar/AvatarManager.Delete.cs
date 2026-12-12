using March7thHoney.Data;
using March7thHoney.Database;
using March7thHoney.Database.Inventory;
using March7thHoney.Database.Lineup;
using March7thHoney.GameServer.Server.Packet.Send.Avatar;
using March7thHoney.GameServer.Server.Packet.Send.Lineup;
using March7thHoney.GameServer.Server.Packet.Send.PlayerSync;

namespace March7thHoney.GameServer.Game.Avatar;

public enum DeleteAvatarStatus { Success, NotFound, ProtectedAvatar, LastAvatar, Busy }

public partial class AvatarManager
{
    public DeleteAvatarStatus CheckDeleteAvatar(int avatarId)
    {
        var baseId = GameData.MultiplePathAvatarConfigData.GetValueOrDefault(avatarId)?.BaseAvatarID ??
                     Data.FindByAnyId(avatarId)?.BaseAvatarId ?? avatarId;
        if (baseId == TrailblazerAvatar.BaseAvatarId ||
            avatarId is >= TrailblazerAvatar.BaseAvatarId and <= TrailblazerAvatar.LastPathId)
            return DeleteAvatarStatus.ProtectedAvatar;
        if (avatarId <= 0 || Data.FormalAvatars.All(a => a.BaseAvatarId != baseId))
            return DeleteAvatarStatus.NotFound;
        if (Data.FormalAvatars.All(a => a.BaseAvatarId == baseId)) return DeleteAvatarStatus.LastAvatar;
        if (Player.BattleInstance != null || Player.ChallengeManager?.ChallengeInstance != null ||
            Player.GridFightManager?.Session != null || Player.LineupManager?.Data.CurExtraLineup >= 0)
            return DeleteAvatarStatus.Busy;
        return DeleteAvatarStatus.Success;
    }

    public async ValueTask<DeleteAvatarStatus> DeleteAvatar(int avatarId)
    {
        if (Player.InventoryManager is not { } bag || Player.LineupManager is not { } teams)
            return DeleteAvatarStatus.Busy;

        var released = new List<ItemData>();
        var changed = new List<LineupInfo>();
        lock (_exRankActivationGate)
        {
            var status = CheckDeleteAvatar(avatarId);
            if (status != DeleteAvatarStatus.Success) return status;
            var baseId = GameData.MultiplePathAvatarConfigData.GetValueOrDefault(avatarId)?.BaseAvatarID ??
                         Data.FindByAnyId(avatarId)?.BaseAvatarId ?? avatarId;
            var removed = Data.FormalAvatars.Where(a => a.BaseAvatarId == baseId).ToList();
            var ids = removed.SelectMany(a => a.PathInfos.Keys).Concat(removed.Select(a => a.AvatarId))
                .Concat(GameData.MultiplePathAvatarConfigData.Values.Where(p => p.BaseAvatarID == baseId)
                    .Select(p => p.AvatarID)).Append(baseId).ToHashSet();
            var paths = removed.SelectMany(a => a.PathInfos.Values).ToList();
            var cones = paths.Select(p => p.EquipId).Where(id => id > 0).ToHashSet();
            var relics = paths.SelectMany(p => p.Relic.Values).Where(id => id > 0).ToHashSet();
            var inventory = bag.Data;
            // A stale forward reference must not unequip another character's item.
            released.AddRange(inventory.EquipmentItems.Where(i => ids.Contains(i.EquipAvatar) ||
                i.EquipAvatar == 0 && cones.Contains(i.UniqueId)));
            released.AddRange(inventory.RelicItems.Where(i => ids.Contains(i.EquipAvatar) ||
                i.EquipAvatar == 0 && relics.Contains(i.UniqueId)));
            var bindings = released.Select(i => (Item: i, i.EquipAvatar)).ToList();
            var before = (Data.FormalAvatars, Data.ExRankIds, Data.AssistAvatars, Data.DisplayAvatars,
                inventory.RelicPlans, inventory.RelicPresetPlans);
            var remaining = Data.FormalAvatars.Where(a => a.BaseAvatarId != baseId).ToList();
            var replacement = remaining.FirstOrDefault(a => !IsHeroGenderPending || a.BaseAvatarId != TrailblazerAvatar.BaseAvatarId);
            if (replacement == null) return DeleteAvatarStatus.LastAvatar;
            var priorTeams = teams.Data.Lineups.Values.Where(t => t.BaseAvatars?.Any(Owned) == true)
                .Select(t => (Team: t, t.BaseAvatars, t.LeaderAvatarId)).ToList();
            bool Owned(LineupAvatarInfo slot) =>
                slot.AssistUid == 0 && slot.SpecialAvatarId == 0 && ids.Contains(slot.BaseAvatarId);

            DatabaseHelper.UpdateInstancesAtomically(Player.Uid, () =>
            {
                foreach (var item in released) item.EquipAvatar = 0;
                inventory.RelicPlans = inventory.RelicPlans.Where(p => !ids.Contains(p.Value.EquipAvatar)).ToDictionary();
                inventory.RelicPresetPlans = inventory.RelicPresetPlans.Where(p => !ids.Contains(p.Value.AvatarId)).ToDictionary();
                Data.AssistAvatars = Data.AssistAvatars.Where(id => !ids.Contains(id)).ToList();
                Data.DisplayAvatars = Data.DisplayAvatars.Where(id => !ids.Contains(id)).ToList();
                Data.ExRankIds = Data.ExRankIds.Where(p => !ids.Contains(p.Key)).ToDictionary();
                Data.FormalAvatars = remaining;
                foreach (var (team, slots, leader) in priorTeams)
                {
                    var next = (slots ?? []).Where(slot => !Owned(slot)).ToList();
                    if (next.Count == 0 && team == teams.GetCurLineup())
                        next.Add(new LineupAvatarInfo { BaseAvatarId = replacement.BaseAvatarId });
                    team.BaseAvatars = next;
                    if (next.All(slot => slot.BaseAvatarId != leader))
                        team.LeaderAvatarId = next.FirstOrDefault()?.BaseAvatarId ?? 0;
                    changed.Add(team);
                }
            }, () =>
            {
                foreach (var (item, owner) in bindings) item.EquipAvatar = owner;
                foreach (var (team, slots, leader) in priorTeams)
                    (team.BaseAvatars, team.LeaderAvatarId) = (slots, leader);
                (Data.FormalAvatars, Data.ExRankIds, Data.AssistAvatars, Data.DisplayAvatars,
                    inventory.RelicPlans, inventory.RelicPresetPlans) = before;
            }, Data, inventory, teams.Data);
        }

        teams.RecalculateExtraMpCount();
        if (released.Count > 0) await Player.SendPacket(new PacketPlayerSyncScNotify(released));
        foreach (var lineup in changed) await Player.SendPacket(new PacketSyncLineupNotify(lineup));
        if (Player.SceneInstance != null && teams.GetCurLineup() is { } current && changed.Contains(current))
            await Player.SceneInstance.SyncLineup();
        await Player.SendPacket(new PacketGetAvatarDataScRsp(Player));
        return DeleteAvatarStatus.Success;
    }
}
