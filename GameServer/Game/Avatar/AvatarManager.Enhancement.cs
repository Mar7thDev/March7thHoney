using March7thHoney.Data;
using March7thHoney.Data.Excel;
using March7thHoney.Database.Avatar;
using March7thHoney.GameServer.Game.LuaMod;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Avatar;

public partial class AvatarManager
{
    // AvatarEnhancedSeason 4, ActivityID 50170. AvatarEnhancedHintConfig assigns branch 1 to these paths.
    private static bool IsCodaPath(int pathId) => pathId is 1203 or 1222 or 1315 or 1317;

    /// <summary>Only a new grant gets the current default. Existing saves cannot distinguish a chosen zero from an old default.</summary>
    private static void SetNewAvatarEnhancement(FormalAvatarInfo avatar, AvatarConfigExcel config)
    {
        if (!IsCodaPath(config.AvatarID) || avatar.GetPathInfo(config.AvatarID) is not { } path ||
            BuildCodaTree(config, path, 1) is not { } enhanced) return;
        path.EnhanceInfos[1] = enhanced;
        path.EnhanceId = 1;
    }

    internal (Retcode Code, FormalAvatarInfo? Avatar, PathInfo? Path) SetEnhancement(uint avatarId, uint enhancedId)
    {
        if (avatarId is 0 or > int.MaxValue || enhancedId > int.MaxValue) return (Retcode.RetReqParaInvalid, null, null);
        var id = (int)avatarId;
        var mode = (int)enhancedId;
        var avatar = GetFormalAvatar(id);
        if (avatar == null) return (Retcode.RetAvatarNotExist, null, null);
        // A missing alternate path must not change the active one. Only the actual base ID can name it indirectly.
        var path = avatar.GetPathInfo(id) ?? (avatar.BaseAvatarId == id ? avatar.GetPathInfo(avatar.AvatarId) : null);
        if (path == null) return (Retcode.RetAvatarNotExist, null, null);
        if (!GameData.AvatarConfigData.TryGetValue(path.PathId, out var config) ||
            config.SkillTree.GetValueOrDefault(mode) is not { Count: > 0 } ||
            config.DefaultSkillTree.GetValueOrDefault(mode) is not { Count: > 0 })
            return (Retcode.RetReqParaInvalid, null, null);

        if (path.EnhanceId == mode) return (Retcode.RetSucc, avatar, path);
        if (IsCodaPath(path.PathId))
        {
            var next = BuildCodaTree(config, path, mode);
            if (next == null) return (Retcode.RetReqParaInvalid, null, null);
            path.EnhanceInfos[mode] = next;
        }
        else if (LuaModEngine.IsCustomEnhancement(path.PathId, mode) ||
                 LuaModEngine.IsCustomEnhancement(path.PathId, path.EnhanceId))
            LuaModEngine.CopyTraces(path, path.EnhanceId, mode);
        path.EnhanceId = mode;
        _ = path.GetSkillTree();
        MarkDirty();
        return (Retcode.RetSucc, avatar, path);
    }

    // The two forms assign different point IDs to corresponding trace anchors. Retain the highest level already
    // learned on either form and all unlocked minor traces, with the destination's own maximum and point IDs.
    private static EnhanceInfo? BuildCodaTree(AvatarConfigExcel config, PathInfo path, int mode)
    {
        if (mode is not (0 or 1) || config.SkillTree.GetValueOrDefault(mode) is not { Count: > 0 } targets ||
            config.SkillTree.GetValueOrDefault(1 - mode) is not { Count: > 0 } source ||
            config.DefaultSkillTree.GetValueOrDefault(mode) is not { Count: > 0 } defaults ||
            config.DefaultSkillTree.GetValueOrDefault(1 - mode) is not { Count: > 0 }) return null;
        var bySlot = new Dictionary<int, AvatarSkillTreeConfigExcel>();
        foreach (var point in targets)
        {
            var slot = point.GetMultiPointId();
            if (slot <= 0 || point.MaxLevel <= 0 || !bySlot.TryAdd(slot, point)) return null;
        }
        if (source.Count != targets.Count || !bySlot.Keys.ToHashSet().SetEquals(source.Select(p => p.GetMultiPointId())))
            return null;

        var next = new EnhanceInfo(mode);
        foreach (var point in defaults) next.SkillTree[point.PointID] = point.Level;
        foreach (var branch in new[] { 0, 1 })
        {
            if (!path.EnhanceInfos.TryGetValue(branch, out var saved)) continue;
            foreach (var (pointId, level) in saved.SkillTree)
            {
                if (level <= 0) continue;
                if (!GameData.AvatarSkillTreeConfigData.TryGetValue(pointId * 100 + 1, out var point) ||
                    point.AvatarID != path.PathId || !bySlot.TryGetValue(point.GetMultiPointId(), out var target))
                    return null;
                next.SkillTree[target.PointID] = Math.Max(next.SkillTree.GetValueOrDefault(target.PointID),
                    Math.Min(level, target.MaxLevel));
            }
        }
        return next;
    }
}
