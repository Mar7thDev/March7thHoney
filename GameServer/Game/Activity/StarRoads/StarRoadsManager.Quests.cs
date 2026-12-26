using March7thHoney.Data.Custom;
using March7thHoney.Database.StarRoads;
using March7thHoney.Enums.Mission;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.StarRoads;

public partial class StarRoadsManager
{
    /// <summary>
    ///     Effect source (IEIBJFENAOL) of a planet's facility: the source id is the planet and the parameter its slot. The
    ///     client matches its own prediction against exactly this (CKOILDOGCIC.MPHNOKOPBEH). It does not tell the other
    ///     sources apart, so those are sent without one.
    /// </summary>
    private const IEIBJFENAOL SlotEffectSource = (IEIBJFENAOL)12;

    /// <summary>Levels of the reached stars of the galaxies that are not open, read from their saved maps once.</summary>
    private readonly Dictionary<uint, List<uint>> _starLevels = [];

    /// <summary>
    ///     Applies everything an operation leads to: derived state, quests, stages, officers and stories, which can each
    ///     set off the next. Saves and leaves the changes queued for <see cref="FlushAsync" />.
    /// </summary>
    private void Settle()
    {
        bool isChanged;
        do
        {
            RefreshDerivedState();
            isChanged = UpdateQuests();
            isChanged |= AdvanceOfficers();
            isChanged |= AdvanceStage();
            isChanged |= TriggerStories();
        } while (isChanged);

        Save();
    }

    #region Quests

    private bool IsQuestFinished(uint id) => Data.Galaxies.Values.Any(x => x.Quests.GetValueOrDefault(id)?.IsFinished == true);

    private static GGCOCIIOOPF ToQuestProto(uint id, StarRoadsQuestRecord record) =>
        new() { NJHGLNDPJPD = id, FIJLEDEKBJP = record.Progress, KAGICIAJEEA = record.IsFinished };

    /// <summary>
    ///     Stage quests count from the stage they belong to and commissions while an officer is on them. The rest are
    ///     hidden quests that only trigger stories and guides.
    /// </summary>
    private bool IsQuestActive(StarRoadsQuestConfig quest)
    {
        var stage = _galaxy!.Stages.FirstOrDefault(x => x.Quests.Contains(quest.Id));
        if (stage != null) return stage.Index <= _record!.FinishedStage + 1;
        // A construction prerequisite can also be a commission. It still counts without the
        // officer: the Mingdi map starts with 100517 and 100519, while the command ship needs
        // condition 100511, which reads 100518's first quest 8000521. Only the officer pays
        // the commission effect, in AdvanceOfficers.
        if (Config.Conditions.Any(c => c.Type == "QuestFinished" && c.List.Contains(quest.Id))) return true;
        if (Config.Officers.All(x => x.Quest != quest.Id)) return true;
        return _record!.Officers.Any(x => Config.GetOfficer(x.Key, x.Value)?.Quest == quest.Id);
    }

    private bool UpdateQuests()
    {
        var isAnyFinished = false;
        List<TradeFlow>? flows = null;
        foreach (var quest in Config.Quests.Where(x => x.Galaxy == _record!.GalaxyId))
        {
            var record = _record!.Quests.GetValueOrDefault(quest.Id);
            if (record?.IsFinished == true || !IsQuestActive(quest)) continue;

            var progress = (uint)Math.Clamp(GetProgress(quest, flows ??= GetTradeFlows()), 0, (int)quest.Progress);
            if (progress == (record?.Progress ?? 0)) continue;
            if (record == null) _record.Quests[quest.Id] = record = new StarRoadsQuestRecord();
            record.Progress = progress;
            record.IsFinished = progress >= quest.Progress;
            isAnyFinished |= record.IsFinished;
            AddChange(new LFPJEHMINAN { NPNDMLGFEFI = ToQuestProto(quest.Id, record) });
        }

        return isAnyFinished;
    }

    private int GetProgress(StarRoadsQuestConfig quest, List<TradeFlow> flows)
    {
        bool InList(uint id) => quest.List.Count == 0 || quest.List.Contains(id);

        switch (quest.Type)
        {
            case StarRoadsFinishType.StarRoadStarTypeReachBaseLevelNums:
            case StarRoadsFinishType.StarRoadStarReachBaseLevelNums:
                return _state.OHJNMOFKFDN.Count(x => GetLevel(x) >= Math.Max(1, quest.Param1) && InList(x.NKLDHONMBMP));
            case StarRoadsFinishType.StarRoadBuildSatelliteTypeNums:
                return _state.FAJOJDFNGIB.Count(x => x.EGLCHOIEGII == 0 && x.NKLDHONMBMP == quest.Param1);
            case StarRoadsFinishType.StarRoadExploreStarNums:
                return _state.OHJNMOFKFDN.Count(x => GetLevel(x) > 0);
            case StarRoadsFinishType.StarRoadTradingResourceTypeNums:
                return flows.Where(x => InList(x.Resource)).Sum(x => x.Count);
            case StarRoadsFinishType.StarRoadSpecificStarReachBaseLevel:
                return _state.OHJNMOFKFDN.Count(x => quest.List.Contains(x.LOBPHAPPNNP) && GetLevel(x) >= quest.Param1) +
                       _state.CEKAMOBDOFO.Count(x => quest.List.Contains(x.LOBPHAPPNNP) && x.HCOFMFKFMDK && quest.Param1 <= 1);
            case StarRoadsFinishType.StarRoadRoundIncome:
                return Math.Max(0, GetWeeklyIncome());
            case StarRoadsFinishType.StarRoadOccupySectorNumsInList:
                return _state.GEOAGBJAKOP.Count(x => InList(x.OCIJMEDJKNF) && (uint)x.JCHFCNFHCMM == PlayerCamp);
            case StarRoadsFinishType.StarRoadStarRoadThumbsUpNumsInList:
                return _state.GEOAGBJAKOP.Where(x => InList(x.OCIJMEDJKNF)).Sum(x => (int)x.FPFKJCCOIFJ);
            case StarRoadsFinishType.StarRoadInputResourceNumsToStarsInList:
                return flows.Where(x => x.Resource == quest.Param1 && quest.List.Contains(x.Target)).Sum(x => x.Count);
            case StarRoadsFinishType.StarRoadInputEitherResourceNumsToStarsInList:
                return flows.Where(x => (x.Resource == quest.Param1 || x.Resource == quest.Param2) &&
                                        quest.List.Contains(x.Target)).Sum(x => x.Count);
            case StarRoadsFinishType.StarRoadInputResourceNumsToStarTypeInList:
                return flows.Where(x => x.Resource == quest.Param1 && GetStarType(x.Target) is { } type &&
                                        quest.List.Contains(type)).Sum(x => x.Count);
            case StarRoadsFinishType.StarRoadOutputResourceNumsToStarTypeInList:
                return flows.Where(x => x.Resource == quest.Param1 && quest.List.Contains(x.SourceType)).Sum(x => x.Count);
            case StarRoadsFinishType.StarRoadFinishProject:
                return _state.CEKAMOBDOFO.Count(x => x.HCOFMFKFMDK && InList(x.LOBPHAPPNNP));
            case StarRoadsFinishType.StarRoadConvertBroadcasterNums:
                return _record!.ConvertedBroadcasters.Count(InList);
            case StarRoadsFinishType.StarRoadPurchaseEnemyBroadcasterNums:
                return _record!.ConvertedBroadcasters.Count;
            case StarRoadsFinishType.StarRoadPurchaseSatelliteTypeNums:
                return _record!.BoughtSatellites.Where(x => InList(x.Key)).Sum(x => (int)x.Value);
            case StarRoadsFinishType.StarRoadFeetSumNums:
                return _record!.FleetBuilt;
            case StarRoadsFinishType.StarRoadCurCraftsmanNums:
                return _craftsmen;
            case StarRoadsFinishType.StarRoadDefeatDitingInList:
                return _record!.DefeatedBosses.Count(InList);
            case StarRoadsFinishType.StarRoadTradeLinkStarNumsInList:
                return _state.OHJNMOFKFDN.Count(x => InList(x.LOBPHAPPNNP) && IsLinked(x.LOBPHAPPNNP));
            default:
                return 0;
        }
    }

    /// <summary>Global unlocks and story branches can consult progress across galaxies.</summary>
    private bool IsConditionMet(uint conditionId)
    {
        if (Config.GetCondition(conditionId) is not { } condition) return false;
        return condition.Type switch
        {
            "QuestFinished" => condition.List.All(IsQuestFinished),
            "StageFinished" => Data.Galaxies.GetValueOrDefault(condition.Param1)?.FinishedStage >= condition.Param2,
            "TechResearched" => Data.Techs.Contains(condition.Param1),
            "InTheme" => _galaxy != null && condition.List.Contains(_galaxy.ThemeId),
            _ => false
        };
    }

    private bool IsSatelliteBuildable(StarRoadsSatelliteConfig satellite)
    {
        if (satellite.DefaultUnlock) return true;
        var themes = satellite.Unlock.Where(id => Config.GetCondition(id)?.Type == "InTheme").ToHashSet();
        return (themes.Count == 0 || themes.Any(IsConditionMet)) &&
               satellite.Unlock.Where(id => !themes.Contains(id)).All(IsConditionMet);
    }

    private bool CanBuildFacility(StarRoadsFacilityConfig facility, StarRoadsBaseLevelConfig level)
    {
        if (!facility.Unlock.All(IsConditionMet)) return false;
        return facility.BuildCondition switch
        {
            "" => true,
            "StarInputResource" => facility.Resources.Any(level.Inputs.ContainsKey),
            "StarOutputResource" => facility.Resources.Any(level.Outputs.ContainsKey),
            _ => false
        };
    }

    private bool MeetsBaseCondition(ONAMNGOBEOO planet, uint conditionId)
    {
        if (Config.GetCondition(conditionId) is not { } condition) return false;
        var id = planet.LOBPHAPPNNP;
        return condition.Type switch
        {
            "BaseInputSatisfied" => GetBase(planet) is { Inputs.Count: 0 } || IsDemandMet(planet, GetTradeFlows()),
            "TradeRouteCount" => GetTradeFlows().Count(flow => flow.Source == id || flow.Target == id) >= condition.Param1,
            "LinkedStarCountByLevel" => _state.BKMFGDPMOBO
                .Where(link => link.CJJNMMNOOGO == id || link.DGIKKNNLMLL == id)
                .Select(link => link.CJJNMMNOOGO == id ? link.DGIKKNNLMLL : link.CJJNMMNOOGO)
                .Distinct().Count(other => FindPlanet(other) is { } target && GetLevel(target) >= condition.Param1)
                >= condition.Param2,
            _ => IsConditionMet(conditionId)
        };
    }

    #endregion

    #region Stages

    private bool AdvanceStage()
    {
        var stage = _galaxy!.Stages.FirstOrDefault(x => x.Index == _record!.FinishedStage + 1);
        if (stage == null || !stage.Quests.All(x => _record!.Quests.GetValueOrDefault(x)?.IsFinished == true)) return false;

        var locked = Config.Galaxies.Where(x => !Data.Galaxies.ContainsKey(x.Id) && !IsUnlocked(x)).ToList();
        _record!.FinishedStage = stage.Index;
        AddChange(new LFPJEHMINAN
        {
            FGLEPAFPKMC = new PEPECMELEOP
            {
                KMLMHJHDMCN = _record.GalaxyId,
                LPIKLGCFNML = new GOHGNKJKELN { FDCFLAIILNG = _record.FinishedStage }
            }
        });

        if (stage == _galaxy.Stages[^1])
        {
            _record.IsFinished = true;
            _settlement = CreateSettlement();
            AddChange(new LFPJEHMINAN { NJDCPJPFLOJ = ToGalaxyInfo(_galaxy) });
        }

        foreach (var galaxy in locked.Where(IsUnlocked))
            AddChange(new LFPJEHMINAN { NJDCPJPFLOJ = ToGalaxyInfo(galaxy) });
        return true;
    }

    /// <summary>The result page's figures (DMIAFECLEII). It counts a star at the top level as prospering.</summary>
    private GIFCIIODCMP CreateSettlement()
    {
        var topLevel = Config.BaseLevels.Max(x => x.Level);
        return new GIFCIIODCMP
        {
            KMLMHJHDMCN = _record!.GalaxyId,
            IHNGCIJEGJI = (uint)GetTradeFlows().Sum(x => x.Count),
            OIBFCFPBHLF = (uint)_state.OHJNMOFKFDN.Count(x => GetLevel(x) > 0),
            HCHNHLNHKBI = (uint)_state.OHJNMOFKFDN.Count(x => GetLevel(x) >= topLevel),
            FMMHJHLLFKJ = (uint)(_record.Steps / Config.StepsPerRound),
            OJNPGLJIGGE = (uint)_record.HighestIncome
        };
    }

    #endregion

    #region Officers and stories

    private static NGLJKDMIKJF ToOfficerProto(uint id, uint index) => new() { GHHPOAFAIGJ = id, GMDBHJKEAEI = index };

    private void AddOfficer(uint id)
    {
        if (Config.GetOfficer(id, 1) == null || !_record!.Officers.TryAdd(id, 1)) return;
        AddChange(new LFPJEHMINAN { GIIEABIJLKF = ToOfficerProto(id, 1) });
    }

    private bool AdvanceOfficers()
    {
        var isChanged = false;
        foreach (var (id, index) in _record!.Officers.ToArray())
        {
            var officer = Config.GetOfficer(id, index);
            if (officer is not { Quest: not 0 } || Config.GetOfficer(id, index + 1) == null) continue;
            if (_record.Quests.GetValueOrDefault(officer.Quest)?.IsFinished != true) continue;

            _record.Officers[id] = index + 1;
            AddChange(new LFPJEHMINAN { GIIEABIJLKF = ToOfficerProto(id, index + 1) });
            foreach (var effect in officer.Effects) GrantEffect(effect, id);
            isChanged = true;
        }

        return isChanged;
    }

    private bool TriggerStories()
    {
        var isChanged = false;
        foreach (var story in Config.Stories.Where(x => x.Galaxy == _record!.GalaxyId))
        {
            if (_record!.Stories.ContainsKey(story.Id) || !IsStoryTriggered(story) || !IsStoryUnlocked(story)) continue;
            _record.Stories[story.Id] = false;
            AddChange(new LFPJEHMINAN { BLKMMFHFOIJ = story.Id });
            isChanged = true;
        }

        return isChanged;
    }

    private bool IsStoryTriggered(StarRoadsStoryConfig story) => story.Trigger switch
    {
        "StarExplore" => IsExplored(story.TriggerParam),
        "QuestFinish" => _record!.Quests.GetValueOrDefault(story.TriggerParam)?.IsFinished == true,
        "GuideFinish" => _record!.FinishedGuides.Contains(story.TriggerParam),
        _ => false
    };

    private bool IsStoryUnlocked(StarRoadsStoryConfig story) => story.Unlock switch
    {
        "" => true,
        "StoryFinish" => _record!.Stories.GetValueOrDefault(story.UnlockParam),
        "QuestFinish" => _record!.Quests.GetValueOrDefault(story.UnlockParam)?.IsFinished == true,
        "StarExplore" => IsExplored(story.UnlockParam),
        "StarConnected" => IsLinked(story.UnlockParam),
        _ => false
    };

    private bool IsExplored(uint id) => FindPlanet(id) is { } planet
        ? GetLevel(planet) > 0
        : _state.CEKAMOBDOFO.Any(x => x.LOBPHAPPNNP == id && x.HCOFMFKFMDK);

    #endregion

    #region Effects

    /// <summary>
    ///     Effects in force: all of a type, or only those bound to one star, by a facility in one of its slots or by the
    ///     effect's own list.
    /// </summary>
    private IEnumerable<StarRoadsEffectConfig> ActiveEffects(StarRoadsEffectType type, uint? star = null)
    {
        foreach (var entry in _state.AGMDLHDNBGK)
        {
            if (Config.GetEffect(entry.FLIEDGKFNOL) is not { } effect || effect.Type != type) continue;
            if (star is { } id && (entry.NFMKOFNEKLA != SlotEffectSource || entry.BNEFLBPCPOI != id) &&
                !effect.List.Contains(id)) continue;
            yield return effect;
        }
    }

    private void AddEffect(uint effectId, IEIBJFENAOL source, uint sourceId, uint param)
    {
        if (_state.AGMDLHDNBGK.Any(x => x.FLIEDGKFNOL == effectId && x.NFMKOFNEKLA == source &&
                                        x.BNEFLBPCPOI == sourceId && x.GMPNLIFPGEO == param)) return;
        var entry = new LPJPGFIEDNB
        {
            MAGEFLCHECM = _record!.NextEffectId++,
            FLIEDGKFNOL = effectId,
            NFMKOFNEKLA = source,
            BNEFLBPCPOI = sourceId,
            GMPNLIFPGEO = param
        };
        _state.AGMDLHDNBGK.Add(entry);
        AddChange(new LFPJEHMINAN { KFDCECFMFLF = new IDGGGINJLDO { IFOOEPKGGAG = entry.Clone() } });
    }

    /// <summary>IDGGGINJLDO without an effect removes the one with the given instance id (DCBDECKBLMG).</summary>
    private void RemoveEffects(Func<LPJPGFIEDNB, bool> match)
    {
        for (var i = _state.AGMDLHDNBGK.Count - 1; i >= 0; i--)
        {
            var entry = _state.AGMDLHDNBGK[i];
            if (!match(entry)) continue;
            _state.AGMDLHDNBGK.RemoveAt(i);
            AddChange(new LFPJEHMINAN { KFDCECFMFLF = new IDGGGINJLDO { IFMMJFABFMI = entry.MAGEFLCHECM } });
        }
    }

    private void AddTechEffects()
    {
        foreach (var techId in Data.Techs)
        foreach (var effect in Config.GetTech(techId)?.Effects ?? [])
            AddEffect(effect, default, techId, 0);
    }

    /// <summary>Applies an effect of a story result or an officer's commission: one-off ones at once, the rest for good.</summary>
    private void GrantEffect(uint effectId, uint sourceId)
    {
        if (Config.GetEffect(effectId) is not { } effect) return;
        switch (effect.Type)
        {
            case StarRoadsEffectType.GrantResource when effect.Param1 == CoinResourceId:
                _record!.Coins += (int)effect.Param2;
                Data.CoinsEarned += effect.Param2;
                AddResourceChange(CoinResourceId, (int)effect.Param2, _record.Coins);
                break;
            case StarRoadsEffectType.GrantResource when effect.Param1 == SkillPointResourceId:
                Data.SkillPoints += effect.Param2;
                _record!.SkillPoints += effect.Param2;
                AddSkillPointChange();
                AddChange(new LFPJEHMINAN { NJDCPJPFLOJ = ToGalaxyInfo(_galaxy!) });
                break;
            case StarRoadsEffectType.AddOfficer:
                AddOfficer(effect.Param1);
                break;
            case StarRoadsEffectType.OpenRegionVision:
                if (_record!.OpenedRegions.Contains(effect.Param1)) break;
                _record.OpenedRegions.Add(effect.Param1);
                AddChange(new LFPJEHMINAN { MJNJCEHEBMO = ToRegionVision(effect.Param1) });
                break;
            case StarRoadsEffectType.ActiveBroadcaster:
                foreach (var facility in _state.FAJOJDFNGIB.Where(x => effect.List.Contains(x.LOBPHAPPNNP)))
                {
                    SetCamp(facility, effect.Param1);
                    AddChange(new LFPJEHMINAN { NKNDFPILPMI = facility.Clone() });
                }

                break;
            default:
                AddEffect(effectId, default, sourceId, 0);
                break;
        }
    }

    /// <summary>KPGJEDMEDHG 2 opens a region of the map, 1 the surroundings of a body.</summary>
    private static JKICIMGIFOD ToRegionVision(uint regionId) =>
        new() { NFMKOFNEKLA = KPGJEDMEDHG.Ggkgfabfgfe, BNEFLBPCPOI = regionId };

    private void AddSkillPointChange() =>
        AddChange(new LFPJEHMINAN { PHPKEDALNEE = new CAEFEEINPJF { DCPDNBALDOA = Data.SkillPoints } });

    #endregion

    #region Activity quests

    /// <summary>
    ///     Reports the totals the activity's own quests count. Their rewards are claimed like any quest's, so each is given
    ///     once.
    /// </summary>
    internal async ValueTask UpdateActivityQuests()
    {
        if (!IsAvailable || Player.QuestManager is not { } quests) return;
        var isAnyFinished = false;
        foreach (var quest in Config.ActivityQuests)
        {
            var id = (int)quest.Id;
            if (quests.GetQuestStatus(id) != QuestStatus.QuestDoing) continue;
            await quests.UpdateQuestProgress(id, (int)Math.Min(GetTotal(quest), quest.Progress), true);
            isAnyFinished |= quests.GetQuestStatus(id) == QuestStatus.QuestFinish;
        }

        // The milestone rewards count finished quests of this list.
        if (isAnyFinished && Player.MissionManager is { } missions)
            await missions.HandleFinishType(MissionFinishTypeEnum.FinishQuest);
    }

    // Current FinishWay rows use the client's QuestFinishType numbers. A cache that predates the
    // enum values still receives the same progress through the activity's own table on a map refresh.
    internal int ObjectiveProgress(MissionFinishTypeEnum type, int param, List<int>? targets, int limit)
    {
        if (!IsAvailable || limit <= 0) return 0;
        var query = new StarRoadsQuestConfig
        {
            Type = (StarRoadsFinishType)type,
            Param1 = (uint)Math.Max(0, param),
            List = targets?.Where(id => id > 0).Select(id => (uint)id).ToList() ?? []
        };
        return (int)Math.Clamp(GetTotal(query), 0, limit);
    }

    private long GetTotal(StarRoadsQuestConfig quest)
    {
        bool InList(uint id) => quest.List.Count == 0 || quest.List.Contains(id);

        return quest.Type switch
        {
            StarRoadsFinishType.StarRoadFinishGalaxyNumsInList =>
                Data.Galaxies.Values.Count(x => x.IsFinished && InList(x.GalaxyId)),
            StarRoadsFinishType.StarRoadOuterBuildSatelliteTypeNumsInList =>
                Data.BuiltSatellites.Where(x => InList(x.Key)).Sum(x => (long)x.Value),
            StarRoadsFinishType.StarRoadOuterBuildFacilityTypeNumsInList =>
                Data.BuiltFacilities.Where(x => InList(x.Key)).Sum(x => (long)x.Value),
            StarRoadsFinishType.StarRoadOuterResearchSkillNumsInGalaxyList =>
                Data.Techs.Count(id => Config.GetTech(id) is { } tech && InList(tech.UnlockGalaxy)),
            StarRoadsFinishType.StarRoadOuterFinishFictionStoryNums => Data.FictionEndings.Keys.Count(InList),
            StarRoadsFinishType.StarRoadOuterAcquireMoneyInGalaxyList => Data.CoinsEarned,
            StarRoadsFinishType.StarRoadOuterMaxRoundIncomeInGalaxyList =>
                Data.Galaxies.Values.Where(row => InList(row.GalaxyId)).Select(x => x.HighestIncome).DefaultIfEmpty().Max(),
            StarRoadsFinishType.StarRoadOuterStarReachBaseLevelNumsInGalaxyList =>
                Data.Galaxies.Values.Where(row => InList(row.GalaxyId))
                    .Sum(x => GetStarLevels(x).Count(level => level >= quest.Param1)),
            _ => 0
        };
    }

    private List<uint> GetStarLevels(StarRoadsGalaxyRecord record)
    {
        if (_starLevels.TryGetValue(record.GalaxyId, out var levels)) return levels;
        levels = TryParseState(record, out var state) ? state.OHJNMOFKFDN.Select(GetLevel).ToList() : [];
        return _starLevels[record.GalaxyId] = levels;
    }

    #endregion
}
