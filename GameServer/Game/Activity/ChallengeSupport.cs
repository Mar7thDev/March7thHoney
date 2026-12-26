using March7thHoney.Data;
using March7thHoney.Database;
using March7thHoney.Database.Avatar;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity;

internal static class ChallengeSupport
{
    // A trial exists only for this activity battle. Building it off the world-level row keeps failed team
    // validation, repeated starts and activity exits from editing a quest's saved trial roster.
    internal static SpecialAvatarInfo? CreateTrial(int id, int worldLevel)
    {
        if (!GameData.SpecialAvatarData.TryGetValue(id * 10 + worldLevel, out var row) ||
            !GameData.AvatarConfigData.ContainsKey(row.AvatarID)) return null;
        var trial = new SpecialAvatarInfo
        {
            SpecialAvatarId = id,
            AvatarId = row.AvatarID,
            BaseAvatarId = GameData.MultiplePathAvatarConfigData.GetValueOrDefault(row.AvatarID)?.BaseAvatarID ??
                           row.AvatarID
        };
        trial.PathInfos.Add(row.AvatarID, new PathInfo(row.AvatarID) { EnhanceId = row.EnhancedID });
        trial.CheckLevel(worldLevel);
        trial.GetCurPathInfo().GetSkillTree();
        return trial;
    }

    // The client may omit an assist UID from its battle statistics. A supplied UID must belong to
    // the actual helper in the server roster before the ordinary assistance-reward service runs.
    public static bool Matches(BattleStatistics stats, int ownerUid) =>
        stats.BattleAvatarList.Where(avatar =>
                avatar.AvatarType is AvatarType.AvatarAssistType or AvatarType.AvatarReturnAssistType)
            .All(avatar => ownerUid > 0 && (avatar.AssistUid == 0 || avatar.AssistUid == ownerUid));

    // Both challenge pickers offer a friend's published support roster. A support is identified by
    // its active path on the wire and by its base ID in the owner's publication list.
    public static FormalAvatarInfo? Resolve(PlayerInstance player, int uid, int id)
    {
        if (uid <= 0 || uid == player.Uid || id <= 0 || player.FriendManager?.FriendData is not { } friends ||
            !friends.FriendDetailList.ContainsKey(uid) || friends.BlackList.Contains(uid)) return null;
        var owner = DatabaseHelper.Instance?.GetInstance<AvatarData>(uid);
        var avatar = owner?.FindByAnyId(id);
        if (owner == null || avatar == null || !owner.AssistAvatars.Contains(avatar.BaseAvatarId)) return null;
        return id == avatar.AvatarId || id == avatar.BaseAvatarId ? avatar : null;
    }
}
