using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.StarRoads;

/// <summary>
///     Cosmos in a Box (匣中银河, client namespace RPG.Client.StarRoads, activity 50171). Follows the stand-in service
///     the client itself carries (MNGNNADMFHA in the 4.8.51 dump): it lays out a galaxy, numbers new facilities and
///     echoes operations. The client computes its own state and uploads it with each operation (JBMJPJEKNGN).
/// </summary>
/// <remarks>
///     Not implemented, as in the stand-in: costs, unlock checks, quests, research and saving. Funds are the fixed
///     amount the stand-in gives, and entering a galaxy always starts it over.
/// </remarks>
public class StarRoadsManager(PlayerInstance player) : BasePlayerComponent(player)
{
    // StarRoadResource ids. The stand-in reads both from static fields, so that its counter is the week (105) and not
    // the day (104) is an assumption.
    private const uint CoinResourceId = 101;
    private const uint RoundResourceId = 105;

    private const int StandInCoins = 1_000_000;
    private const uint FirstFacilityId = 1_000_000;

    private uint _nextFacilityId = FirstFacilityId;
    private int _round;

    /// <summary>The state a galaxy opens with, or null for an unknown galaxy.</summary>
    public EMHDIPGDLIK? EnterGalaxy(uint galaxyId)
    {
        var galaxy = GameData.StarRoadsConfig.GetGalaxy(galaxyId);
        if (galaxy == null) return null;

        _nextFacilityId = FirstFacilityId;
        _round = 0;
        var state = new KECBBHAAKPE { KMLMHJHDMCN = galaxyId };
        foreach (var body in galaxy.Instances) AddBody(state, body);

        return new EMHDIPGDLIK
        {
            KMLMHJHDMCN = galaxyId,
            JBMJPJEKNGN = state,
            NFAMEGGAJNJ = new IKCDLMLNPCO(),
            CIEGPGPKKMK = new GOHGNKJKELN(),
            LAKAKKBEEPC =
            {
                new MNMCKOLBNGJ { GMPGDEINODK = CoinResourceId, FOJDEJPDKEJ = StandInCoins },
                new MNMCKOLBNGJ { GMPGDEINODK = RoundResourceId, FOJDEJPDKEJ = _round }
            }
        };
    }

    private static void AddBody(KECBBHAAKPE state, StarRoadsInstanceConfig body)
    {
        var position = new LAFIJDKDDON { GAOAMKBNDPN = body.X, EBJKJAGJGPK = body.Y };
        switch (body.Function)
        {
            case StarRoadsFunction.Satellite:
                state.FAJOJDFNGIB.Add(new GACPIDOGGLB
                {
                    LOBPHAPPNNP = body.Id, EGLCHOIEGII = body.Id, NKLDHONMBMP = body.StarType,
                    PECPBEOHOJC = position, CJEDDGANILI = ToBase(body)
                });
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
                    PECPBEOHOJC = position, CJEDDGANILI = ToBase(body)
                });
                break;
        }
    }

    private static HODLNFBHGCM ToBase(StarRoadsInstanceConfig body) =>
        new() { AAGKEBFHLMC = body.Level, GCIDABGHIHN = body.BaseId };

    /// <summary>Builds a facility (action 1, which gets a new id) or confirms an operation on an existing one.</summary>
    public GACPIDOGGLB OperateFacility(EGBMDHNPKFC request)
    {
        if (request.NCKLLHBKJCE != BABBPHKLEAF.Akjabinegdj) return new GACPIDOGGLB { LOBPHAPPNNP = request.LOBPHAPPNNP };

        var facility = new GACPIDOGGLB
        {
            LOBPHAPPNNP = _nextFacilityId++,
            NKLDHONMBMP = request.NKLDHONMBMP,
            PECPBEOHOJC = request.PECPBEOHOJC?.Clone()
        };
        if (request.PGOOCHNOKBH is { DJBFBNGBGAK: > 0 } extra)
            facility.FBPMGFINPCA = new NFKFDKEMJKN { FOOFEAKNBGA = new AEIFOOLEJFM { DJBFBNGBGAK = extra.DJBFBNGBGAK } };
        return facility;
    }

    /// <summary>The slots of the planet an operation names, taken from the state the client uploaded with it.</summary>
    public static NBAKFPNDKFK? GetPlanetSlots(EOGDFDDOMFB request) =>
        request.JBMJPJEKNGN?.OHJNMOFKFDN.FirstOrDefault(planet => planet.LOBPHAPPNNP == request.LOBPHAPPNNP)
            ?.PGDMPAIIIFJ?.KDMPDCEPELF?.Clone();

    /// <summary>Ends the round and returns the change the client is notified of.</summary>
    public LFPJEHMINAN AdvanceRound()
    {
        _round++;
        return new LFPJEHMINAN
        {
            HIOIMJHBDBH = new JEJPIDFOFNA { GMPGDEINODK = RoundResourceId, HFNNNGHBHGG = 1, DCPDNBALDOA = _round }
        };
    }
}
