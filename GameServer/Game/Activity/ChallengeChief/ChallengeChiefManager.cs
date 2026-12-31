using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Avatar;
using March7thHoney.Database.ChallengeChief;
using March7thHoney.Database.Inventory;
using March7thHoney.Database.Lineup;
using March7thHoney.GameServer.Game.Activity.Badge;
using March7thHoney.GameServer.Server.Packet.Send.Badge;
using March7thHoney.GameServer.Game.Battle;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.GameServer.Server.Packet.Send.ChallengeChief;
using March7thHoney.Proto;
using March7thHoney.Util;
using LineupInfo = March7thHoney.Database.Lineup.LineupInfo;

namespace March7thHoney.GameServer.Game.Activity.ChallengeChief;

/// <summary>The boss challenge a battle belongs to and the team the player sent.</summary>
public sealed class ChallengeChiefBattleContext(ChallengeChiefRow challenge, List<ChallengeChiefTeamMember> team)
{
    public ChallengeChiefRow Challenge { get; } = challenge;
    public List<ChallengeChiefTeamMember> Team { get; } = team;
    private int _settled;
    public bool TrySettle() => Interlocked.Exchange(ref _settled, 1) == 0;
}

/// <summary>
///     Ember Hunt (余烬讨伐, client namespace RPG.Client.ChallengeChief, commands 11006-11020). The player picks a boss
///     and a team of up to four, one of whom may be a friend's support character, and fights one battle; each target
///     reached is a star that is kept. The client reads the records from the data query and from the settlement notify,
///     and takes both as the challenge's whole progress.
/// </summary>
public class ChallengeChiefManager(PlayerInstance player) : BasePlayerComponent(player)
{
    /// <summary>The battle target list the other challenge modes put their star targets in.</summary>
    private const int BattleTargetListKey = 5;

    /// <summary>Half energy (0..10000), as in the other challenge modes.</summary>
    private const int StartEnergy = 5000;

    private static readonly Logger Logger = new("ChallengeChief");

    public PlayerChallengeChiefData Data { get; } =
        DatabaseHelper.Instance!.GetInstanceOrCreateNew<PlayerChallengeChiefData>(player.Uid);

    /// <summary>
    ///     The challenge entered and not left yet; 0 = none. It is not saved: while it is set the client treats every
    ///     battle as this challenge's (DBOJJGGKJHP.CLAJNFPLPHA), and after a relogin that battle no longer exists.
    /// </summary>
    public int CurrentChallengeId { get; private set; }

    private static ChallengeChiefConfig Config => GameData.ChallengeChiefConfig;

    private void MarkDirty() => DatabaseHelper.MarkDirty(Player.Uid);

    #region Protocol

    /// <summary>One challenge as the client's LHPJLAFMKCI.KODEOELAMJF reads it.</summary>
    public static IDPPAPOCFAG ToRecordProto(ChallengeChiefRecord record)
    {
        var proto = new IDPPAPOCFAG
        {
            DGAJAEMIAAI = (uint)record.ChallengeId,
            LIHEPONEGOB = record.ConsumedActionValue,
            MEBBLBMFJMP = (uint)record.ConsumedRoundCount
        };
        proto.KGJINKOJGMI.AddRange(record.AchievedTargets.Select(x => (uint)x));
        proto.KHBJOAHCCCE.AddRange(record.Team.Select(x => new AvatarIdentifier
        {
            AvatarType = (AvatarType)x.AvatarType,
            Id = (uint)x.Id,
            AssistUid = (uint)x.AssistUid
        }));
        return proto;
    }

    #endregion

    #region Challenge

    /// <summary>
    ///     Start (11009). The reply carries no battle and the client sends nothing after it, so the caller pushes the
    ///     returned battle as SceneEnterStageScRsp, which the client enters whether or not it asked for a stage.
    /// </summary>
    public (Retcode, BattleInstance?) StartChallenge(int challengeId, IEnumerable<AvatarIdentifier> team)
    {
        var challenge = Config.GetChallenge(challengeId);
        if (challenge == null)
        {
            Logger.Warn($"uid {Player.Uid}: challenge {challengeId} is not in Config/Custom/ChallengeChief.json");
            return (Retcode.RetChallengeNotExist, null);
        }

        if (Player.BattleInstance != null || Player.ChallengeManager?.ChallengeInstance != null)
            return (Retcode.RetInBattleNow, null);
        if (Player.QuestManager?.FuncUnlockChecker.GetUnlockStatus(1206) != true)
            return (Retcode.RetChallengeNotUnlock, null);
        if (Player.AvatarManager is not { } avatars || Player.QuestManager is not { } quests)
            return (Retcode.RetFail, null);
        if (!BattleManager.TryResolveStartStage(challenge.EventId, Player.Data.WorldLevel, out var stage) ||
            stage == null || stage.MonsterList.Count == 0 || challenge.BattleTargetList.Count == 0 ||
            challenge.BattleTargetList.Any(id => Config.GetTarget(id) == null))
            return (Retcode.RetStageConfigNotExist, null);

        var requested = team.ToList();
        if (requested.Count == 0) return (Retcode.RetChallengeLineupEmpty, null);
        if (requested.Count > GameConstants.MAX_LINEUP_AVATAR_COUNT || requested.Count(row => row.AssistUid != 0) > 1)
            return (Retcode.RetReqParaInvalid, null);

        var slots = new List<LineupAvatarInfo>();
        var members = new List<ChallengeChiefTeamMember>();
        var ownAvatars = new List<FormalAvatarInfo>();
        foreach (var member in requested)
        {
            if (member.Id is 0 or > int.MaxValue || member.AssistUid > int.MaxValue)
                return (Retcode.RetReqParaInvalid, null);
            var type = member.AssistUid == 0 ? AvatarType.AvatarFormalType : AvatarType.AvatarAssistType;
            // An own avatar with several paths can arrive as AvatarFixedPathType, and one the client offers at full
            // level as AvatarUpgradeAvailableType.
            if (member.AvatarType != type &&
                (type != AvatarType.AvatarFormalType || member.AvatarType is not
                    (AvatarType.AvatarFixedPathType or AvatarType.AvatarUpgradeAvailableType)))
                return (Retcode.RetChallengeLineupAvatarTypeInvalid, null);
            var id = (int)member.Id;
            var owner = (int)member.AssistUid;
            var avatar = owner == 0 ? avatars.GetFormalAvatar(id) : ChallengeSupport.Resolve(Player, owner, id);
            if (avatar == null || id != avatar.AvatarId && id != avatar.BaseAvatarId)
                return (Retcode.RetAvatarNotExist, null);
            if (slots.Any(x => x.BaseAvatarId == avatar.BaseAvatarId)) return (Retcode.RetLineupAvatarAlreadyIn, null);
            slots.Add(new LineupAvatarInfo { BaseAvatarId = avatar.BaseAvatarId, AssistUid = owner });
            members.Add(new ChallengeChiefTeamMember { AvatarType = (int)type, Id = avatar.AvatarId, AssistUid = owner });
            if (owner == 0) ownAvatars.Add(avatar);
        }

        // An extra lineup fights with its own HP and energy, so the overworld team is left as it is.
        foreach (var avatar in ownAvatars)
        {
            avatar.SetCurHp(GameConstants.FULL_HP, true);
            avatar.SetCurSp(StartEnergy, true);
        }

        var lineup = new LineupInfo
        {
            LineupType = (int)ExtraLineupType.LineupActivity,
            LeaderAvatarId = slots[0].BaseAvatarId,
            BaseAvatars = slots,
            AvatarData = avatars.Data
        };
        var battle = new BattleInstance(Player, lineup, [stage])
        {
            WorldLevel = Player.Data.WorldLevel,
            EventId = challenge.EventId,
            LeaderIndexOverride = 0,
            ChallengeChiefContext = new ChallengeChiefBattleContext(challenge, members),
            ActivityResultValidator = request => request.EndStatus == BattleEndStatus.BattleEndQuit ||
                request.EndStatus is BattleEndStatus.BattleEndWin or BattleEndStatus.BattleEndLose &&
                request.Stt is { RoundCnt: <= int.MaxValue } stats &&
                double.IsFinite(stats.TotalDelayCumulate) && stats.TotalDelayCumulate >= 0 &&
                ChallengeSupport.Matches(stats, members.Find(member => member.AssistUid != 0)?.AssistUid ?? 0)
        };
        foreach (var targetId in challenge.BattleTargetList)
            battle.AddBattleTarget(BattleTargetListKey, targetId, 0, Config.GetTarget(targetId)?.TargetParam ?? 0);

        battle.OnBattleEnd += OnBattleEnd;
        quests.OnBattleStart(battle);
        Player.BattleInstance = battle;
        CurrentChallengeId = challengeId;
        return (Retcode.RetSucc, battle);
    }

    /// <summary>Leave (11020): the client left the result page or gave the challenge up.</summary>
    public void LeaveChallenge()
    {
        CurrentChallengeId = 0;
        if (Player.BattleInstance?.ChallengeChiefContext != null) Player.BattleInstance = null;
    }

    private async ValueTask OnBattleEnd(BattleInstance battle, PVEBattleResultCsReq req)
    {
        if (battle.ChallengeChiefContext is not { } context || !context.TrySettle()) return;
        if (req.EndStatus == BattleEndStatus.BattleEndQuit)
        {
            CurrentChallengeId = 0;
            return;
        }

        var challenge = context.Challenge;
        if (req.EndStatus != BattleEndStatus.BattleEndWin)
        {
            await Player.SendPacket(new PacketChallengeChiefSettleScNotify(challenge.ChallengeId));
            return;
        }

        if (Player.InventoryManager is not { } inventory) return;
        List<ItemData> granted = [];
        ChallengeChiefRecord record;
        bool badge;
        lock (Data)
        {
            var before = ChallengeBadges.ChiefStars(this);
            var previous = Data.Challenges;
            var previousDiscovery = Data.DiscoveredMonsterGroups;
            var old = previous.GetValueOrDefault(challenge.ChallengeId) ?? new ChallengeChiefRecord();
            var reached = GetReachedTargets(challenge, req);
            var quicker = old.Team.Count == 0 || req.Stt.TotalDelayCumulate < old.ConsumedActionValue;
            record = new ChallengeChiefRecord
            {
                ChallengeId = challenge.ChallengeId,
                AchievedTargets = old.AchievedTargets.Union(reached).ToList(),
                RewardedTargets = [.. old.RewardedTargets],
                Team = quicker ? context.Team : old.Team,
                ConsumedActionValue = quicker ? req.Stt.TotalDelayCumulate : old.ConsumedActionValue,
                ConsumedRoundCount = quicker ? (int)req.Stt.RoundCnt : old.ConsumedRoundCount
            };
            var updated = new Dictionary<int, ChallengeChiefRecord>(previous) { [record.ChallengeId] = record };
            var discoveries = challenge.MonsterGroupId > 0 && !previousDiscovery.Contains(challenge.MonsterGroupId)
                ? new List<int>(previousDiscovery) { challenge.MonsterGroupId }
                : previousDiscovery;
            var unpaid = challenge.BattleTargetList.Where(id => record.AchievedTargets.Contains(id) &&
                !record.RewardedTargets.Contains(id)).Distinct().ToList();
            var rewards = unpaid.Select(id => challenge.TargetRewardList
                .ElementAtOrDefault(challenge.BattleTargetList.IndexOf(id))).ToList();

            void SaveResult()
            {
                Data.Challenges = updated;
                Data.DiscoveredMonsterGroups = discoveries;
            }

            // A missing row or a failed inventory transaction must leave every unpaid star retryable.
            // Keep the earned result in either case. The next clear retries it, even if the new time is slower.
            var paid = unpaid.Count > 0 && rewards.All(id => id > 0) &&
                       inventory.CommitFixedRewards(rewards, Data, () =>
                       {
                           record.RewardedTargets = [.. old.RewardedTargets, .. unpaid];
                           SaveResult();
                       }, () =>
                       {
                           record.RewardedTargets = [.. old.RewardedTargets];
                           Data.Challenges = previous;
                           Data.DiscoveredMonsterGroups = previousDiscovery;
                       }, out granted) == Retcode.RetSucc;
            if (!paid)
            {
                SaveResult();
                MarkDirty();
            }
            badge = ChallengeBadges.EarnedChiefBadge(before, ChallengeBadges.ChiefStars(this));
        }

        if (granted.Count > 0) await inventory.NotifyFixedRewards(granted);
        var items = new ItemList();
        items.ItemList_.AddRange(granted.Select(item => item.ToProto()));
        await Player.SendPacket(new PacketChallengeChiefSettleScNotify(record, items));
        if (badge) await Player.SendPacket(new PacketBadgeInfoScNotify(Player));
    }

    private static IEnumerable<int> GetReachedTargets(ChallengeChiefRow challenge, PVEBattleResultCsReq request)
    {
        var stats = request.Stt;
        stats.BattleTargetInfo.TryGetValue(BattleTargetListKey, out var reports);
        foreach (var id in challenge.BattleTargetList)
        {
            var target = Config.GetTarget(id);
            if (target == null) continue;
            // Both 4.8.51 bosses have a defeat objective and a round ceiling. BattleTargetConfig marks
            // all three rows GreaterEqual, but the third objective explicitly requires at most three rounds.
            if (id is 6006011 or 6006021 ||
                (id is 6006013 or 6006023 ? stats.RoundCnt > 0 && stats.RoundCnt <= target.TargetParam
                    : reports?.BattleTargetList_.Any(report => report.Id == id && target.IsReached(report.Progress)) == true))
                yield return id;
        }
    }

    #endregion
}
