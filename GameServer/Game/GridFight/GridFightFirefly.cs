using March7thHoney.Data;
using March7thHoney.Enums.GridFight;
using March7thHoney.GameServer.Game.GridFight.Battle;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.GridFight;

public sealed partial class GridFightSession
{
    public const uint FireflyRoleId = 131002;
    public const uint FireflyFinalityRoleId = 160102;
    private const uint FireflyKeep = 26;
    private const uint FireflyChange = 27;
    private const uint FireflyGroup = 1310021;
    private const uint BreakTrait = 200502;

    // A decision survives the role leaving the board. GridFightChooseTraitByRoleEffect checks the
    // team's unlock list, so selling the role must not reset either the shop or the Break branch.
    private uint _fireflyDecision;
    private uint _fireflyCandidateUid;

    internal bool HasFireflyRules =>
        Season == 2 && _catalog.InitialExcludedRoleIds.Contains(FireflyFinalityRoleId) &&
        GameData.GridFightEnhanceData.GetValueOrDefault(FireflyKeep) is
            { GroupID: FireflyGroup, FirstEffectParam: FireflyRoleId } &&
        GameData.GridFightEnhanceData.GetValueOrDefault(FireflyChange) is
            { GroupID: FireflyGroup, FirstEffectParam: FireflyFinalityRoleId } &&
        GameData.GridFightRoleBasicInfoData.GetValueOrDefault(FireflyFinalityRoleId) is
            { SeasonID: 2, AvatarID: 1601 } &&
        GameData.GridFightRoleStarData.ContainsKey(FireflyFinalityRoleId << 4 | 1u);

    private bool ChangedFireflyFate => _fireflyDecision == FireflyChange && HasFireflyRules;

    // The shared catalog is deliberately immutable. A run that changed fate substitutes its unlocked
    // form after each draw, keeping the original shop tier, prices, free refreshes and drop weights.
    private uint RoleForThisRun(uint roleId) =>
        roleId == FireflyRoleId && ChangedFireflyFate ? FireflyFinalityRoleId : roleId;

    private IReadOnlyList<GridFightSupplyOfferState> ApplySupplyRoleRules(IReadOnlyList<GridFightSupplyOfferState> offers)
    {
        var adjusted = ApplyPetPalSupplyRules(offers);
        return ChangedFireflyFate
            ? adjusted.Select(offer => offer with { RoleId = RoleForThisRun(offer.RoleId) }).ToList()
            : adjusted;
    }

    internal IEnumerable<uint> ExceptedRoleIds() => _catalog.InitialExcludedRoleIds
        .Where(id => GridFightSeasonScope.IsRoleInSeason(id, Season))
        .Select(id => id == FireflyFinalityRoleId && ChangedFireflyFate ? FireflyRoleId : id)
        .Distinct().Order();

    private bool OfferFireflyFate(GridFightSeasonTwoChanges changes)
    {
        if (_fireflyDecision != 0 || !HasFireflyRules) return false;
        var candidate = Roles.FirstOrDefault(role => role.RoleId == FireflyRoleId && role.Star == 2);
        if (candidate == null) return false;
        _fireflyCandidateUid = candidate.UniqueId;
        StartSeasonTwoPending(GridFightSeasonTwoPendingKind.FireflyFate, 0, 0, [FireflyKeep, FireflyChange], changes);
        return true;
    }

    internal GridFightSessionChange ChooseFireflyFate(uint queue, uint option)
    {
        if (queue == 0 || _fireflyDecision != 0 || !HasFireflyRules || Phase != GridFightSessionPhase.Preparing ||
            _seasonTwoPending is not { Kind: GridFightSeasonTwoPendingKind.FireflyFate } pending ||
            pending.QueuePosition != queue || queue != PendingQueuePosition ||
            option is not (FireflyKeep or FireflyChange) || !pending.Options.Contains(option))
            return GridFightSessionChange.Failed;
        var target = Roles.Find(role => role.UniqueId == _fireflyCandidateUid &&
            role.RoleId == FireflyRoleId && role.Star == 2);
        if (target == null) return GridFightSessionChange.Failed;

        _fireflyDecision = option;
        _fireflyCandidateUid = 0;
        FinishSeasonTwoPending(GridFightSeasonTwoPendingKind.FireflyFate);
        if (option == FireflyKeep) return GridFightSessionChange.Succeeded;

        // The option explicitly replaces the two-star copy with one star. Keep its instance identity,
        // position, equipment and bonuses. Other copies follow the newly unlocked form at their own star.
        var converted = Roles.Where(role => role.RoleId == FireflyRoleId).ToList();
        target.Star = 1;
        foreach (var role in converted) role.RoleId = FireflyFinalityRoleId;
        foreach (var spot in _spotLights.Where(spot => converted.Any(role => role.UniqueId == spot.RoleUniqueId)))
            spot.RoleId = FireflyFinalityRoleId;
        for (var i = 0; i < _rangerRoleIds.Count; i++) _rangerRoleIds[i] = RoleForThisRun(_rangerRoleIds[i]);
        foreach (var slot in Shop) slot.RoleId = RoleForThisRun(slot.RoleId);
        UpdateFireflyTrack();
        RecalculateRoleSwitches();
        return new GridFightSessionChange(true, [], [], converted, []);
    }

    private void UpdateFireflyTrack()
    {
        var track = _equipmentTracks.Find(entry => entry.RoleId == FireflyRoleId);
        if (track == null) return;
        var index = _equipmentTracks.IndexOf(track);
        if (_equipmentTracks.Any(entry => entry.RoleId == FireflyFinalityRoleId))
            _equipmentTracks.RemoveAt(index);
        else
        {
            var converted = new GridFightEquipmentTrackState
            {
                RoleId = FireflyFinalityRoleId,
                Source = track.Source,
                Priority = track.Priority
            };
            converted.TargetEquipmentIds.AddRange(track.TargetEquipmentIds);
            _equipmentTracks[index] = converted;
        }
        foreach (var role in Roles.Where(role => role.RoleId == FireflyFinalityRoleId))
            RefreshEquipmentTrackCompletionForRole(role);
    }

    /// <summary>ChooseTraitByRole stores (unlocked role, child trait) pairs in its layer parameters.</summary>
    internal (uint Id, uint Layer) ResolveRoleSubTrait(uint traitId, uint count)
    {
        if (traitId != BreakTrait || count == 0 || !HasFireflyRules ||
            !GameData.GridFightTraitBasicInfoData.TryGetValue(traitId, out var definition)) return default;
        var unlocked = RoleForThisRun(FireflyRoleId);
        foreach (var effectId in definition.TraitEffectList)
        {
            if (GameData.GridFightTraitEffectData.GetValueOrDefault(effectId)?.TraitEffectType !=
                GridFightTraitEffectTypeEnum.ChooseTraitByRole) continue;
            var values = GetTraitEffectLayerParams(effectId, 1);
            for (var i = 0; i + 1 < values.Count; i += 2)
            {
                if (values[i] != unlocked || values[i + 1] is <= 0 or > uint.MaxValue) continue;
                var child = (uint)values[i + 1];
                if (!GameData.GridFightTraitLayerData.ContainsKey(child)) continue;
                return (child, GridFightBattleProtoBuilder.ResolveTraitLayer(child, count));
            }
        }
        return default;
    }
}

public sealed partial class GridFightManager
{
    internal GridFightSyncUpdateResultScNotify? HandleFireflyFate(uint queue, uint option)
    {
        if (Session is not { } session) return null;
        var change = session.ChooseFireflyFate(queue, option);
        if (!change.Success) return null;
        var changed = change.UpdatedRoles.Count > 0;
        var notify = BuildSeasonTwoSelectionSync(0, 0, queue, change: change,
            gainSource: GridFightUpdateSrcType.KgridFightSrcTraitEffectSelectEnhance, includeShop: changed);
        var result = notify.ResultList[0];
        result.EffectParamList.Add(option);
        if (changed)
        {
            // GridFightGameSession._ProcessUpdateInfo handles field 960 by replacing the excluded
            // roles and calling RefreshCurrentRole on ChooseTraitByRole before the board refresh.
            var excluded = new GridFightSettleAvatarInfo();
            excluded.GridFightAvatarList.Add(session.ExceptedRoleIds());
            result.UpdateDynamicList.Insert(0, new GridFightSyncData { PPJFPNMIFHL = excluded });
            var changes = new GridFightSpotLightChanges();
            changes.Updated.AddRange(session.SpotLights.Where(spot =>
                change.UpdatedRoles.Any(role => role.UniqueId == spot.RoleUniqueId)));
            AppendSpotLightChanges(result, session, changes);
            if (session.EquipmentTracks.Any(track => track.RoleId == GridFightSession.FireflyFinalityRoleId))
                AppendEquipmentTrackState(result);
        }
        return notify;
    }
}
