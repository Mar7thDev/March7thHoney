using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Avatar;
using March7thHoney.Database.ChallengeHoriz;
using March7thHoney.Database.Inventory;
using March7thHoney.Database.Player;
using March7thHoney.Enums.Item;
using March7thHoney.GameServer.Game.Friend;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Activity.ChallengeHoriz;

/// <summary>Quest argument raised when a run is settled: the season's best star counts.</summary>
public readonly record struct ChallengeHorizStarsSettled(int RegularStars, int ColorStars);

/// <summary>
///     Our Wondrous Journey (我见奇旅, client namespace RPG.Client.ChallengeHoriz, commands 10802-10860). The player takes
///     a squad through the nodes of a map. An avatar can fight in two nodes; each node has a regular and a color star;
///     every blessing (赐福) strengthens one avatar, and one is given at the start, one per four avatars above the map's
///     minimum and one per finished node that is not a king node. Settling the run writes its stars to the season's
///     history, which pays the star rewards. Rules are from the client's help texts, field meanings from its converter
///     MPPKEEOKLKG in the 4.8.51 dump.
/// </summary>
public partial class ChallengeHorizManager(PlayerInstance player) : BasePlayerComponent(player)
{
    private static readonly Logger Logger = new("ChallengeHoriz");

    // Support records are written from the borrowers' sessions.
    private static readonly object SupportGate = new();

    public PlayerChallengeHorizData Data { get; } =
        DatabaseHelper.Instance!.GetInstanceOrCreateNew<PlayerChallengeHorizData>(player.Uid);

    private static ChallengeHorizConfig Config => GameData.ChallengeHorizConfig;

    private ChallengeHorizSeasonData? CurrentSeason =>
        Config.CurrentGroup is { } group ? GetOrCreateSeason(group.GroupId) : null;

    public int BestRegularStars => Config.CurrentGroup is { } group
        ? Data.Seasons.GetValueOrDefault(group.GroupId)?.BestRegularStars ?? 0 : 0;

    private void MarkDirty() => DatabaseHelper.MarkDirty(Player.Uid);

    private ChallengeHorizSeasonData GetOrCreateSeason(int groupId)
    {
        if (!Data.Seasons.TryGetValue(groupId, out var season))
            Data.Seasons[groupId] = season = new ChallengeHorizSeasonData { GroupId = groupId };
        return season;
    }

    #region Avatars

    /// <summary>The avatar behind a squad entry, or null when it no longer exists.</summary>
    private BaseAvatarInfo? ResolveAvatar(ChallengeHorizMember member)
    {
        if (member.AssistUid != 0)
            return DatabaseHelper.Instance!.GetInstance<AvatarData>(member.AssistUid)?.FindByAnyId(member.Id);
        return member.AvatarType == (int)AvatarType.AvatarTrialType
            ? Player.AvatarManager?.GetTrialAvatarByWorldLevel(member.Id, Player.Data.WorldLevel)
            : Player.AvatarManager!.GetFormalAvatar(member.Id);
    }

    /// <summary>
    ///     The client names an own or borrowed avatar by the path in use and a trial avatar by its SpecialAvatar id; the
    ///     saved entry keeps the base id, so changing the path does not make it another avatar.
    /// </summary>
    private ChallengeHorizMember? ToMember(AvatarIdentifier? identifier, ChallengeHorizGroupRow group)
    {
        if (identifier == null || identifier.Id is 0 or > int.MaxValue || identifier.AssistUid > int.MaxValue)
            return null;
        var id = (int)identifier.Id;
        switch (identifier.AvatarType)
        {
            case AvatarType.AvatarTrialType when identifier.AssistUid == 0:
                // Validation must not add a temporary avatar to the player's mission roster.
                return group.TrialAvatarList.Contains(id) &&
                       GameData.SpecialAvatarData.ContainsKey(id * 10 + Player.Data.WorldLevel)
                    ? new ChallengeHorizMember { AvatarType = (int)AvatarType.AvatarTrialType, Id = id }
                    : null;
            case AvatarType.AvatarAssistType when identifier.AssistUid != 0:
                var owner = (int)identifier.AssistUid;
                // A support taken into the squad stays usable when its owner publishes other avatars during the run.
                return (ChallengeSupport.Resolve(Player, owner, id) ?? SquadSupport(owner, id)) is { } support
                    ? new ChallengeHorizMember
                    {
                        AvatarType = (int)AvatarType.AvatarAssistType, Id = support.BaseAvatarId, AssistUid = owner
                    }
                    : null;
            case AvatarType.AvatarFormalType or AvatarType.AvatarUpgradeAvailableType when identifier.AssistUid == 0:
                var owned = Player.AvatarManager?.GetFormalAvatar(id);
                return owned != null && (id == owned.AvatarId || id == owned.BaseAvatarId)
                    ? new ChallengeHorizMember { AvatarType = (int)AvatarType.AvatarFormalType, Id = owned.BaseAvatarId }
                    : null;
            default:
                return null;
        }
    }

    private FormalAvatarInfo? SquadSupport(int owner, int id)
    {
        var avatar = DatabaseHelper.Instance?.GetInstance<AvatarData>(owner)?.FindByAnyId(id);
        return avatar != null && CurrentSeason?.Run?.Squad.Any(member =>
            member.AssistUid == owner && member.Id == avatar.BaseAvatarId) == true ? avatar : null;
    }

    private List<ChallengeHorizMember>? ToMembers(IEnumerable<AvatarIdentifier> identifiers,
        ChallengeHorizGroupRow group)
    {
        var members = new List<ChallengeHorizMember>();
        var identities = new HashSet<int>();
        foreach (var identifier in identifiers)
        {
            var member = ToMember(identifier, group);
            if (member == null) return null;
            var baseId = member.Id;
            if (member.AvatarType == (int)AvatarType.AvatarTrialType)
            {
                var path = GameData.SpecialAvatarData[member.Id * 10 + Player.Data.WorldLevel].AvatarID;
                baseId = GameData.MultiplePathAvatarConfigData.GetValueOrDefault(path)?.BaseAvatarID ?? path;
            }
            if (baseId <= 0 || !identities.Add(baseId)) return null;
            members.Add(member);
        }
        return members;
    }

    private AvatarIdentifier ToIdentifier(ChallengeHorizMember member)
    {
        var id = member.AvatarType == (int)AvatarType.AvatarTrialType
            ? member.Id
            : ResolveAvatar(member)?.AvatarId ?? member.Id;
        return new AvatarIdentifier
        {
            AvatarType = (AvatarType)member.AvatarType,
            Id = (uint)id,
            AssistUid = (uint)member.AssistUid
        };
    }

    private ChallengeHorizLineupAvatar? TakeSnapshot(ChallengeHorizRunData run, ChallengeHorizMember member)
    {
        var avatar = ResolveAvatar(member);
        if (avatar == null) return null;

        var path = avatar.GetCurPathInfo();
        var snapshot = new ChallengeHorizLineupAvatar
        {
            Member = member,
            AvatarId = avatar.AvatarId,
            Level = avatar.Level,
            SkinId = path.Skin,
            BuffLevel = GetBuffLevel(run, member)
        };
        if (avatar is SpecialAvatarInfo)
        {
            snapshot.Equipment = path.EquipData?.Clone();
            return snapshot;
        }

        var inventory = member.AssistUid != 0
            ? DatabaseHelper.Instance!.GetInstance<InventoryData>(member.AssistUid)
            : Player.InventoryManager!.Data;
        if (inventory == null) return snapshot;
        if (path.EquipId != 0)
            snapshot.Equipment = inventory.EquipmentItems.Find(x => x.UniqueId == path.EquipId)?.Clone();
        foreach (var (slot, uniqueId) in path.Relic)
            if (uniqueId != 0 && inventory.RelicItems.Find(x => x.UniqueId == uniqueId) is { } relic)
                snapshot.Relics[slot] = relic.Clone();
        return snapshot;
    }

    #endregion

    #region Protocol

    /// <summary>
    ///     The run (IFFFOEPGGIA). A squad with a borrowed avatar must carry ODHMGPNECFO, and EDMACDEKJIC lists an avatar
    ///     once per blessing. MJGMMOHBFGJ has no reader in the client and stays 0.
    /// </summary>
    public IFFFOEPGGIA? ToRunProto()
    {
        if (CurrentSeason is not { Run: { } run } season) return null;

        var proto = new IFFFOEPGGIA
        {
            IMNGBHHAKAN = (uint)season.GroupId,
            NECCJMBJNEN = (uint)run.MapId,
            PAHPDBKIBBK = (uint)run.RemainingRerolls,
            LGOLKJKCNAF = new HAFNNGLKPGB
            {
                DNFNGHJDOKD = (uint)run.StartRegularStars,
                JMFAMMBGICA = (uint)run.StartColorStars
            }
        };
        proto.OLNPADIMCEO.AddRange(run.Squad.Select(ToIdentifier));
        proto.EDMACDEKJIC.AddRange(GetBlessedAvatars(run).Select(ToIdentifier));
        foreach (var (nodeId, team) in run.Plans.OrderBy(x => x.Key))
        {
            var plan = new NPOEHJHOMMN { CDMFHNGEFCN = (uint)nodeId };
            plan.KHBJOAHCCCE.AddRange(team.Select(ToIdentifier));
            proto.MJOLCFJJJFH.Add(plan);
        }

        proto.NPMDIFGMOOD.AddRange(run.Records.Values.OrderBy(x => x.NodeId).Select(ToRecordProto));
        if (run.BuffCandidates.Count > 0) proto.GKOJIOBCJLA = ToPendingBuffProto(run);
        if (run.Squad.Find(x => x.AssistUid != 0) is { } assist)
            proto.ODHMGPNECFO = FriendManager.BuildAssistInfo(assist.AssistUid, assist.Id);
        return proto;
    }

    /// <summary>The blessing to be chosen (HLLDNDGBOOA); without candidates when none is due.</summary>
    public HLLDNDGBOOA? ToPendingBuffProto()
    {
        return CurrentSeason?.Run is { BuffCandidates.Count: > 0 } run ? ToPendingBuffProto(run) : null;
    }

    private HLLDNDGBOOA ToPendingBuffProto(ChallengeHorizRunData run)
    {
        var proto = new HLLDNDGBOOA { PAHPDBKIBBK = (uint)run.RemainingRerolls };
        proto.LNFJMBABGGH.AddRange(run.BuffCandidates.Select(ToIdentifier));
        return proto;
    }

    private BNEPFBFCABL ToRecordProto(ChallengeHorizNodeRecord record)
    {
        return new BNEPFBFCABL
        {
            CDMFHNGEFCN = (uint)record.NodeId,
            JPPKLEIPKAN = (BattleEndStatus)record.EndStatus,
            MGCDMBNCNFK = record.IsRegularTargetFinished,
            PMDOKHGAEKC = record.IsColorTargetFinished,
            FLLAGKNOAPO = record.RegularProgress,
            MEANKLMFIFM = record.ColorProgress,
            OADDJIHHFLD = ToLineupProto(record.Lineup),
            GMIOEGOKAFB = record.BuffedAvatar == null ? null : ToIdentifier(record.BuffedAvatar)
        };
    }

    private static GLLFJFJBIBC ToLineupProto(List<ChallengeHorizLineupAvatar> lineup)
    {
        var proto = new GLLFJFJBIBC();
        for (var slot = 0; slot < lineup.Count; slot++)
        {
            var avatar = lineup[slot];
            var isTrial = avatar.Member.AvatarType == (int)AvatarType.AvatarTrialType;
            var relics = new ChallengeBossAvatarRelicInfo();
            foreach (var (relicSlot, relic) in avatar.Relics)
                relics.AvatarRelicSlotMap.Add((uint)relicSlot, relic.ToChallengeRelicProto());
            proto.MNABNJOEHLF.Add(new CLDOIEGCNLD
            {
                AvatarId = (uint)(isTrial ? avatar.Member.Id : avatar.AvatarId),
                AvatarType = (uint)avatar.Member.AvatarType,
                Slot = (uint)slot,
                Level = (uint)avatar.Level,
                SkinId = (uint)avatar.SkinId,
                Equipment = avatar.Equipment?.ToChallengeEquipmentProto() ?? new ChallengeBossEquipmentInfo(),
                OKCGHKDMFAM = relics
            });
        }

        return proto;
    }

    /// <summary>The node in progress (LOIMBDLGBEH), or null. The client rejects ids that do not fit its request.</summary>
    public LOIMBDLGBEH? ToCurrentNodeProto()
    {
        if (CurrentSeason is not { Run: { CurrentNodeId: not 0 } run } season) return null;
        return new LOIMBDLGBEH
        {
            IMNGBHHAKAN = (uint)season.GroupId,
            NECCJMBJNEN = (uint)run.MapId,
            CDMFHNGEFCN = (uint)run.CurrentNodeId,
            DGAJAEMIAAI = (uint)(Config.GetChallenge(run.MapId, run.CurrentNodeId)?.Id ?? 0),
            CGMCKBGFDMJ = ToPendingResultProto(run)
        };
    }

    /// <summary>The result to keep or drop (KJKLINAGHGD): HDJKGFKPBGN is the new record, BPIKCFAJEPL the saved one.</summary>
    private KJKLINAGHGD? ToPendingResultProto(ChallengeHorizRunData run)
    {
        if (run.PendingRecord is not { } pending || !run.Records.TryGetValue(pending.NodeId, out var saved)) return null;
        return new KJKLINAGHGD
        {
            CDMFHNGEFCN = (uint)pending.NodeId,
            HDJKGFKPBGN = ToRecordProto(pending),
            BPIKCFAJEPL = ToRecordProto(saved)
        };
    }

    /// <summary>The running season's history. The client takes the season id from it, so it is sent even when empty.</summary>
    public IDINBKGNDFG ToCurrentHistoryProto()
    {
        return CurrentSeason is { } season ? ToHistoryProto(season) : new IDINBKGNDFG();
    }

    /// <summary>A player's history of one season (10824).</summary>
    public static IDINBKGNDFG ToHistoryProto(int uid, int groupId)
    {
        var season = DatabaseHelper.Instance!.GetInstance<PlayerChallengeHorizData>(uid)?.Seasons
            .GetValueOrDefault(groupId);
        return season != null ? ToHistoryProto(season) : new IDINBKGNDFG { IMNGBHHAKAN = (uint)groupId };
    }

    private static IDINBKGNDFG ToHistoryProto(ChallengeHorizSeasonData season)
    {
        var proto = new IDINBKGNDFG
        {
            IMNGBHHAKAN = (uint)season.GroupId,
            AECBNIPHAFK = (uint)season.BestRegularStars,
            KDBDDJIFCFC = (uint)season.BestColorStars,
            GIBCKJEKFLD = season.HasLimitedBadge,
            MPJPPCACMCD = season.HasPermanentBadge
        };
        proto.EKAFFBBEFGB.AddRange(season.ClaimedRegularStars.Select(x => (uint)x));
        proto.JNKFIGIPOLK.AddRange(season.ClaimedColorStars.Select(x => (uint)x));
        foreach (var map in season.Maps.Values.OrderBy(x => x.MapId))
        {
            var history = new GJEFHAODINN
            {
                NECCJMBJNEN = (uint)map.MapId,
                ONKANHIJFFH = (uint)map.ChallengeTimes
            };
            foreach (var record in map.Records.OrderBy(x => x.NodeId))
            {
                var node = new MKIEJCOPAAD
                {
                    CDMFHNGEFCN = (uint)record.NodeId,
                    MGCDMBNCNFK = record.IsRegularTargetFinished,
                    PMDOKHGAEKC = record.IsColorTargetFinished,
                    FLLAGKNOAPO = record.RegularProgress,
                    MEANKLMFIFM = record.ColorProgress,
                    OADDJIHHFLD = ToLineupProto(record.Lineup)
                };
                node.CKCNKDCMPAH.AddRange(record.Lineup.Where(x => x.BuffLevel > 0).Select(x => new FFIPCPLLCII
                {
                    ILHPFNCIOJN = (uint)x.AvatarId,
                    EEMHFHHKNEF = (uint)x.BuffLevel
                }));
                history.PMMCAGHMBNN.Add(node);
            }

            proto.LKCLJIAEGGG.Add(history);
        }

        return proto;
    }

    /// <summary>One line per season played.</summary>
    public IEnumerable<LKOPJEKBILH> ToSeasonSummariesProto()
    {
        return Data.Seasons.Values.OrderBy(x => x.GroupId).Select(x => new LKOPJEKBILH
        {
            IMNGBHHAKAN = (uint)x.GroupId,
            AECBNIPHAFK = (uint)x.BestRegularStars,
            KDBDDJIFCFC = (uint)x.BestColorStars,
            GIBCKJEKFLD = x.HasLimitedBadge,
            MPJPPCACMCD = x.HasPermanentBadge
        });
    }

    #endregion

    #region Rewards

    /// <summary>TakeReward (10808): pays every reached and unpaid row of the season's regular or color line.</summary>
    public async ValueTask<(Retcode, List<OCCDNAKGKIP>)> TakeRewards(int groupId, int lineGroupId)
    {
        var group = Config.GetGroup(groupId);
        if (group == null || (lineGroupId != group.RewardLineGroupLow && lineGroupId != group.RewardLineGroupHigh))
            return (Retcode.RetReqParaInvalid, []);

        if (Player.InventoryManager is not { } inventory) return (Retcode.RetFail, []);
        var rewards = new List<OCCDNAKGKIP>();
        List<ItemData> items = [];
        lock (Data)
        {
            if (!Data.Seasons.TryGetValue(groupId, out var season)) return (Retcode.RetChallengeStarsCountNotMeet, []);
            var isRegular = lineGroupId == group.RewardLineGroupLow;
            var stars = isRegular ? season.BestRegularStars : season.BestColorStars;
            var claimed = isRegular ? season.ClaimedRegularStars : season.ClaimedColorStars;
            var rows = Config.RewardLines
                .Where(row => row.GroupId == lineGroupId && row.StarCount <= stars && !claimed.Contains(row.StarCount))
                .OrderBy(row => row.StarCount).ToList();
            if (rows.Count == 0) return (Retcode.RetChallengeStarsCountNotMeet, []);
            if (rows.Any(row => row.StarCount <= 0) || rows.DistinctBy(row => row.StarCount).Count() != rows.Count)
                return (Retcode.RetFail, []);

            var rewardIds = new List<int>();
            foreach (var row in rows)
            {
                if (!GameData.RewardDataData.TryGetValue(row.RewardId, out var package)) return (Retcode.RetFail, []);
                var drops = package.GetItems();
                if (package.Hcoin != 0) drops.Add(((int)VirtualItemEnum.Hcoin, package.Hcoin));
                // RewardData 102424 is intentionally empty. The all-color badge is granted at run
                // settlement, and the client still expects a receipt for its 12-star milestone.
                if (drops.Count != 0) rewardIds.Add(row.RewardId);
                else if (groupId != 4001 || isRegular || row.StarCount != 12 || row.RewardId != 102424 ||
                         !season.HasPermanentBadge) return (Retcode.RetFail, []);

                var payload = new ItemList();
                foreach (var (item, count) in drops)
                    payload.ItemList_.Add(new ItemData { ItemId = item, Count = count }.ToProto());
                rewards.Add(new OCCDNAKGKIP { AEPNOLALLCB = (uint)row.StarCount, ENGHMIAMPLG = payload });
            }

            var next = claimed.Concat(rows.Select(row => row.StarCount)).ToList();
            void SetClaims(List<int> value)
            {
                if (isRegular) season.ClaimedRegularStars = value;
                else season.ClaimedColorStars = value;
            }

            if (rewardIds.Count > 0)
            {
                var code = inventory.CommitFixedRewards(rewardIds, Data, () => SetClaims(next),
                    () => SetClaims(claimed), out items);
                if (code != Retcode.RetSucc) return (code, []);
            }
            else
            {
                try
                {
                    DatabaseHelper.UpdateInstancesAtomically(Player.Uid, () => SetClaims(next),
                        () => SetClaims(claimed), Data);
                }
                catch (Exception error)
                {
                    Logger.Error($"Unable to save the journey badge receipt for UID {Player.Uid}", error);
                    return (Retcode.RetSystemBusy, []);
                }
            }
        }

        if (items.Count > 0) await inventory.NotifyFixedRewards(items);
        return (Retcode.RetSucc, rewards);
    }

    #endregion

    #region Support avatars

    private static List<ChallengeHorizSupportRecord> GetSupportRecords(int ownerUid, int groupId)
    {
        lock (SupportGate)
            return DatabaseHelper.Instance!.GetInstance<PlayerChallengeHorizData>(ownerUid)?.SupportRecords
                .Where(x => x.GroupId == groupId).ToList() ?? [];
    }

    private static int GetLeftLoans(int ownerUid, int groupId) =>
        Math.Max(0, Config.Constants.FriendHelpMax - GetSupportRecords(ownerUid, groupId).Count);

    /// <summary>An avatar borrowed once can be used again for the rest of the season without costing its owner a loan.</summary>
    private bool CanBorrow(ChallengeHorizMember assist, int groupId)
    {
        return GetSupportRecords(assist.AssistUid, groupId)
                   .Any(x => x.BorrowerUid == Player.Uid && x.BaseAvatarId == assist.Id) ||
               GetLeftLoans(assist.AssistUid, groupId) > 0;
    }

    /// <summary>Writes the run's current standing to the owner of its borrowed avatar.</summary>
    private void UpdateSupportRecord(int groupId, ChallengeHorizRunData run)
    {
        if (run.Squad.Find(x => x.AssistUid != 0) is not { } assist) return;
        var (regular, color) = CountStars(run.MapId, run.Records.Values);
        lock (SupportGate)
        {
            var owner = DatabaseHelper.Instance!.GetInstanceOrCreateNew<PlayerChallengeHorizData>(assist.AssistUid);
            // A database flush may be enumerating the owner's original list on another session.
            var records = owner.SupportRecords.Where(row => row.GroupId != groupId ||
                row.BorrowerUid != Player.Uid || row.BaseAvatarId != assist.Id).ToList();
            records.Add(new ChallengeHorizSupportRecord
            {
                GroupId = groupId, BorrowerUid = Player.Uid, BaseAvatarId = assist.Id, MapId = run.MapId,
                Time = Extensions.GetUnixSec(), RegularStars = regular, ColorStars = color,
                ClearedNodes = run.Records.Keys.Order().ToList()
            });
            owner.SupportRecords = records;
        }

        DatabaseHelper.MarkDirty(assist.AssistUid);
    }

    /// <summary>GetRecords reply (10834): who borrowed this player's avatars this season, newest first.</summary>
    public CJCPIFJJGLB ToSupportRecordsProto()
    {
        var groupId = Config.CurrentGroup?.GroupId ?? 0;
        var proto = new CJCPIFJJGLB { GALGPDADDCB = (uint)GetLeftLoans(Player.Uid, groupId) };
        foreach (var record in GetSupportRecords(Player.Uid, groupId).OrderByDescending(x => x.Time))
        {
            var borrower = PlayerData.GetPlayerByUid(record.BorrowerUid);
            if (borrower == null) continue;
            var entry = new AFGBBICDBHH
            {
                LJMNNBMALLL = (uint)record.BorrowerUid,
                LLKGDLAFODJ = borrower.Name ?? "",
                OOLEAPLDIEA = (uint)borrower.HeadIcon,
                NBELAEEDPPE = borrower.ToPublicHeadFrameProto(),
                DDAMIHFAOKK = record.Time,
                ILHPFNCIOJN = (uint)(Player.AvatarManager!.GetFormalAvatar(record.BaseAvatarId)?.AvatarId ??
                                     record.BaseAvatarId),
                NECCJMBJNEN = (uint)record.MapId,
                AECBNIPHAFK = (uint)record.RegularStars,
                KDBDDJIFCFC = (uint)record.ColorStars
            };
            entry.CPOCNHJAPOP.AddRange(record.ClearedNodes.Select(x => (uint)x));
            proto.HFLOPHNBKGN.Add(entry);
        }

        return proto;
    }

    /// <summary>GetAssistUsage reply (10844): the loans every friend has left and the avatars already borrowed.</summary>
    public IEnumerable<JGMOGANJDAM> ToAssistUsageProto()
    {
        var groupId = Config.CurrentGroup?.GroupId ?? 0;
        foreach (var uid in Player.FriendManager!.FriendData.FriendDetailList.Keys.ToList())
        {
            var avatars = DatabaseHelper.Instance!.GetInstance<AvatarData>(uid);
            if (avatars == null) continue;
            var records = GetSupportRecords(uid, groupId);
            var usage = new JGMOGANJDAM
            {
                GONJHKGEPFG = (uint)uid,
                GALGPDADDCB = (uint)GetLeftLoans(uid, groupId)
            };
            foreach (var avatar in avatars.AssistAvatars.Select(avatars.FindByAnyId))
                if (avatar != null)
                    usage.IDLHCIHGLFI.Add(new NHBHMLHLBHB
                    {
                        ILHPFNCIOJN = (uint)avatar.AvatarId,
                        LDFKPPCENHI = records.Any(x =>
                            x.BorrowerUid == Player.Uid && x.BaseAvatarId == avatar.BaseAvatarId)
                    });
            yield return usage;
        }
    }

    #endregion
}
