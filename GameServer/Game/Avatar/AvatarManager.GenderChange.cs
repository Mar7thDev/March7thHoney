using March7thHoney.Data;
using March7thHoney.Database.Avatar;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Avatar;

/// <summary>The 5.0 in-game gender change (ChangeGender, client window StoryGenderChange).</summary>
public partial class AvatarManager
{
    /// <summary>
    ///     Saves a gender change requested by the client. The Trailblazer keeps the current path and the build of every
    ///     owned path. Nothing is synced or reloaded, unlike <see cref="SetHeroGender" />: the client restarts after the
    ///     change and reads the result at login. Returns false when the gender is not a change.
    /// </summary>
    public bool ChangeHeroGender(Gender gender)
    {
        if (gender is not (Gender.Man or Gender.Woman) || gender == Player.Data.CurrentGender) return false;
        var hero = GetHero();
        if (hero == null) return false;

        foreach (var pathId in hero.PathInfos.Keys.Where(TrailblazerAvatar.IsPath).ToList())
        {
            // Only the paths of the gender being left; each one is paired with its counterpart once.
            var counterpartId = TrailblazerAvatar.NormalizePathId(pathId, gender);
            if (counterpartId == pathId || !hero.EnsurePathInfo(counterpartId)) continue;
            SwapPathBuilds(hero.PathInfos[pathId], hero.PathInfos[counterpartId]);
        }

        RecordHeroGender(gender);
        hero.AvatarId = TrailblazerAvatar.NormalizePathId(
            TrailblazerAvatar.IsPath(hero.AvatarId) ? hero.AvatarId : TrailblazerAvatar.BaseAvatarId, gender);
        hero.CheckPathSkillTree();
        Player.Data.CurBasicType = hero.AvatarId;
        Player.Data.LastChangeGenderTime = Extensions.GetUnixSec();
        MarkDirty();
        return true;
    }

    /// <summary>
    ///     Exchanges Eidolons, traces, light cone and relics between the two gender variants of a path. Exchanging
    ///     instead of copying keeps a build an account already has on the other variant, and changing back restores
    ///     it. Skins stay, because each belongs to one variant.
    /// </summary>
    private void SwapPathBuilds(PathInfo first, PathInfo second)
    {
        (first.Rank, second.Rank) = (second.Rank, first.Rank);
        (first.EquipId, second.EquipId) = (second.EquipId, first.EquipId);
        (first.Relic, second.Relic) = (second.Relic, first.Relic);
        (first.EnhanceId, second.EnhanceId) = (second.EnhanceId, first.EnhanceId);
        (first.EnhanceInfos, second.EnhanceInfos) =
            (MoveSkillTrees(second, first.PathId), MoveSkillTrees(first, second.PathId));

        BindWornItems(first);
        BindWornItems(second);
    }

    /// <summary>
    ///     The skill trees of <paramref name="source" /> with the point IDs of <paramref name="targetPathId" />.
    ///     AvatarSkillTreeConfig numbers a Trailblazer point as path ID * 1000 + a suffix both genders share.
    /// </summary>
    private static Dictionary<int, EnhanceInfo> MoveSkillTrees(PathInfo source, int targetPathId)
    {
        var offset = (targetPathId - source.PathId) * 1000;
        return source.EnhanceInfos.ToDictionary(entry => entry.Key, entry => new EnhanceInfo(entry.Value.EnhanceId)
        {
            SkillTree = entry.Value.SkillTree
                .Where(skill => GameData.AvatarSkillTreeConfigData.ContainsKey((skill.Key + offset) * 100 + 1))
                .ToDictionary(skill => skill.Key + offset, skill => skill.Value)
        });
    }

    /// <summary>Points the worn items of a Trailblazer path at that path; the client shows the wearer from it.</summary>
    private void BindWornItems(PathInfo path)
    {
        var inventory = Player.InventoryManager!.Data;
        var worn = inventory.EquipmentItems.Where(item => item.UniqueId == path.EquipId)
            .Concat(inventory.RelicItems.Where(item => path.Relic.ContainsValue(item.UniqueId)));
        foreach (var item in worn)
            if (TrailblazerAvatar.IsPath(item.EquipAvatar))
                item.EquipAvatar = path.PathId;
    }
}
