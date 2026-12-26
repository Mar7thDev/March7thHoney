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
        if (!EnsureGalaxy() || _record is not { } record || req.AGAJIPJKBFF is not { } link ||
            req.NCKLLHBKJCE is not (EABKHOGPIPF.Egfcfcbhjjp or EABKHOGPIPF.Ajnhjbnlkaj) ||
            link.CJJNMMNOOGO == link.DGIKKNNLMLL || GetPosition(link.CJJNMMNOOGO) == null ||
            GetPosition(link.DGIKKNNLMLL) == null || !TryReadMap(req.JBMJPJEKNGN, out var candidate))
            return InvalidRequest;

        var existing = candidate.BKMFGDPMOBO.FirstOrDefault(row => IsSameLink(row, link));
        var cost = 0;
        if (req.NCKLLHBKJCE == EABKHOGPIPF.Egfcfcbhjjp)
        {
            if (existing == null)
            {
                var from = candidate.OHJNMOFKFDN.FirstOrDefault(p => p.LOBPHAPPNNP == link.CJJNMMNOOGO);
                var to = candidate.OHJNMOFKFDN.FirstOrDefault(p => p.LOBPHAPPNNP == link.DGIKKNNLMLL);
                if (from != null && to != null && GetLevel(from) == 0 && GetLevel(to) == 0) return InvalidRequest;
                var explored = to != null && GetLevel(to) == 0 ? to :
                    from != null && GetLevel(from) == 0 ? from : null;
                if (Config.LinkUnitLength <= 0 || Config.LinkUnitCost < 0) return InvalidRequest;
                cost = GetLinkCost(link, explored);
                if (cost < 0 || cost > record.Coins) return InvalidRequest;
                candidate.BKMFGDPMOBO.Add(link.Clone());
                if (explored != null)
                {
                    explored.CJEDDGANILI ??= new HODLNFBHGCM();
                    explored.CJEDDGANILI.AAGKEBFHLMC = 1;
                }
            }
        }
        else if (existing != null)
        {
            candidate.BKMFGDPMOBO.Remove(existing);
        }

        if (!TryCommitMap(candidate)) return InvalidRequest;
        SpendCoins(cost);
        Settle();
        RequestState();
        return Retcode.RetSucc;
    }

    private static bool IsSameLink(IEHCMOANOPB a, IEHCMOANOPB b) =>
        (a.CJJNMMNOOGO == b.CJJNMMNOOGO && a.DGIKKNNLMLL == b.DGIKKNNLMLL) ||
        (a.CJJNMMNOOGO == b.DGIKKNNLMLL && a.DGIKKNNLMLL == b.CJJNMMNOOGO);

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
        if (!EnsureGalaxy() || _record is not { } record ||
            req.NCKLLHBKJCE is not (PONMLMCGLOP.Oopjcbaikma or PONMLMCGLOP.Kmcbbkihbkf) ||
            FindPlanet(req.LOBPHAPPNNP) is not { } current || GetLevel(current) == 0 ||
            Config.GetStarType(current.NKLDHONMBMP) is not { } type ||
            !type.Developments.Contains(req.NIGOLPFEKHB) || !TryReadMap(req.JBMJPJEKNGN, out var candidate))
            return (InvalidRequest, null);
        var planet = candidate.OHJNMOFKFDN.First(p => p.LOBPHAPPNNP == req.LOBPHAPPNNP);
        var level = GetLevel(current);
        var reported = req.JBMJPJEKNGN?.OHJNMOFKFDN.FirstOrDefault(p => p.LOBPHAPPNNP == req.LOBPHAPPNNP)
            ?.CJEDDGANILI;
        if (reported == null || reported.GCIDABGHIHN != req.NIGOLPFEKHB) return (InvalidRequest, null);
        if (reported.AAGKEBFHLMC == level && current.CJEDDGANILI.GCIDABGHIHN == req.NIGOLPFEKHB)
            return (Retcode.RetSucc, current.CJEDDGANILI.Clone());

        // FJLDAAMAPEP applies the chosen development at level 2 and uploads each later upgrade
        // at its new level. Require exactly one level change and keep the selected branch thereafter.
        var choose = req.NCKLLHBKJCE == PONMLMCGLOP.Oopjcbaikma;
        if (reported.AAGKEBFHLMC != level + 1 || (choose && level != 1) ||
            (level > 1 && current.CJEDDGANILI.GCIDABGHIHN != req.NIGOLPFEKHB) ||
            Config.GetBaseLevel(req.NIGOLPFEKHB, level + 1) is not { } target ||
            !target.Conditions.All(id => MeetsBaseCondition(current, id))) return (InvalidRequest, null);
        var cost = choose ? 0 : target.Cost;
        if (cost < 0 || cost > record.Coins) return (InvalidRequest, null);
        planet.CJEDDGANILI.AAGKEBFHLMC = level + 1;
        planet.CJEDDGANILI.GCIDABGHIHN = req.NIGOLPFEKHB;
        if (!TryCommitMap(candidate)) return (InvalidRequest, null);
        SpendCoins(cost);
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
        if (!EnsureGalaxy() || _record is not { } record ||
            req.NCKLLHBKJCE is not (EMHKNAACFKC.Akjabinegdj or EMHKNAACFKC.Ajnhjbnlkaj) ||
            FindPlanet(req.LOBPHAPPNNP) is not { } current || GetBase(current) is not { } row ||
            req.NPHAJEKCBKF >= row.Slots || !TryReadMap(req.JBMJPJEKNGN, out var candidate))
            return (InvalidRequest, null);

        var isBuild = req.NCKLLHBKJCE == EMHKNAACFKC.Akjabinegdj;
        var facility = Config.GetFacility(req.OMFGAABELHE);
        var planet = candidate.OHJNMOFKFDN.First(p => p.LOBPHAPPNNP == req.LOBPHAPPNNP);
        planet.PGDMPAIIIFJ ??= new OHOHFLLGFGP();
        var slots = planet.PGDMPAIIIFJ.KDMPDCEPELF ??= new NBAKFPNDKFK();
        var previous = slots.JJHMEHGELNO.FirstOrDefault(s => s.NPHAJEKCBKF == req.NPHAJEKCBKF);
        if (isBuild)
        {
            if (facility == null || !CanBuildFacility(facility, row)) return (InvalidRequest, null);
            if (previous?.OMFGAABELHE == req.OMFGAABELHE) return (Retcode.RetSucc, slots.Clone());
            if (facility.Cost < 0 || facility.Cost > record.Coins) return (InvalidRequest, null);
        }
        else if (previous == null || req.OMFGAABELHE != 0 && req.OMFGAABELHE != previous.OMFGAABELHE)
        {
            return (InvalidRequest, null);
        }

        if (previous != null) slots.JJHMEHGELNO.Remove(previous);
        if (!TryCommitMap(candidate)) return (InvalidRequest, null);
        RemoveEffects(x => x.NFMKOFNEKLA == SlotEffectSource && x.BNEFLBPCPOI == req.LOBPHAPPNNP &&
                           x.GMPNLIFPGEO == req.NPHAJEKCBKF);
        if (isBuild && facility != null)
        {
            slots.JJHMEHGELNO.Add(new KINAKEJFGPM { NPHAJEKCBKF = req.NPHAJEKCBKF, OMFGAABELHE = req.OMFGAABELHE });
            foreach (var effect in facility.Effects)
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
        if (!EnsureGalaxy() || _record is not { } record ||
            req.NCKLLHBKJCE is not (BABBPHKLEAF.Akjabinegdj or BABBPHKLEAF.Ajnhjbnlkaj) ||
            !TryReadMap(req.JBMJPJEKNGN, out var candidate)) return (InvalidRequest, reply);

        if (req.NCKLLHBKJCE == BABBPHKLEAF.Akjabinegdj)
        {
            if (Config.GetSatellite(req.NKLDHONMBMP) is not { } satellite ||
                !IsSatelliteBuildable(satellite)) return (InvalidRequest, reply);
            var attachedId = req.PGOOCHNOKBH?.DJBFBNGBGAK ?? 0;
            var attached = FindPlanet(attachedId);
            if (attachedId != 0 && (attached == null || GetLevel(attached) == 0)) return (InvalidRequest, reply);
            var position = req.PECPBEOHOJC ?? attached?.PECPBEOHOJC;
            if (position == null || _galaxy is not { } galaxy ||
                position.GAOAMKBNDPN < 0 || position.EBJKJAGJGPK < 0 ||
                galaxy.Width > 0 && position.GAOAMKBNDPN > galaxy.Width ||
                galaxy.Height > 0 && position.EBJKJAGJGPK > galaxy.Height) return (InvalidRequest, reply);
            if (satellite.Type == StarRoadsSatelliteType.FleetPort &&
                galaxy.Sectors.Any(area => area.FleetPortBuildArea) &&
                !galaxy.Sectors.Any(area => area.FleetPortBuildArea &&
                    area.Contains(position.GAOAMKBNDPN, position.EBJKJAGJGPK))) return (InvalidRequest, reply);
            var old = candidate.FAJOJDFNGIB.FirstOrDefault(body => body.PECPBEOHOJC?.Equals(position) == true);
            if (old != null) return old.EGLCHOIEGII == 0 && old.NKLDHONMBMP == satellite.StarType &&
                                    (old.FBPMGFINPCA?.FOOFEAKNBGA?.DJBFBNGBGAK ?? 0) == attachedId
                ? (Retcode.RetSucc, old.Clone()) : (InvalidRequest, reply);

            var limit = satellite.BuildLimit + ActiveEffects(StarRoadsEffectType.SatelliteIncreaseBuildLimit)
                .Where(x => x.List.Contains(satellite.StarType)).Sum(x => (int)x.Param1);
            if (candidate.FAJOJDFNGIB.Count(body => body.EGLCHOIEGII == 0 && body.NKLDHONMBMP == satellite.StarType)
                >= limit) return (InvalidRequest, reply);
            var free = HasFreeBuild(satellite);
            var cost = free ? 0 : SatelliteCost(satellite);
            if (cost < 0 || cost > record.Coins || record.NextFacilityId == uint.MaxValue)
                return (InvalidRequest, reply);
            var facility = new GACPIDOGGLB
            {
                LOBPHAPPNNP = record.NextFacilityId,
                NKLDHONMBMP = req.NKLDHONMBMP,
                PECPBEOHOJC = position.Clone(),
                CJEDDGANILI = new HODLNFBHGCM()
            };
            if (attachedId != 0)
                facility.FBPMGFINPCA = new NFKFDKEMJKN { FOOFEAKNBGA = new AEIFOOLEJFM { DJBFBNGBGAK = attachedId } };
            else if (satellite.Type == StarRoadsSatelliteType.Broadcaster)
                SetCamp(facility, PlayerCamp);

            candidate.FAJOJDFNGIB.Add(facility);
            if (!HasUniqueBodies(candidate) || !TryCommitMap(candidate)) return (InvalidRequest, reply);
            record.NextFacilityId++;
            if (free) UseFreeBuild(satellite);
            else SpendCoins(cost);
            Data.BuiltSatellites[satellite.StarType] = Data.BuiltSatellites.GetValueOrDefault(satellite.StarType) + 1;
            reply = facility.Clone();
        }
        else
        {
            var facility = candidate.FAJOJDFNGIB.FirstOrDefault(body => body.LOBPHAPPNNP == req.LOBPHAPPNNP);
            if (facility == null || facility.EGLCHOIEGII != 0) return (InvalidRequest, reply);
            candidate.FAJOJDFNGIB.Remove(facility);
            for (var i = candidate.BKMFGDPMOBO.Count - 1; i >= 0; i--)
            {
                var edge = candidate.BKMFGDPMOBO[i];
                if (edge.CJJNMMNOOGO == req.LOBPHAPPNNP || edge.DGIKKNNLMLL == req.LOBPHAPPNNP)
                    candidate.BKMFGDPMOBO.RemoveAt(i);
            }

            if (!TryCommitMap(candidate)) return (InvalidRequest, reply);
        }

        Settle();
        RequestState();
        return (Retcode.RetSucc, reply);
    }

    /// <summary>
    ///     Charges a satellite, unless one granted for free is left. CIMBGKBDDHI holds how many of those are used up.
    /// </summary>
    private bool HasFreeBuild(StarRoadsSatelliteConfig satellite)
    {
        var granted = ActiveEffects(StarRoadsEffectType.GrantSatelliteFreeBuildCount)
            .Where(x => x.Param1 == satellite.StarType).Sum(x => (long)x.Param2);
        var used = _state.CIMBGKBDDHI?.OMJIPANLOCM.FirstOrDefault(x => x.NKLDHONMBMP == satellite.StarType);
        return granted > (used?.DLMBCCCPCKJ ?? 0);
    }

    private void UseFreeBuild(StarRoadsSatelliteConfig satellite)
    {
        _state.CIMBGKBDDHI ??= new IBPNCEIILFC();
        var used = _state.CIMBGKBDDHI.OMJIPANLOCM.FirstOrDefault(x => x.NKLDHONMBMP == satellite.StarType);
        if (used == null)
        {
            used = new NAAMAIAEPBE { NKLDHONMBMP = satellite.StarType };
            _state.CIMBGKBDDHI.OMJIPANLOCM.Add(used);
        }

        used.DLMBCCCPCKJ++;
        AddChange(new LFPJEHMINAN { OLLCJMMNLGJ = used.Clone() });
    }

    private int SatelliteCost(StarRoadsSatelliteConfig satellite)
    {
        if (Config.GetBase(satellite.StarType, 0, 0) is not { } row) return -1;
        var reduction = ActiveEffects(StarRoadsEffectType.SatelliteBuildCostReduce).Sum(x => (int)x.Param1);
        return row.Cost * Math.Max(0, 100 - reduction) / 100;
    }

    /// <summary>
    ///     Buys a satellite that stands on the map. A broadcaster of the opponent changes sides with it.
    /// </summary>
    public Retcode BuySatellite(uint id)
    {
        if (!EnsureGalaxy() || FindFacility(id) is not { EGLCHOIEGII: > 0 } facility ||
            Config.GetSatellite(facility.NKLDHONMBMP) is not { BuyCost: > 0 } satellite) return InvalidRequest;
        if (facility.IFIGFODOPBB) return Retcode.RetSucc;
        if (_record == null || satellite.BuyCost > _record.Coins ||
            !satellite.BuyConditions.All(IsConditionMet)) return InvalidRequest;

        facility.IFIGFODOPBB = true;
        if (GetCamp(facility) == EnemyCamp)
        {
            SetCamp(facility, PlayerCamp);
            _record!.ConvertedBroadcasters.Add(id);
        }

        SpendCoins(satellite.BuyCost);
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
        if (!EnsureGalaxy() || state == null || !TryReadMap(state, out var candidate) || !TryCommitMap(candidate))
            return InvalidRequest;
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

    /// <summary>Applies a cost checked before committing the updated map.</summary>
    private void SpendCoins(int cost)
    {
        if (cost <= 0) return;
        var total = _record!.Coins - cost;
        AddResourceChange(CoinResourceId, total - _record.Coins, total);
        _record.Coins = total;
    }

    #endregion

    #region Tech

    /// <summary>Unlocks a tech with inspiration. Its effects apply to every galaxy.</summary>
    public Retcode ActivateTech(uint techId)
    {
        var tech = Config.GetTech(techId);
        if (!IsAvailable || tech == null) return InvalidRequest;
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

    #endregion
}
