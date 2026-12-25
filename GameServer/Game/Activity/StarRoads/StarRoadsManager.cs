using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.StarRoads;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.GameServer.Server.Packet.Send.StarRoads;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Activity.StarRoads;

/// <summary>
///     Cosmos in a Box (匣中银河, client namespace RPG.Client.StarRoads, activity 50171). The client simulates the map (what
///     can be linked, which resource goes where) and uploads the result with every operation (JBMJPJEKNGN). The server owns
///     the rest: coins, days, weekly income, effects, quests, stages, officers, stories and the unlocking of galaxies. It
///     pushes each change in KJLLMHOLADK. Field meanings are recovered from the 4.8.51 client and listed in
///     docs/development/star-roads.md.
/// </summary>
public partial class StarRoadsManager(PlayerInstance player) : BasePlayerComponent(player)
{
    // StarRoadResource ids.
    private const uint CoinResourceId = 101;
    private const uint SkillPointResourceId = 102;
    private const uint StepResourceId = 104;
    private const uint CraftsmanResourceId = 11;
    private const uint FleetResourceId = 12;

    /// <summary>First id of a facility the player builds; the client's stand-in service starts there too.</summary>
    private const uint FirstFacilityId = 1_000_000;

    private static readonly Logger Logger = new("StarRoads");

    private readonly List<LFPJEHMINAN> _changes = [];
    private StarRoadsGalaxyConfig? _galaxy;
    private StarRoadsGalaxyRecord? _record;
    private KECBBHAAKPE _state = new();
    private GIFCIIODCMP? _settlement;

    public PlayerStarRoadsData Data { get; } =
        DatabaseHelper.Instance!.GetInstanceOrCreateNew<PlayerStarRoadsData>(player.Uid);

    private static StarRoadsConfig Config => GameData.StarRoadsConfig;

    #region Galaxy map

    /// <summary>
    ///     GetData reply. The map draws a galaxy without name and enter button while its state is Undiscovered, which is
    ///     also what a galaxy missing from LFIEMKOCMLI has (DDAGGKJDDJG.KIOGEFBEMNL), so every galaxy is listed.
    /// </summary>
    public GOKKFPGPKDG GetData()
    {
        var rsp = new GOKKFPGPKDG
        {
            CINEAPOEEBD = Data.LastPlayedGalaxyId,
            KMANBOJCLNM = new OHPNHAOIDFA { IPPEEEBMJDO = Data.SkillPoints },
            FEOONKKLCHA = new IOIODMKIBCI()
        };
        rsp.KMANBOJCLNM.PLEHOCGFIDM.AddRange(Data.Techs);
        rsp.LFIEMKOCMLI.AddRange(Config.Galaxies.Select(ToGalaxyInfo));
        rsp.DOKLGOGMKGF.AddRange(Data.FictionCheckpoints.Select(x =>
            new IPOJCIMOMOE { KMLMHJHDMCN = x.Key, EMIAIOMOLPO = x.Value }));
        foreach (var record in Data.Galaxies.Values)
            rsp.FEOONKKLCHA.CNEOBEFFIDD.AddRange(record.Quests.Select(x => ToQuestProto(x.Key, x.Value)));
        return rsp;
    }

    /// <summary>GFNIJCAGFAP: 1 undiscovered, 2 not unlocked, 3 not started, 4 in progress, 5 finished.</summary>
    private GFNIJCAGFAP GetGalaxyState(StarRoadsGalaxyConfig galaxy)
    {
        if (Data.Galaxies.TryGetValue(galaxy.Id, out var record))
            return record.IsFinished ? GFNIJCAGFAP.Jclgjkdlkej : GFNIJCAGFAP.Plbakoenhjk;
        return IsUnlocked(galaxy) ? GFNIJCAGFAP.Jhnoikkeiaf : GFNIJCAGFAP.Lambcmfdgbg;
    }

    private bool IsUnlocked(StarRoadsGalaxyConfig galaxy) => galaxy.UnlockConditions.All(IsConditionMet);

    private CNAIKOHCDFC ToGalaxyInfo(StarRoadsGalaxyConfig galaxy) => new()
    {
        KMLMHJHDMCN = galaxy.Id,
        FFEPLIHOFLA = GetGalaxyState(galaxy),
        IPPEEEBMJDO = Data.Galaxies.GetValueOrDefault(galaxy.Id)?.SkillPoints ?? 0
    };

    #endregion

    #region Entering and leaving

    /// <summary>
    ///     Opens a galaxy where the player left it, or from its star map the first time. Null when it does not exist or is
    ///     still locked.
    /// </summary>
    public FBIENCBGMEF? EnterGalaxy(uint galaxyId)
    {
        var galaxy = Config.GetGalaxy(galaxyId);
        if (galaxy == null || (!Data.Galaxies.ContainsKey(galaxyId) && !IsUnlocked(galaxy))) return null;

        var isFirstEnter = !LoadGalaxy(galaxy);
        Data.LastPlayedGalaxyId = galaxyId;
        AddTechEffects();
        Settle();

        // The reply carries the state as it now is. Quests and the galaxy's own entry are not part of it, so those are
        // sent as changes afterwards (FlushAsync).
        _changes.Clear();
        AddChange(new LFPJEHMINAN { CINEAPOEEBD = galaxyId });
        AddChange(new LFPJEHMINAN { NJDCPJPFLOJ = ToGalaxyInfo(galaxy) });
        foreach (var (id, quest) in _record!.Quests)
            AddChange(new LFPJEHMINAN { NPNDMLGFEFI = ToQuestProto(id, quest) });

        return new FBIENCBGMEF { JEMPFGDENCA = isFirstEnter, CDOOEKCFFPD = ToGalaxyProto() };
    }

    private EMHDIPGDLIK ToGalaxyProto()
    {
        var record = _record!;
        var proto = new EMHDIPGDLIK
        {
            KMLMHJHDMCN = record.GalaxyId,
            JBMJPJEKNGN = _state.Clone(),
            NFAMEGGAJNJ = new IKCDLMLNPCO(),
            CIEGPGPKKMK = new GOHGNKJKELN { FDCFLAIILNG = record.FinishedStage },
            GALBOLNODBB = ToIncomeProto(_income),
            LAKAKKBEEPC =
            {
                new MNMCKOLBNGJ { GMPGDEINODK = CoinResourceId, FOJDEJPDKEJ = record.Coins },
                new MNMCKOLBNGJ { GMPGDEINODK = StepResourceId, FOJDEJPDKEJ = record.Steps }
            }
        };
        if (_galaxy!.Theme == StarRoadsTheme.DitingBeast)
        {
            proto.LAKAKKBEEPC.Add(new MNMCKOLBNGJ { GMPGDEINODK = CraftsmanResourceId, FOJDEJPDKEJ = _craftsmen });
            proto.LAKAKKBEEPC.Add(new MNMCKOLBNGJ { GMPGDEINODK = FleetResourceId, FOJDEJPDKEJ = record.Fleet });
        }

        proto.NFAMEGGAJNJ.LIHAEAMHILH.AddRange(record.Officers.Select(x => ToOfficerProto(x.Key, x.Value)));
        proto.EJLICIFFDKA.AddRange(record.Stories.Select(x =>
            new HDAPAMHLAMF { LNAHJENGELA = x.Key, CIHFGJDCHIA = x.Value }));
        proto.DHAFKPCKBLJ.AddRange(record.FinishedGuides);
        proto.KCGMCLILLGL.AddRange(record.OpenedRegions.Select(ToRegionVision));
        return proto;
    }

    public void LeaveGalaxy()
    {
        if (_record == null) return;
        Save();
        _record = null;
        _galaxy = null;
        _state = new KECBBHAAKPE();
        _changes.Clear();
        _settlement = null;
    }

    /// <summary>Makes a galaxy the current one. False when it had to be started from its star map.</summary>
    private bool LoadGalaxy(StarRoadsGalaxyConfig galaxy)
    {
        if (_record != null && _record.GalaxyId != galaxy.Id) LeaveGalaxy();
        _galaxy = galaxy;
        _income = [];
        _craftsmen = 0;

        if (Data.Galaxies.TryGetValue(galaxy.Id, out var record) && TryParseState(record, out var state))
        {
            _record = record;
            _state = state;
            return true;
        }

        _state = CreateState(galaxy);
        _record = new StarRoadsGalaxyRecord
        {
            GalaxyId = galaxy.Id,
            Coins = galaxy.InitialFund,
            NextFacilityId = FirstFacilityId,
            NextEffectId = 1
        };
        foreach (var officer in galaxy.InitOfficers) _record.Officers[officer] = 1;
        Data.Galaxies[galaxy.Id] = _record;
        return false;
    }

    private static bool TryParseState(StarRoadsGalaxyRecord record, out KECBBHAAKPE state)
    {
        state = new KECBBHAAKPE();
        if (record.State.Length == 0) return false;
        try
        {
            state.MergeFrom(record.State);
            return state.KMLMHJHDMCN == record.GalaxyId;
        }
        catch (InvalidProtocolBufferException e)
        {
            Logger.Error($"Saved star map of galaxy {record.GalaxyId} is unreadable; starting it over.", e);
            return false;
        }
    }

    /// <summary>
    ///     After a reconnect the client goes on with its open galaxy without entering it again, so an operation loads the
    ///     galaxy last played.
    /// </summary>
    private bool EnsureGalaxy()
    {
        if (_record != null) return true;
        if (!Data.Galaxies.ContainsKey(Data.LastPlayedGalaxyId)) return false;
        var galaxy = Config.GetGalaxy(Data.LastPlayedGalaxyId);
        if (galaxy == null) return false;
        LoadGalaxy(galaxy);
        RefreshDerivedState();
        _changes.Clear();
        return true;
    }

    #endregion

    #region Star map state

    private static KECBBHAAKPE CreateState(StarRoadsGalaxyConfig galaxy)
    {
        var state = new KECBBHAAKPE { KMLMHJHDMCN = galaxy.Id };
        foreach (var body in galaxy.Instances) AddBody(state, body);
        return state;
    }

    private static void AddBody(KECBBHAAKPE state, StarRoadsInstanceConfig body)
    {
        var position = new LAFIJDKDDON { GAOAMKBNDPN = body.X, EBJKJAGJGPK = body.Y };
        var bodyBase = new HODLNFBHGCM { AAGKEBFHLMC = body.Level, GCIDABGHIHN = body.BaseId };
        switch (body.Function)
        {
            case StarRoadsFunction.Satellite:
                var satellite = new GACPIDOGGLB
                {
                    LOBPHAPPNNP = body.Id, EGLCHOIEGII = body.Id, NKLDHONMBMP = body.StarType,
                    PECPBEOHOJC = position, CJEDDGANILI = bodyBase
                };
                if (body.Camp != 0) SetCamp(satellite, body.Camp);
                state.FAJOJDFNGIB.Add(satellite);
                break;
            case StarRoadsFunction.Project:
                state.CEKAMOBDOFO.Add(new IMHOPDDMKOI
                {
                    LOBPHAPPNNP = body.Id, EGLCHOIEGII = body.Id, NKLDHONMBMP = body.StarType, PECPBEOHOJC = position
                });
                break;
            default:
                state.OHJNMOFKFDN.Add(new ONAMNGOBEOO
                {
                    LOBPHAPPNNP = body.Id, EGLCHOIEGII = body.Id, NKLDHONMBMP = body.StarType,
                    PECPBEOHOJC = position, CJEDDGANILI = bodyBase
                });
                break;
        }
    }

    /// <summary>
    ///     Takes over the map the client uploaded. The client copies the parts it does not compute from what it was given,
    ///     so those keep the server's value. A snapshot taken before the reply to a build lacks the new facility.
    /// </summary>
    private void AcceptState(KECBBHAAKPE? uploaded)
    {
        if (uploaded == null || uploaded.KMLMHJHDMCN != _record!.GalaxyId) return;

        var state = uploaded.Clone();
        state.AGMDLHDNBGK.Clear();
        state.AGMDLHDNBGK.AddRange(_state.AGMDLHDNBGK);
        state.GEOAGBJAKOP.Clear();
        state.GEOAGBJAKOP.AddRange(_state.GEOAGBJAKOP);
        state.CIMBGKBDDHI = _state.CIMBGKBDDHI;
        state.HJDNCCJGEAJ = _state.HJDNCCJGEAJ;
        state.ENPBCDAHJCG = _state.ENPBCDAHJCG;

        var planets = _state.OHJNMOFKFDN.ToDictionary(x => x.LOBPHAPPNNP);
        foreach (var planet in state.OHJNMOFKFDN)
        {
            if (planets.GetValueOrDefault(planet.LOBPHAPPNNP)?.PGDMPAIIIFJ is not { } old) continue;
            if (old.CONABLKENID == null && old.DDJMHDMIFIH == null) continue;
            planet.PGDMPAIIIFJ ??= new OHOHFLLGFGP();
            planet.PGDMPAIIIFJ.CONABLKENID = old.CONABLKENID;
            planet.PGDMPAIIIFJ.DDJMHDMIFIH = old.DDJMHDMIFIH;
        }

        foreach (var project in state.CEKAMOBDOFO)
            if (_state.CEKAMOBDOFO.Any(x => x.LOBPHAPPNNP == project.LOBPHAPPNNP && x.HCOFMFKFMDK))
                project.HCOFMFKFMDK = true;

        foreach (var old in _state.FAJOJDFNGIB)
        {
            var facility = state.FAJOJDFNGIB.FirstOrDefault(x => x.LOBPHAPPNNP == old.LOBPHAPPNNP);
            if (facility == null)
            {
                state.FAJOJDFNGIB.Add(old);
                continue;
            }

            facility.IFIGFODOPBB = old.IFIGFODOPBB;
            if (old.FBPMGFINPCA != null) facility.FBPMGFINPCA = old.FBPMGFINPCA;
        }

        // A facility taken down in the meantime can still be in an older snapshot.
        for (var i = state.FAJOJDFNGIB.Count - 1; i >= 0; i--)
            if (_state.FAJOJDFNGIB.All(x => x.LOBPHAPPNNP != state.FAJOJDFNGIB[i].LOBPHAPPNNP))
                state.FAJOJDFNGIB.RemoveAt(i);

        _state = state;
    }

    private void Save()
    {
        if (_record == null) return;
        _record.State = _state.ToByteArray();
        _starLevels.Remove(_record.GalaxyId);
        MarkDirty();
    }

    private void MarkDirty() => DatabaseHelper.MarkDirty(Player.Uid);

    #endregion

    #region Changes

    private void AddChange(LFPJEHMINAN change) => _changes.Add(change);

    private void AddResourceChange(uint resourceId, int delta, int total, bool isWeekly = false)
    {
        AddChange(new LFPJEHMINAN
        {
            HIOIMJHBDBH = new JEJPIDFOFNA { GMPGDEINODK = resourceId, HFNNNGHBHGG = delta, DCPDNBALDOA = total },
            NFMKOFNEKLA = isWeekly ? WeeklyChangeSource : default
        });
    }

    /// <summary>
    ///     Asks the client for its map once everything has settled (LFPJEHMINAN.OCIMOABNKLM, answered with HICHPBJNNGL). An
    ///     operation's own snapshot can predate the redistribution of resources the operation causes.
    /// </summary>
    private void RequestState() => AddChange(new LFPJEHMINAN { OCIMOABNKLM = true });

    /// <summary>Sends the collected changes, and the settlement if the galaxy was just finished.</summary>
    public async ValueTask FlushAsync()
    {
        if (_changes.Count > 0)
        {
            var changes = _changes.ToArray();
            _changes.Clear();
            await Player.SendPacket(new PacketStarRoadsChangeScNotify(changes));
        }

        if (_settlement is { } settlement)
        {
            _settlement = null;
            await Player.SendPacket(new PacketStarRoadsSettleScNotify(settlement));
        }

        await UpdateActivityQuests();
    }

    #endregion
}
