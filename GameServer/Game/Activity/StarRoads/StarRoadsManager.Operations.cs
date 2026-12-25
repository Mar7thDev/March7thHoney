using March7thHoney.Data.Custom;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.StarRoads;

public partial class StarRoadsManager
{
    // StarRoadCamp.
    private const uint PlayerCamp = 1;
    private const uint EnemyCamp = 2;

    private const Retcode InvalidRequest = Retcode.RetReqParaInvalid;

    #region Map operations

    /// <summary>
    ///     Links two bodies (action 1) or removes the link (action 2). A link costs LinkUnitBasicCost for each started unit
    ///     of length plus the level 1 cost of the star it reaches for the first time (JDNOILELECK.BEHNOIAGPGH).
    /// </summary>
    public Retcode OperateLink(EKBCHDHEBPK req)
    {
        if (!EnsureGalaxy() || req.AGAJIPJKBFF is not { } link) return InvalidRequest;

        var isNew = !_state.BKMFGDPMOBO.Any(x => IsSameLink(x, link));
        // CJJNMMNOOGO is the source of the client's link and DGIKKNNLMLL its target (NJENGECLGHG.LGBNJBEIMBM), so the
        // star reached for the first time is normally the latter. Either end at level 0 counts.
        var reached = new[] { link.DGIKKNNLMLL, link.CJJNMMNOOGO }
            .FirstOrDefault(x => FindPlanet(x) is { } planet && GetLevel(planet) == 0);
        AcceptState(req.JBMJPJEKNGN);

        if (req.NCKLLHBKJCE == EABKHOGPIPF.Egfcfcbhjjp)
        {
            if (!_state.BKMFGDPMOBO.Any(x => IsSameLink(x, link))) _state.BKMFGDPMOBO.Add(link.Clone());
            var explored = FindPlanet(reached);
            if (explored != null && GetLevel(explored) == 0)
            {
                explored.CJEDDGANILI ??= new HODLNFBHGCM();
                explored.CJEDDGANILI.AAGKEBFHLMC = 1;
            }

            if (isNew) SpendCoins(GetLinkCost(link, explored));
        }
        else
        {
            RemoveLinks(x => IsSameLink(x, link));
        }

        Settle();
        RequestState();
        return Retcode.RetSucc;
    }

    private static bool IsSameLink(IEHCMOANOPB a, IEHCMOANOPB b) =>
        (a.CJJNMMNOOGO == b.CJJNMMNOOGO && a.DGIKKNNLMLL == b.DGIKKNNLMLL) ||
        (a.CJJNMMNOOGO == b.DGIKKNNLMLL && a.DGIKKNNLMLL == b.CJJNMMNOOGO);

    private void RemoveLinks(Func<IEHCMOANOPB, bool> match)
    {
        for (var i = _state.BKMFGDPMOBO.Count - 1; i >= 0; i--)
            if (match(_state.BKMFGDPMOBO[i]))
                _state.BKMFGDPMOBO.RemoveAt(i);
    }

    private int GetLinkCost(IEHCMOANOPB link, ONAMNGOBEOO? explored)
    {
        var cost = explored == null ? 0 : Config.GetBase(explored.NKLDHONMBMP, 0, 1)?.Cost ?? 0;
        if (GetPosition(link.CJJNMMNOOGO) is not { } from || GetPosition(link.DGIKKNNLMLL) is not { } to) return cost;
        var length = MathF.Sqrt(DistanceSquared(from, to)) / Config.LinkUnitLength;
        return cost + (int)MathF.Ceiling(length) * Config.LinkUnitCost;
    }

    /// <summary>Picks the base a planet develops into (action 1) or raises its level (action 2).</summary>
    public (Retcode, HODLNFBHGCM?) OperateBase(JHBFGEBAEEA req)
    {
        if (!EnsureGalaxy()) return (InvalidRequest, null);
        AcceptState(req.JBMJPJEKNGN);
        if (FindPlanet(req.LOBPHAPPNNP) is not { } planet) return (InvalidRequest, null);

        // The client raises the level before it takes the snapshot, so the uploaded level is the one that is paid for.
        if (req.NCKLLHBKJCE == PONMLMCGLOP.Kmcbbkihbkf)
            SpendCoins(Config.GetBaseLevel(req.NIGOLPFEKHB, GetLevel(planet))?.Cost ?? 0);

        Settle();
        RequestState();
        return (Retcode.RetSucc, planet.CJEDDGANILI);
    }

    /// <summary>
    ///     Builds a facility into a planet's slot (action 1) or takes it out (action 2), and returns the planet's slots.
    ///     The client undoes the facility's effects unless they were pushed before the reply (HOPDHEBHJND.LMNAJMNPNDI).
    /// </summary>
    public (Retcode, NBAKFPNDKFK?) OperateSlot(EOGDFDDOMFB req)
    {
        if (!EnsureGalaxy()) return (InvalidRequest, null);
        AcceptState(req.JBMJPJEKNGN);
        var isBuild = req.NCKLLHBKJCE == EMHKNAACFKC.Akjabinegdj;
        var facility = Config.GetFacility(req.OMFGAABELHE);
        if (FindPlanet(req.LOBPHAPPNNP) is not { } planet || (isBuild && facility == null)) return (InvalidRequest, null);

        planet.PGDMPAIIIFJ ??= new OHOHFLLGFGP();
        var slots = planet.PGDMPAIIIFJ.KDMPDCEPELF ??= new NBAKFPNDKFK();
        for (var i = slots.JJHMEHGELNO.Count - 1; i >= 0; i--)
            if (slots.JJHMEHGELNO[i].NPHAJEKCBKF == req.NPHAJEKCBKF)
                slots.JJHMEHGELNO.RemoveAt(i);
        RemoveEffects(x => x.NFMKOFNEKLA == SlotEffectSource && x.BNEFLBPCPOI == req.LOBPHAPPNNP &&
                           x.GMPNLIFPGEO == req.NPHAJEKCBKF);

        if (isBuild)
        {
            slots.JJHMEHGELNO.Add(new KINAKEJFGPM { NPHAJEKCBKF = req.NPHAJEKCBKF, OMFGAABELHE = req.OMFGAABELHE });
            foreach (var effect in facility!.Effects)
                AddEffect(effect, SlotEffectSource, req.LOBPHAPPNNP, req.NPHAJEKCBKF);
            SpendCoins(facility.Cost);
            Data.BuiltFacilities[facility.Id] = Data.BuiltFacilities.GetValueOrDefault(facility.Id) + 1;
        }

        Settle();
        RequestState();
        return (Retcode.RetSucc, slots.Clone());
    }

    /// <summary>Builds a satellite (action 1, which gets a new id) or takes one down (action 2).</summary>
    public (Retcode, GACPIDOGGLB) OperateFacility(EGBMDHNPKFC req)
    {
        var reply = new GACPIDOGGLB { LOBPHAPPNNP = req.LOBPHAPPNNP };
        if (!EnsureGalaxy()) return (InvalidRequest, reply);
        AcceptState(req.JBMJPJEKNGN);

        if (req.NCKLLHBKJCE == BABBPHKLEAF.Akjabinegdj)
        {
            if (Config.GetSatellite(req.NKLDHONMBMP) is not { } satellite) return (InvalidRequest, reply);
            var facility = new GACPIDOGGLB
            {
                LOBPHAPPNNP = _record!.NextFacilityId++,
                NKLDHONMBMP = req.NKLDHONMBMP,
                PECPBEOHOJC = req.PECPBEOHOJC?.Clone(),
                CJEDDGANILI = new HODLNFBHGCM()
            };
            // The attached planet and the camp share one oneof; an attached satellite counts as the player's.
            if (req.PGOOCHNOKBH is { DJBFBNGBGAK: > 0 } extra)
                facility.FBPMGFINPCA = new NFKFDKEMJKN { FOOFEAKNBGA = new AEIFOOLEJFM { DJBFBNGBGAK = extra.DJBFBNGBGAK } };
            else if (satellite.Type == StarRoadsSatelliteType.Broadcaster)
                SetCamp(facility, PlayerCamp);

            _state.FAJOJDFNGIB.Add(facility);
            PayForSatellite(satellite);
            Data.BuiltSatellites[satellite.StarType] = Data.BuiltSatellites.GetValueOrDefault(satellite.StarType) + 1;
            reply = facility.Clone();
        }
        else
        {
            if (FindFacility(req.LOBPHAPPNNP) is not { } facility) return (InvalidRequest, reply);
            _state.FAJOJDFNGIB.Remove(facility);
            RemoveLinks(x => x.CJJNMMNOOGO == req.LOBPHAPPNNP || x.DGIKKNNLMLL == req.LOBPHAPPNNP);
        }

        Settle();
        RequestState();
        return (Retcode.RetSucc, reply);
    }

    /// <summary>
    ///     Charges a satellite, unless one granted for free is left. CIMBGKBDDHI holds how many of those are used up.
    /// </summary>
    private void PayForSatellite(StarRoadsSatelliteConfig satellite)
    {
        var granted = ActiveEffects(StarRoadsEffectType.GrantSatelliteFreeBuildCount)
            .Where(x => x.Param1 == satellite.StarType).Sum(x => (long)x.Param2);
        _state.CIMBGKBDDHI ??= new IBPNCEIILFC();
        var used = _state.CIMBGKBDDHI.OMJIPANLOCM.FirstOrDefault(x => x.NKLDHONMBMP == satellite.StarType);
        if (granted > (used?.DLMBCCCPCKJ ?? 0))
        {
            if (used == null)
            {
                used = new NAAMAIAEPBE { NKLDHONMBMP = satellite.StarType };
                _state.CIMBGKBDDHI.OMJIPANLOCM.Add(used);
            }

            used.DLMBCCCPCKJ++;
            AddChange(new LFPJEHMINAN { OLLCJMMNLGJ = used.Clone() });
            return;
        }

        var reduction = ActiveEffects(StarRoadsEffectType.SatelliteBuildCostReduce).Sum(x => (int)x.Param1);
        SpendCoins((Config.GetBase(satellite.StarType, 0, 0)?.Cost ?? 0) * Math.Max(0, 100 - reduction) / 100);
    }

    /// <summary>
    ///     Buys a satellite that stands on the map. A broadcaster of the opponent changes sides with it.
    /// </summary>
    public Retcode BuySatellite(uint id)
    {
        if (!EnsureGalaxy() || FindFacility(id) is not { } facility) return InvalidRequest;
        if (facility.IFIGFODOPBB) return Retcode.RetSucc;

        facility.IFIGFODOPBB = true;
        if (GetCamp(facility) == EnemyCamp)
        {
            SetCamp(facility, PlayerCamp);
            _record!.ConvertedBroadcasters.Add(id);
        }

        SpendCoins(Config.GetSatellite(facility.NKLDHONMBMP)?.BuyCost ?? 0);
        _record!.BoughtSatellites[facility.NKLDHONMBMP] =
            _record.BoughtSatellites.GetValueOrDefault(facility.NKLDHONMBMP) + 1;
        AddChange(new LFPJEHMINAN { NKNDFPILPMI = facility.Clone() });
        Settle();
        RequestState();
        return Retcode.RetSucc;
    }

    /// <summary>
    ///     Attacks the beast that holds a sector. Both sides lose what the weaker one has, and the player wins a draw
    ///     (JNCGNCHGIDI.KHJNHDOJDDP). A beast that is not beaten is back at full strength.
    /// </summary>
    public Retcode Challenge(uint zoneId)
    {
        if (!EnsureGalaxy()) return InvalidRequest;
        var sector = _galaxy!.Sectors.FirstOrDefault(x => x.BossId != 0 && (x.Id == zoneId || x.BossId == zoneId));
        var boss = _galaxy.Instances.FirstOrDefault(x => x.Id == sector?.BossId);
        if (boss == null) return InvalidRequest;
        if (_record!.DefeatedBosses.Contains(boss.Id)) return Retcode.RetSucc;

        var isVictory = _record.Fleet >= boss.EnemyCount;
        var lost = Math.Min(_record.Fleet, boss.EnemyCount);
        _record.Fleet -= lost;
        AddResourceChange(FleetResourceId, -lost, _record.Fleet);

        if (isVictory)
        {
            _record.DefeatedBosses.Add(boss.Id);
            if (FindPlanet(boss.Id) is { } planet)
            {
                planet.PGDMPAIIIFJ ??= new OHOHFLLGFGP();
                planet.PGDMPAIIIFJ.DDJMHDMIFIH = new BADEIIGLLKP { GEMNFNMDFPG = true };
                AddChange(new LFPJEHMINAN { FLJMNKNIBMD = planet.Clone() });
            }

            AddFleetChange();
        }

        Settle();
        return Retcode.RetSucc;
    }

    /// <summary>The settled map the client sends when asked for it (<see cref="RequestState" />).</summary>
    public Retcode SyncState(KECBBHAAKPE? state)
    {
        if (!EnsureGalaxy()) return InvalidRequest;
        AcceptState(state);
        Settle();
        return Retcode.RetSucc;
    }

    #endregion

    #region Time

    /// <summary>Ends the day. Income and planes arrive with every seventh day.</summary>
    public Retcode AdvanceStep()
    {
        if (!EnsureGalaxy()) return InvalidRequest;
        _record!.Steps++;
        AddResourceChange(StepResourceId, 1, _record.Steps);

        if (_record.Steps % Config.StepsPerRound == 0)
        {
            var income = GetWeeklyIncome();
            var total = Math.Max(0, _record.Coins + income);
            AddResourceChange(CoinResourceId, total - _record.Coins, total, true);
            _record.Coins = total;
            if (income > 0) Data.CoinsEarned += income;
            BuildFleet();
        }

        Settle();
        return Retcode.RetSucc;
    }

    /// <summary>
    ///     The client offers only what the player can pay (LinkFailReason.InsufficientCoin and the like), so this does not
    ///     refuse an operation.
    /// </summary>
    private void SpendCoins(int cost)
    {
        if (cost <= 0) return;
        var total = Math.Max(0, _record!.Coins - cost);
        AddResourceChange(CoinResourceId, total - _record.Coins, total);
        _record.Coins = total;
    }

    #endregion

    #region Stories, guides, tech

    /// <summary>
    ///     A story was read to its end. <paramref name="options" /> are the option indexes picked on the way, which decide
    ///     the result and with it the effects. They are granted once.
    /// </summary>
    public Retcode CompleteStory(uint storyId, IReadOnlyList<uint> options)
    {
        if (!EnsureGalaxy()) return InvalidRequest;
        var story = Config.GetStory(storyId);
        if (story == null || story.Galaxy != _record!.GalaxyId) return InvalidRequest;
        if (_record.Stories.GetValueOrDefault(storyId)) return Retcode.RetSucc;

        _record.Stories[storyId] = true;
        var result = GetStoryResult(story, options);
        foreach (var effect in Config.StoryResults.FirstOrDefault(x => x.Id == result)?.Effects ?? [])
            GrantEffect(effect, storyId);
        Settle();
        return Retcode.RetSucc;
    }

    private uint GetStoryResult(StarRoadsStoryConfig story, IReadOnlyList<uint> options)
    {
        var sequenceId = story.Sequence;
        var picked = 0;
        var visited = new HashSet<uint>();
        while (sequenceId != 0 && visited.Add(sequenceId))
        {
            var sequence = Config.Sequences.FirstOrDefault(x => x.Id == sequenceId);
            if (sequence == null) return 0;
            if (sequence.Branches.Count > 0)
            {
                sequenceId = sequence.Branches.FirstOrDefault(x => x.Condition == 0 || IsConditionMet(x.Condition))?.Next ?? 0;
                continue;
            }

            if (sequence.Options.Count > 0)
            {
                var index = picked < options.Count ? options[picked++] : 0;
                var option = sequence.Options.FirstOrDefault(x => x.Index == index) ?? sequence.Options[0];
                if (option.Result != 0) return option.Result;
                sequenceId = option.Next;
                continue;
            }

            if (sequence.Result != 0) return sequence.Result;
            sequenceId = sequence.Next;
        }

        return 0;
    }

    /// <summary>A guide (StarRoadGuide or StarRoadNewGuide) was finished. The client decides itself when to start one.</summary>
    public Retcode FinishGuide(uint guideId)
    {
        if (!EnsureGalaxy()) return InvalidRequest;
        if (!_record!.FinishedGuides.Contains(guideId)) _record.FinishedGuides.Add(guideId);
        Settle();
        return Retcode.RetSucc;
    }

    /// <summary>Unlocks a tech with inspiration. Its effects apply to every galaxy.</summary>
    public Retcode ActivateTech(uint techId)
    {
        var tech = Config.GetTech(techId);
        if (tech == null) return InvalidRequest;
        if (Data.Techs.Contains(techId)) return Retcode.RetSucc;
        if (Data.SkillPoints < tech.Cost || Data.Galaxies.GetValueOrDefault(tech.UnlockGalaxy)?.IsFinished != true)
            return InvalidRequest;

        Data.SkillPoints -= tech.Cost;
        Data.Techs.Add(techId);
        AddSkillPointChange();
        if (_record != null)
        {
            AddTechEffects();
            Settle();
        }

        MarkDirty();
        return Retcode.RetSucc;
    }

    /// <summary>Remembers how far the player read a fiction chapter.</summary>
    public void SaveFictionCheckpoint(uint chapterId, uint sequenceId)
    {
        Data.FictionCheckpoints[chapterId] = sequenceId;
        MarkDirty();
    }

    #endregion
}
