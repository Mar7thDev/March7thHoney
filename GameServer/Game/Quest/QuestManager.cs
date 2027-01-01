using March7thHoney.Data;
using March7thHoney.Data.Excel;
using March7thHoney.Database;
using March7thHoney.Database.Inventory;
using March7thHoney.Database.Quests;
using March7thHoney.Enums.Item;
using March7thHoney.Enums.Mission;
using March7thHoney.Enums.Quest;
using March7thHoney.GameServer.Game.Activity.BoxingClub;
using March7thHoney.GameServer.Game.Activity.PlayerReturn;
using March7thHoney.GameServer.Game.Battle;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet.Send.PlayerSync;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Quest;

public class QuestManager(PlayerInstance player) : BasePlayerManager<QuestData>(player)
{
    /// <summary>QuestData.QuestType of the daily training (每日实训) quests.</summary>
    public const int DailyQuestType = QuestDefaults.DailyQuestType;

    public FuncUnlockChecker FuncUnlockChecker { get; } = new(player);
    public List<QuestInfo> WaitToSync { get; } = [];
    internal int AcceptanceVersion { get; private set; }

    private static readonly Logger Logger = new("Quest");

    private bool _acceptingByCondition;
    private int _evaluationDepth;

    private QuestInfo? GetActivityQuest(int questId) => Player.B51RacingManager?.GetQuestInfo(questId) ?? Player.MechCraftManager?.GetQuestInfo(questId);
    private bool IsActivityQuest(int questId) => GetActivityQuest(questId) != null;

    #region Handler

    public void OnBattleStart(BattleInstance instance)
    {
        foreach (var questId in GetRunningQuestIds())
        {
            var questExcel = GameData.QuestDataData.GetValueOrDefault(questId);
            if (questExcel == null) continue;
            var finishWayExcel = GameData.FinishWayData.GetValueOrDefault(questExcel.FinishWayID);
            if (finishWayExcel == null) continue;
            if (finishWayExcel.FinishType == MissionFinishTypeEnum.BattleChallenge)
                foreach (var target in finishWayExcel.ParamIntList)
                    instance.AddBattleTarget(2, target, GetQuestProgress(questExcel.QuestID), finishWayExcel.Progress);
        }
    }

    #endregion

    #region Actions

    /// <summary>
    ///     Resolve story prerequisites before gameplay can report its first event. In particular, the
    ///     achievement tree depends on quest 4000001 (finish 1000201), even on mission-disabled servers.
    ///     Waiting for the first heartbeat would discard any one-shot event received before then.
    /// </summary>
    public async ValueTask ReconcileStoryPrerequisites()
    {
        if (!ConfigManager.Config.ServerOption.EnableQuest || Player.MissionManager is not { } missions) return;
        var required = GameData.QuestDataData.Values
            .Where(q => q.UnlockType == QuestUnlockTypeEnum.FinishQuest)
            .SelectMany(q => q.UnlockParamList).Distinct();
        foreach (var id in required)
        {
            if (!GameData.QuestDataData.TryGetValue(id, out var quest) ||
                !GameData.FinishWayData.TryGetValue(quest.FinishWayID, out var way) ||
                way.FinishType != MissionFinishTypeEnum.FinishMission || way.Progress <= 0 ||
                GetQuestStatus(id) != QuestStatus.QuestDoing) continue;
            var completed = way.ParamIntList.Distinct().Count(main =>
                missions.GetMainMissionStatus(main) == MissionPhaseEnum.Finish);
            if (completed >= way.Progress) await FinishQuest(id);
        }
    }

    public async ValueTask AcceptQuestByCondition()
    {
        if (!ConfigManager.Config.ServerOption.EnableQuest) return;

        _acceptingByCondition = true;
        try
        {
            var syncList = new List<QuestInfo>();
            // A pass accepts every quest whose gate is already open; a newly accepted quest can finish from
            // stored state and open another gate, so repeat until a pass accepts nothing. Syncs happen once below.
            while (true)
            {
                var accepted = 0;
                foreach (var quest in GameData.QuestDataData.Values)
                {
                    if (IsActivityQuest(quest.QuestID)) continue;
                    if (HasQuest(quest.QuestID)) continue; // Already accepted, or held implicitly
                    // Daily training quests are handed out only by the daily roll (DailyActiveManager), 8 per day.
                    if (quest.QuestType == DailyQuestType) continue;
                    QuestInfo? acceptQuest = null;
                    switch (quest.UnlockType)
                    {
                        case QuestUnlockTypeEnum.AutoUnlock: // held implicitly, see QuestDefaults
                            break;
                        case QuestUnlockTypeEnum.FinishMission:
                            var accept = true;

                            foreach (var missionId in quest.UnlockParamList)
                                if (Player.MissionManager!.GetMainMissionStatus(missionId) != MissionPhaseEnum.Finish)
                                {
                                    accept = false;
                                    break;
                                }

                            if (accept) acceptQuest = await AcceptQuest(quest.QuestID, false);
                            break;
                        case QuestUnlockTypeEnum.FinishQuest:
                            var accept2 = true;

                            foreach (var questId in quest.UnlockParamList)
                                if (GetQuestStatus(questId) != QuestStatus.QuestFinish &&
                                    GetQuestStatus(questId) != QuestStatus.QuestClose)
                                {
                                    accept2 = false;
                                    break;
                                }

                            if (accept2) acceptQuest = await AcceptQuest(quest.QuestID, false);
                            break;
                        case QuestUnlockTypeEnum.ManualUnlock: // what triggers this is not known
                            break;
                        case QuestUnlockTypeEnum.BattlePassWeekly:
                        case QuestUnlockTypeEnum.CakeCatchNotFinish:
                        case QuestUnlockTypeEnum.Unknown:
                        default:
                            break;
                    }

                    if (acceptQuest != null)
                    {
                        syncList.Add(acceptQuest);
                        accepted++;
                    }
                }

                if (accepted == 0) break;
            }

            if (syncList.Count > 0)
                await Player.SendPacket(new PacketPlayerSyncScNotify(syncList));
            await SyncQuest();
        }
        finally
        {
            _acceptingByCondition = false;
        }
    }

    /// <summary>
    ///     Puts a quest record into <paramref name="status" /> with its progress cleared, creating the record if it
    ///     does not exist. Used by the daily roll to re-arm and expire repeatable quests, which AcceptQuest refuses
    ///     because a record already exists. Returns the changed record for syncing.
    /// </summary>
    public QuestInfo ResetQuestState(int questId, QuestStatus status)
    {
        if (!Data.Quests.TryGetValue(questId, out var questInfo))
            questInfo = Data.Quests.GetOrAdd(questId, id => new QuestInfo { QuestId = id });

        questInfo.QuestStatus = status;
        if (status == QuestStatus.QuestDoing)
        {
            AcceptanceVersion++;
            questInfo.Progress = 0;
            questInfo.FinishTime = 0;
        }

        WaitToSync.Remove(questInfo);
        MarkQuestDataDirty();
        return questInfo;
    }

    public async ValueTask<QuestInfo?> AcceptQuest(int questId, bool sync = true)
    {
        if (GetActivityQuest(questId) is { } activityQuest)
        {
            if (sync) await Player.SendPacket(new PacketPlayerSyncScNotify(activityQuest));
            return activityQuest;
        }
        if (!ConfigManager.Config.ServerOption.EnableQuest) return null;

        GameData.QuestDataData.TryGetValue(questId, out var questExcel);
        if (questExcel == null) return null;

        if (HasQuest(questId)) return null;

        var questInfo = new QuestInfo
        {
            QuestId = questId,
            QuestStatus = QuestStatus.QuestDoing,
            Progress = 0
        };

        if (!Data.Quests.TryAdd(questId, questInfo)) return null; // accepted concurrently
        AcceptanceVersion++;
        MarkQuestDataDirty();

        if (sync) await Player.SendPacket(new PacketPlayerSyncScNotify(questInfo));

        // State-counted conditions can already be satisfied when the quest is accepted (for example a
        // SubMissionFinishCnt achievement unlocked by a finished main mission). Evaluate those here; the
        // handlers that need a live event no-op on a null argument, and the allow-list keeps recursion bounded.
        GameData.FinishWayData.TryGetValue(questExcel.FinishWayID, out var finishWayExcel);
        if (finishWayExcel != null &&
            (finishWayExcel.FinishType is MissionFinishTypeEnum.SubMissionFinishCnt or
                MissionFinishTypeEnum.FinishQuest or MissionFinishTypeEnum.FinishMission) &&
            March7thHoney.GameServer.Game.Mission.MissionManager.FinishTypeHandlers.TryGetValue(
                finishWayExcel.FinishType, out var finishTypeHandler))
        {
            _evaluationDepth++;
            if (_evaluationDepth > 64)
            {
                Logger.Debug($"Skipping evaluate-on-accept for quest {questId} at depth {_evaluationDepth}");
            }
            else
            {
                try
                {
                    await finishTypeHandler.HandleQuestFinishType(Player, questExcel, finishWayExcel, null);
                }
                catch (Exception)
                {
                    // Keep acceptance working even if one handler cannot evaluate without its event.
                }
            }
            _evaluationDepth--;
        }

        if (!_acceptingByCondition) await SyncQuest();

        return questInfo;
    }

    public async ValueTask FinishQuest(int questId, bool push = true)
    {
        if (IsActivityQuest(questId)) return;
        if (!ConfigManager.Config.ServerOption.EnableQuest) return;

        GameData.QuestDataData.TryGetValue(questId, out var questExcel);
        if (questExcel == null) return;
        GameData.FinishWayData.TryGetValue(questExcel.FinishWayID, out var finishWayExcel);
        if (finishWayExcel == null) return;

        if (!TryGetQuest(questId, out var questInfo)) return;
        if (questInfo.QuestStatus != QuestStatus.QuestDoing) return;

        questInfo = Materialize(questInfo);
        questInfo.QuestStatus = QuestStatus.QuestFinish;
        questInfo.Progress = finishWayExcel.Progress;
        questInfo.FinishTime = DateTime.Now.ToUnixSec();
        MarkQuestDataDirty();
        if (push)
            await Player.SendPacket(new PacketPlayerSyncScNotify(questInfo));
        else
            WaitToSync.SafeAdd(questInfo);

        if (!_acceptingByCondition) await AcceptQuestByCondition();
        await UpdateMilestones(questId, false, push);
    }

    public async ValueTask<Retcode> FinishQuestByClient(int questId)
    {
        if (IsActivityQuest(questId)) return Retcode.RetSucc;
        if (!ConfigManager.Config.ServerOption.EnableQuest) return Retcode.RetSucc;

        GameData.QuestDataData.TryGetValue(questId, out var questExcel);
        if (questExcel == null) return Retcode.RetFail;
        GameData.FinishWayData.TryGetValue(questExcel.FinishWayID, out var finishWayExcel);
        if (finishWayExcel == null) return Retcode.RetQuestStatusError;
        if (finishWayExcel.FinishType != MissionFinishTypeEnum.AutoFinish &&
            finishWayExcel.FinishType != MissionFinishTypeEnum.TimeLineSetStateCnt &&
            finishWayExcel.FinishType != MissionFinishTypeEnum.FinishQuestByClient) return Retcode.RetQuestStatusError;

        if (!TryGetQuest(questId, out var questInfo)) return Retcode.RetQuestNotAccept;
        if (questInfo.QuestStatus != QuestStatus.QuestDoing) return Retcode.RetQuestStatusError;

        questInfo = Materialize(questInfo);
        questInfo.QuestStatus = QuestStatus.QuestFinish;
        questInfo.Progress = finishWayExcel.Progress;
        questInfo.FinishTime = DateTime.Now.ToUnixSec();
        MarkQuestDataDirty();
        await Player.SendPacket(new PacketPlayerSyncScNotify(questInfo));

        if (!_acceptingByCondition) await AcceptQuestByCondition();
        await UpdateMilestones(questId, false);

        return Retcode.RetSucc;
    }

    private bool ExpiredReturnQuest(int questId) => PlayerReturnRules.MatchesQuest(questId) &&
        Player.GetComponentOrDefault<PlayerReturnManager>()?.IsOpen != true;

    public async ValueTask<(Retcode, List<ItemData>?)> TakeQuestReward(int questId)
    {
        if (!BoxingClubRules.QuestEnabled(Player, questId)) return (Retcode.RetBoxingClubChallengeNotOpen, null);
        if (ExpiredReturnQuest(questId)) return (Retcode.RetPlayerReturnNotOpen, null);
        if (Player.B51RacingManager?.ManagesQuest(questId) == true)
            return await Player.B51RacingManager.TakeQuestReward(questId);
        if (Player.MechCraftManager?.ManagesQuest(questId) == true)
            return await Player.MechCraftManager.TakeQuestReward(questId);
        GameData.QuestDataData.TryGetValue(questId, out var questExcel);
        if (questExcel == null) return (Retcode.RetFail, null);

        if (!TryGetQuest(questId, out var questInfo))
        {
            if (ConfigManager.Config.ServerOption.EnableQuest) return (Retcode.RetQuestNotAccept, null);
            questInfo = AutoFinishDisabledQuest(questExcel);
        }

        if (questInfo.QuestStatus == QuestStatus.QuestClose) return (Retcode.RetQuestRewardAlreadyTaken, null);
        if (questInfo.QuestStatus != QuestStatus.QuestFinish) return (Retcode.RetQuestNotFinish, null);

        questInfo.QuestStatus = QuestStatus.QuestClose; // Close the quest after taking the reward
        MarkQuestDataDirty();

        // handle reward
        var items = await GrantQuestReward(questExcel);
        if (items == null)
        {
            questInfo.QuestStatus = QuestStatus.QuestFinish;
            MarkQuestDataDirty();
            return (Retcode.RetFail, null);
        }

        await Player.SendPacket(new PacketPlayerSyncScNotify(questInfo));
        await UpdateMilestones(questId, true);

        return (Retcode.RetSucc, items);
    }

    public async ValueTask<(Retcode, List<ItemData>)> TakeQuestOptionalReward(int questId, int optionalRewardId)
    {
        if (!BoxingClubRules.QuestEnabled(Player, questId)) return (Retcode.RetBoxingClubChallengeNotOpen, []);
        if (ExpiredReturnQuest(questId)) return (Retcode.RetPlayerReturnNotOpen, []);
        if (Player.B51RacingManager?.ManagesQuest(questId) == true)
        {
            if (optionalRewardId != 0) return (Retcode.RetReqParaInvalid, []);
            var (retcode, granted) = await Player.B51RacingManager.TakeQuestReward(questId);
            return (retcode, granted ?? []);
        }
        if (Player.MechCraftManager?.ManagesQuest(questId) == true)
        {
            if (optionalRewardId != 0) return (Retcode.RetFail, []);
            var (retcode, granted) = await Player.MechCraftManager.TakeQuestReward(questId);
            return (retcode, granted ?? []);
        }
        var rewards = new List<ItemData>();

        GameData.QuestDataData.TryGetValue(questId, out var questExcel);
        if (questExcel == null) return (Retcode.RetFail, rewards);

        // QuestData defines no per-quest optional reward choices, so the only grant a quest allows is its
        // configured RewardID; a client-chosen id would otherwise let any reward package or item be claimed.
        if (optionalRewardId != 0) return (Retcode.RetReqParaInvalid, rewards);

        if (!TryGetQuest(questId, out var questInfo))
        {
            if (ConfigManager.Config.ServerOption.EnableQuest) return (Retcode.RetQuestNotAccept, rewards);
            questInfo = AutoFinishDisabledQuest(questExcel);
        }

        if (questInfo.QuestStatus == QuestStatus.QuestClose) return (Retcode.RetQuestRewardAlreadyTaken, rewards);
        if (questInfo.QuestStatus != QuestStatus.QuestFinish) return (Retcode.RetQuestNotFinish, rewards);

        questInfo.QuestStatus = QuestStatus.QuestClose;
        MarkQuestDataDirty();

        if (questExcel.RewardID != 0)
        {
            var granted = await GrantQuestReward(questExcel);
            if (granted == null)
            {
                questInfo.QuestStatus = QuestStatus.QuestFinish;
                MarkQuestDataDirty();
                return (Retcode.RetFail, []);
            }
            if (granted.Count > 0) rewards.AddRange(granted);
            else AppendRewardPreview(questExcel.RewardID, rewards);
        }

        await Player.SendPacket(new PacketPlayerSyncScNotify(questInfo));
        await UpdateMilestones(questId, true);

        return (Retcode.RetSucc, rewards);
    }

    // A checkpoint can itself finish another checkpoint. Status is committed before propagation,
    // so completed nodes cannot re-enter the chain or earn duplicate credit.
    private async ValueTask UpdateMilestones(int changedId, bool claimed, bool push = true)
    {
        if (!ConfigManager.Config.ServerOption.EnableQuest) return;
        var type = claimed ? MissionFinishTypeEnum.FinishQuestListAndTakeReward : MissionFinishTypeEnum.FinishQuest;
        if (!Mission.MissionManager.FinishTypeHandlers.TryGetValue(type, out var handler)) return;
        foreach (var row in GameData.QuestDataData.Values)
        {
            if (!GameData.FinishWayData.TryGetValue(row.FinishWayID, out var way) ||
                way.FinishType != type || !way.ParamIntList.Contains(changedId) ||
                GetQuestStatus(row.QuestID) != QuestStatus.QuestDoing) continue;
            await handler.HandleQuestFinishType(Player, row, way, null);
        }
        // Preserve HandleAllFinishType's single batch. Flushing inside each nested completion
        // floods the transport with individual notifications during a player's first battle.
        if (push) await SyncQuest();
    }

    // Both normal and optional quest claims use this path. Only Nameless Honor quests paying
    // pure pass EXP receive the boost. Direct item grants and other events keep their normal rates.
    private async ValueTask<List<ItemData>?> GrantQuestReward(QuestDataExcel quest)
    {
        if (Player.InventoryManager is not { } inventory) return null;
        if (quest.QuestType == 3 && ConfigManager.Config.ServerOption.EnableQuest &&
            Player.GetComponentOrDefault<PlayerReturnManager>() is { } returning &&
            GameData.RewardDataData.GetValueOrDefault(quest.RewardID) is { Hcoin: 0 } reward &&
            reward.GetItems() is [(var itemId, var amount)] && itemId == (int)VirtualItemEnum.BattlePassExp)
        {
            var boosted = returning.AdjustPassExperience(amount);
            if (boosted > amount)
            {
                var result = await inventory.AddItem((int)VirtualItemEnum.BattlePassExp, boosted, false);
                return result == null ? null : [result];
            }
        }
        return await inventory.HandleReward(quest.RewardID);
    }

    private static void AppendRewardPreview(int rewardId, List<ItemData> rewards)
    {
        // Fallback: still fill rsp from resource config when runtime grant list is empty.
        if (!GameData.RewardDataData.TryGetValue(rewardId, out var rewardData) || rewardData == null) return;

        foreach (var (itemId, count) in rewardData.GetItems())
            if (itemId > 0 && count > 0)
                rewards.Add(new ItemData { ItemId = itemId, Count = count });

        if (rewardData.Hcoin > 0)
            rewards.Add(new ItemData { ItemId = (int)VirtualItemEnum.Hcoin, Count = rewardData.Hcoin });
    }

    public async ValueTask AddQuestProgress(int questId, int progress, bool push = false)
    {
        if (IsActivityQuest(questId) || ExpiredReturnQuest(questId)) return;
        GameData.QuestDataData.TryGetValue(questId, out var questExcel);
        if (questExcel == null) return;
        GameData.FinishWayData.TryGetValue(questExcel.FinishWayID, out var finishWayExcel);
        if (finishWayExcel == null) return;

        if (!TryGetQuest(questId, out var questInfo)) return;
        if (questInfo.QuestStatus != QuestStatus.QuestDoing) return;

        questInfo = Materialize(questInfo);
        questInfo.Progress += progress;
        MarkQuestDataDirty();
        if (questInfo.Progress >= finishWayExcel.Progress) await FinishQuest(questId, push);
        else if (push)
            await Player.SendPacket(new PacketPlayerSyncScNotify(questInfo));
        else
            WaitToSync.SafeAdd(questInfo);
    }

    public async ValueTask UpdateQuestProgress(int questId, int progress, bool push = false)
    {
        if (IsActivityQuest(questId)) return;
        GameData.QuestDataData.TryGetValue(questId, out var questExcel);
        if (questExcel == null) return;
        GameData.FinishWayData.TryGetValue(questExcel.FinishWayID, out var finishWayExcel);
        if (finishWayExcel == null) return;

        if (!TryGetQuest(questId, out var questInfo)) return;
        if (questInfo.QuestStatus != QuestStatus.QuestDoing) return;

        if (progress < questInfo.Progress) return; // prevent rollback
        if (progress == questInfo.Progress) return;
        questInfo = Materialize(questInfo);
        questInfo.Progress = progress;
        MarkQuestDataDirty();
        if (questInfo.Progress >= finishWayExcel.Progress) await FinishQuest(questId, push);
        else if (push)
            await Player.SendPacket(new PacketPlayerSyncScNotify(questInfo));
        else
            WaitToSync.SafeAdd(questInfo);
    }

    public async ValueTask SyncQuest()
    {
        if (WaitToSync.Count == 0) return;
        await Player.SendPacket(new PacketPlayerSyncScNotify(WaitToSync));
        WaitToSync.Clear();
    }

    #endregion

    #region Information

    public QuestStatus GetQuestStatus(int questId)
    {
        if (GetActivityQuest(questId) is { } activityQuest) return activityQuest.QuestStatus;
        if (!ConfigManager.Config.ServerOption.EnableQuest)
        {
            if (!Data.Quests.TryGetValue(questId, out var disabledQuestInfo)) return QuestStatus.QuestFinish;
            return disabledQuestInfo.QuestStatus == QuestStatus.QuestClose
                ? QuestStatus.QuestClose
                : QuestStatus.QuestFinish;
        }

        if (!TryGetQuest(questId, out var questInfo)) return QuestStatus.QuestNone;
        return questInfo.QuestStatus;
    }

    /// <summary>IDs of the quests in progress, stored or implicit, as a snapshot the caller may change quests under.</summary>
    public List<int> GetRunningQuestIds()
    {
        if (!ConfigManager.Config.ServerOption.EnableQuest) return [];

        var running = new List<int>();
        foreach (var info in Data.Quests.Values)
            if (info.QuestStatus == QuestStatus.QuestDoing && !IsActivityQuest(info.QuestId))
                running.Add(info.QuestId);
        foreach (var questId in QuestDefaults.AutoAcceptedIds)
            if (!Data.Quests.ContainsKey(questId) && !IsActivityQuest(questId))
                running.Add(questId);
        return running;
    }

    public int GetQuestProgress(int questId)
    {
        if (GetActivityQuest(questId) is { } activityQuest) return activityQuest.Progress;
        if (!Data.Quests.TryGetValue(questId, out var questInfo)) return 0;
        return questInfo.Progress;
    }

    public QuestInfo? GetQuestInfo(int questId) =>
        GetActivityQuest(questId) ?? (TryGetQuest(questId, out var questInfo) ? questInfo : null);

    #endregion

    private static bool IsImplicitQuest(int questId) =>
        ConfigManager.Config.ServerOption.EnableQuest && QuestDefaults.IsAutoAccepted(questId);

    private bool HasQuest(int questId) => Data.Quests.ContainsKey(questId) || IsImplicitQuest(questId);

    /// <summary>
    ///     Finds the stored record, or a detached "doing, progress 0" record for an implicit quest. Change a quest only
    ///     after <see cref="Materialize" />, which stores the detached record.
    /// </summary>
    private bool TryGetQuest(int questId, out QuestInfo questInfo)
    {
        if (Data.Quests.TryGetValue(questId, out var stored))
        {
            questInfo = stored;
            return true;
        }

        questInfo = new QuestInfo { QuestId = questId, QuestStatus = QuestStatus.QuestDoing };
        return IsImplicitQuest(questId);
    }

    private QuestInfo Materialize(QuestInfo questInfo) => Data.Quests.GetOrAdd(questInfo.QuestId, questInfo);

    private QuestInfo AutoFinishDisabledQuest(QuestDataExcel questExcel)
    {
        var questInfo = new QuestInfo
        {
            QuestId = questExcel.QuestID,
            QuestStatus = QuestStatus.QuestFinish,
            Progress = GetFinishProgress(questExcel.FinishWayID),
            FinishTime = DateTime.Now.ToUnixSec()
        };

        Data.Quests[questExcel.QuestID] = questInfo;
        MarkQuestDataDirty();

        return questInfo;
    }

    private static int GetFinishProgress(int finishWayId)
    {
        return GameData.FinishWayData.TryGetValue(finishWayId, out var finishWayExcel) ? finishWayExcel.Progress : 0;
    }

    private void MarkQuestDataDirty()
    {
        MarkDirty();
    }
}
