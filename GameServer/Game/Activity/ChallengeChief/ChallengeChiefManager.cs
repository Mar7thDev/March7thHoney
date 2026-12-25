using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Avatar;
using March7thHoney.Database.ChallengeChief;
using March7thHoney.Database.Lineup;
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

        // The client starts a challenge from its menus only, so a challenge battle still open here was abandoned.
        if (Player.BattleInstance != null && Player.BattleInstance.ChallengeChiefContext == null)
            return (Retcode.RetInBattleNow, null);
        if (!BattleManager.TryResolveStartStage(challenge.EventId, Player.Data.WorldLevel, out var stage) ||
            stage == null)
            return (Retcode.RetStageConfigNotExist, null);

        var members = team.Select(x => new ChallengeChiefTeamMember
        {
            AvatarType = (int)x.AvatarType,
            Id = (int)x.Id,
            AssistUid = (int)x.AssistUid
        }).ToList();
        if (members.Count == 0) return (Retcode.RetChallengeLineupEmpty, null);
        if (members.Count > GameConstants.MAX_LINEUP_AVATAR_COUNT) return (Retcode.RetReqParaInvalid, null);

        var slots = new List<LineupAvatarInfo>();
        var ownAvatars = new List<FormalAvatarInfo>();
        foreach (var member in members)
        {
            var avatar = member.AssistUid != 0
                ? DatabaseHelper.Instance!.GetInstance<AvatarData>(member.AssistUid)?.FindByAnyId(member.Id)
                : Player.AvatarManager!.GetFormalAvatar(member.Id);
            if (avatar == null) return (Retcode.RetAvatarNotExist, null);
            if (slots.Any(x => x.BaseAvatarId == avatar.BaseAvatarId)) return (Retcode.RetLineupAvatarAlreadyIn, null);

            slots.Add(new LineupAvatarInfo { BaseAvatarId = avatar.BaseAvatarId, AssistUid = member.AssistUid });
            if (member.AssistUid == 0) ownAvatars.Add(avatar);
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
            AvatarData = Player.AvatarManager!.Data
        };
        var battle = new BattleInstance(Player, lineup, [stage])
        {
            WorldLevel = Player.Data.WorldLevel,
            EventId = challenge.EventId,
            LeaderIndexOverride = 0,
            ChallengeChiefContext = new ChallengeChiefBattleContext(challenge, members)
        };
        foreach (var targetId in challenge.BattleTargetList)
            battle.AddBattleTarget(BattleTargetListKey, targetId, 0, Config.GetTarget(targetId)?.TargetParam ?? 0);

        battle.OnBattleEnd += OnBattleEnd;
        Player.QuestManager!.OnBattleStart(battle);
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
        var context = battle.ChallengeChiefContext;
        // Quitting shows no result page; the client leaves the challenge by itself.
        if (context == null || req.EndStatus is not (BattleEndStatus.BattleEndWin or BattleEndStatus.BattleEndLose))
            return;

        var challenge = context.Challenge;
        if (req.EndStatus == BattleEndStatus.BattleEndLose)
        {
            await Player.SendPacket(new PacketChallengeChiefSettleScNotify(challenge.ChallengeId));
            return;
        }

        if (!Data.Challenges.TryGetValue(challenge.ChallengeId, out var record))
            Data.Challenges[challenge.ChallengeId] =
                record = new ChallengeChiefRecord { ChallengeId = challenge.ChallengeId };

        var reached = GetReachedTargets(challenge, req);
        record.AchievedTargets.AddRange(reached.Except(record.AchievedTargets).ToList());

        // The record keeps the quickest clear and the team that made it.
        var actionValue = req.Stt?.TotalDelayCumulate ?? 0;
        if (record.Team.Count == 0 || actionValue < record.ConsumedActionValue)
        {
            record.Team = context.Team;
            record.ConsumedActionValue = actionValue;
            record.ConsumedRoundCount = (int)(req.Stt?.RoundCnt ?? 0);
        }

        if (challenge.MonsterGroupId != 0 && !Data.DiscoveredMonsterGroups.Contains(challenge.MonsterGroupId))
            Data.DiscoveredMonsterGroups.Add(challenge.MonsterGroupId);

        // Marked as paid before the first await, so nothing can pay them twice.
        var rewardIds = new List<int>();
        for (var i = 0; i < challenge.BattleTargetList.Count; i++)
        {
            var targetId = challenge.BattleTargetList[i];
            var rewardId = challenge.TargetRewardList.ElementAtOrDefault(i);
            if (rewardId == 0 || !record.AchievedTargets.Contains(targetId) ||
                record.RewardedTargets.Contains(targetId)) continue;
            record.RewardedTargets.Add(targetId);
            rewardIds.Add(rewardId);
        }

        MarkDirty();

        var rewards = new ItemList();
        foreach (var rewardId in rewardIds)
            rewards.ItemList_.AddRange(
                (await Player.InventoryManager!.HandleReward(rewardId)).Select(x => x.ToProto()));
        await Player.SendPacket(new PacketChallengeChiefSettleScNotify(record, rewards));
    }

    private static List<int> GetReachedTargets(ChallengeChiefRow challenge, PVEBattleResultCsReq req)
    {
        var reached = new List<int>();
        foreach (var target in req.Stt?.BattleTargetInfo.Values.SelectMany(x => x.BattleTargetList_) ?? [])
        {
            var targetId = (int)target.Id;
            if (challenge.BattleTargetList.Contains(targetId) && !reached.Contains(targetId) &&
                Config.GetTarget(targetId)?.IsReached(target.Progress) == true)
                reached.Add(targetId);
        }

        return reached;
    }

    #endregion
}
