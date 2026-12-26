using March7thHoney.Database.SpaceZoo;
using March7thHoney.GameServer.Game.Activity.SpaceZoo;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.SpaceZoo;

/// <summary>4.8.51 SpaceZooData.SyncSpaceZooData and SpaceZooCatData.SyncSpaceZooData consume these fields.</summary>
public static class SpaceZooPackets
{
    private static DBLILHCLPPL Cat(Critter cat) => new()
    {
        UniqueId = cat.Id, DNNCAGJIOAP = cat.Template, BBMELNJBGAL = cat.Special,
        DLPCPDGEADG = { cat.Features }, ItemList = { cat.Options }, PKKAJKHKBMN = cat.PotentialSpecial != 0
    };

    private static IEnumerable<GFFFJCEHBEB> Nodes(SpaceZooRecord state) =>
        state.Chances.Select(p => new GFFFJCEHBEB { BBMELNJBGAL = p.Key, HFLPDCJDIAC = p.Value });

    public static BasePacket Data(SpaceZooRecord state) => BasePacket.Create(CmdIds.SpaceZooDataScRsp,
        new SpaceZooDataScRsp
        {
            NFIGGHNNJAP = { state.Cats.Select(Cat) }, JGCNAGNOFBP = { state.Specials },
            JAPFGEAIACA = { Nodes(state) }, MDFEBNNOKLG = { state.Cattery }, ENGEBGICPPB = { state.Features }
        });

    public static BasePacket Added(IEnumerable<Critter> cats) => BasePacket.Create(CmdIds.SpaceZooCatUpdateNotify,
        new SpaceZooCatUpdateNotify { FHHCNGAGFCJ = true, HMAIHHCBFKP = { cats.Select(Cat) } });

    public static BasePacket Born(Retcode rc, Critter? cat, SpaceZooRecord state) =>
        BasePacket.Create(CmdIds.SpaceZooBornScRsp, new SpaceZooBornScRsp
        {
            Retcode = (uint)rc, DLMJNMIPDCO = cat == null ? null : Cat(cat), JKMIFNJEBJO = { Nodes(state) }
        });

    public static BasePacket Mutated(Retcode rc, Critter? cat, SpaceZooRecord state) =>
        BasePacket.Create(CmdIds.SpaceZooMutateScRsp, new SpaceZooMutateScRsp
        {
            Retcode = (uint)rc, KIIPGCDJPBO = cat == null ? null : Cat(cat), JKMIFNJEBJO = { Nodes(state) }
        });

    // SpaceZooData.TotalEXP reads the virtual material balance, not a field in SpaceZooDataScRsp.
    public static BasePacket Research(int points) => BasePacket.Create(CmdIds.PlayerSyncScNotify,
        new PlayerSyncScNotify { MaterialList = { new Material { Tid = SpaceZooManager.ResearchItem, Num = (uint)points } } });
}
