using March7thHoney.Data.Custom;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.StarRoads;

/// <summary>What a body earns and costs in a week, as the client splits it (BNMNGLOGACO).</summary>
public readonly record struct StarRoadsIncome(uint Id, int Trade, int Facility, int Other, int Percent, int Upkeep)
{
    public int Total
    {
        get
        {
            var sum = Trade + Facility + Other;
            return sum + sum * Percent / 100;
        }
    }
}

public partial class StarRoadsManager
{
    /// <summary>StarRoadResource 10, organic solvent, stands in for water (ConstValueClient StarRoad_ResourceSubstituteMap).</summary>
    private const uint WaterResourceId = 4;

    private const uint SolventResourceId = 10;

    /// <summary>
    ///     Source (IEIBJFENAOL) of the coins and planes a week brings. The client announces the new planes only for this
    ///     value (NBPOPIIMOLP.CCPFOEDDHCI).
    /// </summary>
    private const IEIBJFENAOL WeeklyChangeSource = (IEIBJFENAOL)6;

    private int _craftsmen;
    private List<StarRoadsIncome> _income = [];

    #region Bodies

    private ONAMNGOBEOO? FindPlanet(uint id) => _state.OHJNMOFKFDN.FirstOrDefault(x => x.LOBPHAPPNNP == id);
    private GACPIDOGGLB? FindFacility(uint id) => _state.FAJOJDFNGIB.FirstOrDefault(x => x.LOBPHAPPNNP == id);

    /// <summary>0 until the star is reached by a link.</summary>
    private static uint GetLevel(ONAMNGOBEOO planet) => planet.CJEDDGANILI?.AAGKEBFHLMC ?? 0;

    private static StarRoadsBaseLevelConfig? GetBase(ONAMNGOBEOO planet) =>
        Config.GetBase(planet.NKLDHONMBMP, planet.CJEDDGANILI?.GCIDABGHIHN ?? 0, GetLevel(planet));

    private LAFIJDKDDON? GetPosition(uint id) =>
        FindPlanet(id)?.PECPBEOHOJC ?? FindFacility(id)?.PECPBEOHOJC ??
        _state.CEKAMOBDOFO.FirstOrDefault(x => x.LOBPHAPPNNP == id)?.PECPBEOHOJC;

    private static float DistanceSquared(LAFIJDKDDON a, LAFIJDKDDON b)
    {
        float x = a.GAOAMKBNDPN - b.GAOAMKBNDPN, y = a.EBJKJAGJGPK - b.EBJKJAGJGPK;
        return x * x + y * y;
    }

    private static bool IsInRange(LAFIJDKDDON? a, LAFIJDKDDON? b, int radius) =>
        a != null && b != null && DistanceSquared(a, b) <= (float)radius * radius;

    /// <summary>
    ///     A satellite the player built has no map id. One from the map is the player's once bought, or from the start when
    ///     it is not for sale.
    /// </summary>
    private static bool IsOwned(GACPIDOGGLB facility) => facility.EGLCHOIEGII == 0 || facility.IFIGFODOPBB ||
        Config.GetSatellite(facility.NKLDHONMBMP) is { BuyCost: 0 };

    private static uint GetCamp(GACPIDOGGLB facility) => facility.FBPMGFINPCA switch
    {
        { FOOFEAKNBGA: not null } => PlayerCamp,
        { LPEBFMDMIBE: { } camp } => camp.OPHKHKGIDBO,
        _ => 0
    };

    private static void SetCamp(GACPIDOGGLB facility, uint camp) =>
        facility.FBPMGFINPCA = new NFKFDKEMJKN { LPEBFMDMIBE = new KGFEKOCEFHG { OPHKHKGIDBO = camp } };

    private bool IsLinked(uint id) => _state.BKMFGDPMOBO.Any(x => x.CJJNMMNOOGO == id || x.DGIKKNNLMLL == id);

    #endregion

    #region Trade

    /// <summary>One resource going from a body to another; <see cref="Target" /> is the final one, past any relay.</summary>
    private readonly record struct TradeFlow(uint Source, uint SourceType, uint Resource, uint Target, int Count);

    private IEnumerable<(uint Id, uint Type, CKOEJAIMAJF Trade)> TradingBodies()
    {
        foreach (var planet in _state.OHJNMOFKFDN)
            if (GetLevel(planet) > 0 && planet.CJEDDGANILI.BAGDGBMOLJC is { } trade)
                yield return (planet.LOBPHAPPNNP, planet.NKLDHONMBMP, trade);
        foreach (var facility in _state.FAJOJDFNGIB)
            if (facility.CJEDDGANILI?.BAGDGBMOLJC is { } trade)
                yield return (facility.LOBPHAPPNNP, facility.NKLDHONMBMP, trade);
    }

    private List<TradeFlow> GetTradeFlows() => TradingBodies().SelectMany(x => x.Trade.JGMNKJIEHDM.Select(flow =>
        new TradeFlow(x.Id, x.Type, flow.IHEJDFKAAKH, flow.DFAMFODHMAH, flow.HCDEOKNIGKG))).ToList();

    private uint? GetStarType(uint id) => FindPlanet(id)?.NKLDHONMBMP ?? FindFacility(id)?.NKLDHONMBMP ??
        _state.CEKAMOBDOFO.FirstOrDefault(x => x.LOBPHAPPNNP == id)?.NKLDHONMBMP;

    /// <summary>What a planet produces with its facilities and story effects.</summary>
    private int GetOutput(ONAMNGOBEOO planet, uint resource)
    {
        if (GetLevel(planet) == 0) return 0;
        var output = (int)(GetBase(planet)?.Outputs.GetValueOrDefault(resource) ?? 0);
        foreach (var effect in ActiveEffects(StarRoadsEffectType.StarIncreaseOutputResource, planet.LOBPHAPPNNP))
            if (effect.Param1 == resource)
                output += (int)effect.Param2;
        return output;
    }

    #endregion

    #region Income

    private int GetWeeklyIncome() => _income.Sum(x => x.Total - x.Upkeep);

    /// <summary>
    ///     Income follows the client's own calculation for its previews (DMMDCHIIOIJ): exports, facilities and idle
    ///     resources, then a percentage on the sum. A body earns for what it exports.
    /// </summary>
    private List<StarRoadsIncome> CalculateIncome(List<TradeFlow> flows)
    {
        var resourceBonus = ActiveEffects(StarRoadsEffectType.ResourceIncomeIncrease).ToList();
        var incomeBonus = ActiveEffects(StarRoadsEffectType.StarTypeIncreaseStarIncome).ToList();
        var upkeepCuts = ActiveEffects(StarRoadsEffectType.StarTypeReduceMaintenance).ToList();
        var idleBonus = ActiveEffects(StarRoadsEffectType.StarTypeConvertIdleResourceToIncome).ToList();
        var trade = TradingBodies().ToDictionary(x => x.Id, x => x.Trade);

        var result = new List<StarRoadsIncome>();
        foreach (var planet in _state.OHJNMOFKFDN)
            if (GetLevel(planet) > 0)
                result.Add(Calculate(planet.LOBPHAPPNNP, planet.NKLDHONMBMP, GetBase(planet)));
        foreach (var facility in _state.FAJOJDFNGIB)
            if (IsOwned(facility))
                result.Add(Calculate(facility.LOBPHAPPNNP, facility.NKLDHONMBMP,
                    Config.GetBase(facility.NKLDHONMBMP, 0, 0)));
        return result;

        StarRoadsIncome Calculate(uint id, uint starType, StarRoadsBaseLevelConfig? row)
        {
            var exports = flows.Where(x => x.Source == id).Sum(x => x.Count * Config.TradeIncome *
                (100 + resourceBonus.Where(e => e.List.Contains(x.Resource)).Sum(e => (int)e.Param1)));

            var facilities = ActiveEffects(StarRoadsEffectType.StarIncreaseIncome, id).Sum(x => (int)x.Param1);
            foreach (var partner in flows.Where(x => x.Source == id || x.Target == id)
                         .Select(x => x.Source == id ? x.Target : x.Source).Distinct())
                facilities += ActiveEffects(StarRoadsEffectType.StarIncreaseTradeLinkedStarsIncome, partner)
                    .Sum(x => (int)x.Param1);

            var idle = 0;
            if (trade.GetValueOrDefault(id) is { IABFEOLJGIL.Count: > 0 } body)
            {
                var rates = ActiveEffects(StarRoadsEffectType.StarConvertIdleResourceToIncome, id)
                    .Concat(idleBonus.Where(x => AppliesTo(x, starType))).ToList();
                idle = body.IABFEOLJGIL.Sum(x =>
                    x.HCDEOKNIGKG * rates.Where(e => e.Param1 == x.IHEJDFKAAKH).Sum(e => (int)e.Param2));
            }

            var percent = incomeBonus.Where(x => AppliesTo(x, starType)).Sum(x => (int)x.Param1);
            var cut = upkeepCuts.Where(x => AppliesTo(x, starType)).Sum(x => (int)x.Param1);
            return new StarRoadsIncome(id, exports / 100, facilities, idle, percent,
                (row?.Upkeep ?? 0) * Math.Max(0, 100 - cut) / 100);
        }
    }

    /// <summary>An empty list means every star type.</summary>
    private static bool AppliesTo(StarRoadsEffectConfig effect, uint starType) =>
        effect.List.Count == 0 || effect.List.Contains(starType);

    private static ONNCKJIFAHF ToIncomeProto(IEnumerable<StarRoadsIncome> income)
    {
        var proto = new ONNCKJIFAHF();
        proto.KJMLCIMAOCD.AddRange(income.Select(x => new FHDEADLINAE
        {
            LOBPHAPPNNP = x.Id,
            CLBJCBDKGKE = (uint)x.Trade,
            DAJOOIHFOPN = (uint)x.Facility,
            BMMCAFFBDDM = (uint)x.Other,
            DPGNFNBMCDD = (uint)x.Percent,
            OICGFNGNLOE = (uint)x.Upkeep
        }));
        return proto;
    }

    #endregion

    #region Derived state

    /// <summary>Recomputes what follows from the map and queues what changed.</summary>
    private void RefreshDerivedState()
    {
        var flows = GetTradeFlows();

        var income = CalculateIncome(flows);
        if (!income.SequenceEqual(_income))
        {
            _income = income;
            AddChange(new LFPJEHMINAN { JBDGILJMHMC = ToIncomeProto(income) });
        }

        _record!.HighestIncome = Math.Max(_record.HighestIncome, GetWeeklyIncome());

        RefreshProjects();
        switch (_galaxy!.Theme)
        {
            case StarRoadsTheme.Election:
                RefreshElection(flows);
                break;
            case StarRoadsTheme.DitingBeast:
                RefreshCraftsmen();
                break;
            case StarRoadsTheme.Pollution:
                RefreshPurification();
                RefreshWaterSupply(flows);
                break;
        }
    }

    /// <summary>
    ///     A project is done when enough linked stars produce what it needs (StarRoadProject). The quest "connect the port"
    ///     of galaxy 1001 counts it as a star at level 1 then.
    /// </summary>
    private void RefreshProjects()
    {
        foreach (var project in _state.CEKAMOBDOFO)
        {
            if (project.HCOFMFKFMDK || Config.GetProject(project.NKLDHONMBMP) is not { } config) continue;
            var suppliers = _state.OHJNMOFKFDN.Count(planet =>
                _state.BKMFGDPMOBO.Any(x => IsSameLink(x, new IEHCMOANOPB
                    { CJJNMMNOOGO = project.LOBPHAPPNNP, DGIKKNNLMLL = planet.LOBPHAPPNNP })) &&
                config.Resources.Any(resource => GetOutput(planet, resource) > 0));
            if (suppliers < config.Progress) continue;

            project.HCOFMFKFMDK = true;
            AddChange(new LFPJEHMINAN { HJPIEGMKHKE = project.Clone() });
        }
    }

    /// <summary>
    ///     KNCMIALLNFJ.JLACLJEPJHE reads the presence of DGGFGAGCEAB as RequiresPurification and
    ///     JJINDJJAJFG reads its runtime id as InitialPurificationSource. The client walks neighbouring
    ///     link ports to find a source. The sector circles delimit the affected planets on Lushaka.
    /// </summary>
    private void RefreshPurification()
    {
        if (_galaxy == null) return;
        var zones = _galaxy.Sectors.Where(zone => zone.Pollution).ToList();
        if (zones.Count == 0) return;
        var purifiers = _state.FAJOJDFNGIB.Where(body => IsOwned(body) &&
                Config.GetSatellite(body.NKLDHONMBMP)?.Type == StarRoadsSatelliteType.PollutionAbsorber)
            .Select(body => body.LOBPHAPPNNP).ToHashSet();
        foreach (var planet in _state.OHJNMOFKFDN)
        {
            if (planet.PECPBEOHOJC is not { } pos || !zones.Any(zone => zone.Contains(pos.GAOAMKBNDPN, pos.EBJKJAGJGPK)))
                continue;
            var id = planet.LOBPHAPPNNP;
            var source = _state.BKMFGDPMOBO
                .Where(edge => edge.CJJNMMNOOGO == id || edge.DGIKKNNLMLL == id)
                .Select(edge => edge.CJJNMMNOOGO == id ? edge.DGIKKNNLMLL : edge.CJJNMMNOOGO)
                .FirstOrDefault(purifiers.Contains);
            planet.PGDMPAIIIFJ ??= new OHOHFLLGFGP();
            if (planet.PGDMPAIIIFJ.DGGFGAGCEAB?.ALNHBIOJODI == source) continue;
            planet.PGDMPAIIIFJ.DGGFGAGCEAB = new NBHCMBBIMNK { ALNHBIOJODI = source };
            AddChange(new LFPJEHMINAN { FLJMNKNIBMD = planet.Clone() });
        }
    }

    /// <summary>
    ///     Water theme: how much water (LIFOGMDIOOF) and solvent (EHOIIGEJHCM) the stars of the stage quests receive.
    /// </summary>
    private void RefreshWaterSupply(List<TradeFlow> flows)
    {
        var targets = _galaxy!.Stages.SelectMany(x => x.Quests).SelectMany(GetQuestTargets).ToHashSet();
        var supply = new ECFHJACHNGK
        {
            LIFOGMDIOOF = (uint)flows.Where(x => x.Resource == WaterResourceId && targets.Contains(x.Target)).Sum(x => x.Count),
            EHOIIGEJHCM = (uint)flows.Where(x => x.Resource == SolventResourceId && targets.Contains(x.Target)).Sum(x => x.Count)
        };
        if (supply.Equals(_state.ENPBCDAHJCG)) return;
        _state.ENPBCDAHJCG = supply;
        AddChange(new LFPJEHMINAN { BGANDHLDHAK = supply.Clone() });

        static IEnumerable<uint> GetQuestTargets(uint quest) => Config.Quests.FirstOrDefault(x => x.Id == quest)?.List ?? [];
    }

    #endregion

    #region Election theme

    /// <summary>
    ///     Support per planet and per district. A planet gives the player one point for a satisfied demand and one for each
    ///     broadcaster in range, the opponent its starting points and its broadcasters; what exceeds the planet's slots is
    ///     taken off both sides (IPFIPCJNEOC.MFIJPLHOEOJ). A side holds a district with more than half of its slots.
    /// </summary>
    private void RefreshElection(List<TradeFlow> flows)
    {
        var broadcasters = _state.FAJOJDFNGIB
            .Select(x => (Facility: x, Config: Config.GetSatellite(x.NKLDHONMBMP), Camp: GetCamp(x)))
            .Where(x => x.Camp != 0 &&
                        x.Config?.Type is StarRoadsSatelliteType.Broadcaster or StarRoadsSatelliteType.LiveBase)
            .ToList();
        var instances = _galaxy!.Instances.Where(x => x.LikeSlots > 0).ToDictionary(x => x.Id);

        foreach (var planet in _state.OHJNMOFKFDN)
        {
            if (!instances.TryGetValue(planet.EGLCHOIEGII, out var instance)) continue;
            var covering = broadcasters.Where(x =>
                IsInRange(x.Facility.PECPBEOHOJC, planet.PECPBEOHOJC, x.Config!.Param1)).ToList();
            var likes = new PFGGLIAAAOA
            {
                OJBJHGBEMJN = instance.LikeSlots,
                DMBDAAFIIDO = instance.EnemyLikes,
                ILGDKCELCMF = IsDemandMet(planet, flows) ? 1u : 0u
            };
            likes.NPFIKIGALIA.AddRange(covering.Where(x => x.Camp == PlayerCamp).Select(x => x.Facility.LOBPHAPPNNP));
            likes.CIPKNIMKIKK.AddRange(covering.Where(x => x.Camp == EnemyCamp).Select(x => x.Facility.LOBPHAPPNNP));

            var slots = (int)instance.LikeSlots;
            var self = (int)likes.ILGDKCELCMF + likes.NPFIKIGALIA.Count;
            var enemy = (int)likes.DMBDAAFIIDO + likes.CIPKNIMKIKK.Count;
            var cut = (Math.Max(0, self + enemy - slots) + 1) / 2;
            likes.PBPIHOKONIO = (uint)Math.Clamp(self - cut, 0, slots);
            likes.OHFLKLGLMHG = (uint)Math.Clamp(enemy - cut, 0, slots);

            planet.PGDMPAIIIFJ ??= new OHOHFLLGFGP();
            if (likes.Equals(planet.PGDMPAIIIFJ.CONABLKENID)) continue;
            planet.PGDMPAIIIFJ.CONABLKENID = likes;
            AddChange(new LFPJEHMINAN
            {
                PCHHEHAOJAO = new ENNGEKKBMGO { LOBPHAPPNNP = planet.LOBPHAPPNNP, FJCAKOIDONG = likes.Clone() }
            });
        }

        foreach (var sector in _galaxy.Sectors.Where(x => x.IsElection))
        {
            uint slots = 0;
            var tally = new FPFGMBGPEJH { OCIJMEDJKNF = sector.Id };
            foreach (var planet in _state.OHJNMOFKFDN)
            {
                if (planet.PGDMPAIIIFJ?.CONABLKENID is not { } likes || planet.PECPBEOHOJC is not { } position ||
                    !sector.Contains(position.GAOAMKBNDPN, position.EBJKJAGJGPK)) continue;
                slots += likes.OJBJHGBEMJN;
                tally.FPFKJCCOIFJ += likes.PBPIHOKONIO;
                tally.KJNKBKLCGHJ += likes.OHFLKLGLMHG;
            }

            tally.JCHFCNFHCMM = (HBGDKMIINGB)(tally.FPFKJCCOIFJ > slots / 2 ? PlayerCamp
                : tally.KJNKBKLCGHJ > slots / 2 ? EnemyCamp : 0);

            var old = _state.GEOAGBJAKOP.FirstOrDefault(x => x.OCIJMEDJKNF == sector.Id);
            if (tally.Equals(old)) continue;
            if (old != null) _state.GEOAGBJAKOP.Remove(old);
            _state.GEOAGBJAKOP.Add(tally);
            AddChange(new LFPJEHMINAN { CCEKCLEKKGO = new CLMILPOCBFK { IEEKLBJFEMK = tally.Clone() } });
        }
    }

    /// <summary>Whether a reached planet that needs resources receives all of them.</summary>
    private bool IsDemandMet(ONAMNGOBEOO planet, List<TradeFlow> flows)
    {
        if (GetLevel(planet) == 0 || GetBase(planet) is not { Inputs.Count: > 0 } row) return false;
        var removed = ActiveEffects(StarRoadsEffectType.StarRemoveInputResource, planet.LOBPHAPPNNP).ToList();
        return row.Inputs.All(input =>
        {
            var needed = (int)input.Value - removed.Where(x => x.Param1 == input.Key).Sum(x => (int)x.Param2);
            var received = flows.Where(x => x.Target == planet.LOBPHAPPNNP && (x.Resource == input.Key ||
                (input.Key == WaterResourceId && x.Resource == SolventResourceId))).Sum(x => x.Count);
            return received >= needed;
        });
    }

    #endregion

    #region Beast theme

    /// <summary>
    ///     Craftsmen each command ship recruits: those of the reached stars within its range. A star in range of several
    ///     ships works for the first one.
    /// </summary>
    private Dictionary<uint, int> GetCraftsmenByShip()
    {
        var ships = _state.FAJOJDFNGIB.Where(x =>
            Config.GetSatellite(x.NKLDHONMBMP)?.Type == StarRoadsSatelliteType.CommandShip).ToList();
        var result = ships.ToDictionary(x => x.LOBPHAPPNNP, _ => 0);
        foreach (var planet in _state.OHJNMOFKFDN)
        {
            var craftsmen = GetOutput(planet, CraftsmanResourceId);
            if (craftsmen == 0) continue;
            var ship = ships.FirstOrDefault(x => IsInRange(x.PECPBEOHOJC, planet.PECPBEOHOJC,
                Config.GetSatellite(x.NKLDHONMBMP)!.Param1));
            if (ship != null) result[ship.LOBPHAPPNNP] += craftsmen;
        }

        return result;
    }

    private void RefreshCraftsmen()
    {
        var craftsmen = GetCraftsmenByShip().Values.Sum();
        if (craftsmen == _craftsmen) return;
        AddResourceChange(CraftsmanResourceId, craftsmen - _craftsmen, craftsmen);
        _craftsmen = craftsmen;
    }

    /// <summary>
    ///     Every craftsman builds a plane a week. Planes beyond what the ports hold (StarRoadSatellite Param1 each) are lost.
    /// </summary>
    private void BuildFleet()
    {
        if (_galaxy!.Theme != StarRoadsTheme.DitingBeast) return;
        var capacity = _state.FAJOJDFNGIB.Select(x => Config.GetSatellite(x.NKLDHONMBMP))
            .Where(x => x?.Type == StarRoadsSatelliteType.FleetPort).Sum(x => x!.Param1);
        var built = Math.Min(GetCraftsmenByShip().Values.Sum(), Math.Max(0, capacity - _record!.Fleet));
        if (built > 0)
        {
            _record.Fleet += built;
            _record.FleetBuilt += built;
            AddResourceChange(FleetResourceId, built, _record.Fleet, true);
        }

        AddFleetChange();
    }

    /// <summary>JPGDFPNNFLJ: what each command ship builds and the sectors taken back.</summary>
    private void AddFleetChange()
    {
        var fleet = new JPGDFPNNFLJ();
        foreach (var (ship, craftsmen) in GetCraftsmenByShip()) fleet.GHAHKCJINCA[ship] = (uint)craftsmen;
        fleet.EHBFPLOHCFN.AddRange(_galaxy!.Sectors.Where(x => _record!.DefeatedBosses.Contains(x.BossId)).Select(x => x.Id));
        _state.HJDNCCJGEAJ = fleet;
        AddChange(new LFPJEHMINAN { CNBFGGONIJL = fleet.Clone() });
    }

    #endregion
}
