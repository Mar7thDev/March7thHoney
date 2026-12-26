using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Generated;
using March7thHoney.Database.TarotBook;
using Microsoft.Data.Sqlite;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;

internal static class TarotBookRegression
{
    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        int[] commands = [CmdIds.TarotBookGetDataCsReq, CmdIds.TarotBookOpenPackCsReq,
            CmdIds.TarotBookMultiOpenPackAndUnlockStoryCsReq, CmdIds.TarotBookUnlockStoryCsReq,
            CmdIds.TarotBookFinishStoryCsReq, CmdIds.TarotBookUnlockInteractionCsReq, CmdIds.TarotBookFinishInteractionCsReq];
        var registered = commands.All(id => HandlerManager.GetHandler(id) != null);
        check("Tarot Book routes all client requests", registered);
        if (!registered) return;

        var saved = GameData.TarotBookConfig;
        Directory.CreateDirectory(Path.Combine(scratch, "Custom"));
        File.Copy(Path.Combine(repository, "Config/Custom/TarotBook.json"), Path.Combine(scratch, "Custom/TarotBook.json"), true);
        GameData.TarotBookConfig = ResourceManager.LoadCustomFile<TarotBookConfig>("TarotBook", "TarotBook")
            ?? throw new InvalidDataException("Missing TarotBook.json");
        var player = new PlayerInstance(60811);
        await player.InitializeAsync();
        var connection = new ProbeConnection(peer) { Player = player };
        player.Connection = connection;
        var missions = player.MissionManager ?? throw new InvalidOperationException("Missing mission manager");
        missions.Data.EnableMissionOverride = true;
        async Task<T> Send<T>(int cmd, IMessage request, int response, MessageParser<T> parser) where T : IMessage<T>
        {
            var handler = HandlerManager.GetHandler(cmd) ?? throw new InvalidOperationException($"Missing {cmd}");
            var frames = await capture(() => handler.OnHandle(connection, [], request.ToByteArray()));
            return parser.ParseFrom(frames.Single(f => f.Id == response).Body);
        }
        Task<TarotBookGetDataScRsp> Query() => Send(CmdIds.TarotBookGetDataCsReq, new TarotBookGetDataCsReq(),
            CmdIds.TarotBookGetDataScRsp, TarotBookGetDataScRsp.Parser);
        Task<TarotBookOpenPackScRsp> Open() => Send(CmdIds.TarotBookOpenPackCsReq, new TarotBookOpenPackCsReq(),
            CmdIds.TarotBookOpenPackScRsp, TarotBookOpenPackScRsp.Parser);
        Task<TarotBookUnlockStoryScRsp> Unlock(params uint[] ids) =>
            Send(CmdIds.TarotBookUnlockStoryCsReq, new TarotBookUnlockStoryCsReq { OCFCIANNKKI = { ids } },
                CmdIds.TarotBookUnlockStoryScRsp, TarotBookUnlockStoryScRsp.Parser);
        Task<TarotBookFinishStoryScRsp> Read(uint id) =>
            Send(CmdIds.TarotBookFinishStoryCsReq, new TarotBookFinishStoryCsReq { LNAHJENGELA = id },
                CmdIds.TarotBookFinishStoryScRsp, TarotBookFinishStoryScRsp.Parser);
        Task<TarotBookFinishInteractionScRsp> FinishInteraction(uint id) =>
            Send(CmdIds.TarotBookFinishInteractionCsReq, new TarotBookFinishInteractionCsReq { INJAGFDOFEJ = id },
                CmdIds.TarotBookFinishInteractionScRsp, TarotBookFinishInteractionScRsp.Parser);

        bool Doing(int id) => missions.GetSubMissionStatus(id) == MissionPhaseEnum.Accept;
        try
        {
            check("Tarot packs are gated by story progression", (await Query()).EnergyInfo == 0 && (await Open()).Retcode != 0);
            missions.Data.SetMainMissionStatus(1040110, MissionPhaseEnum.Accept);
            missions.Data.SetSubMissionStatus(104011013, MissionPhaseEnum.Accept);
            var initial = await Query();
            check("the tutorial offers its first pack and empty collections",
                initial is { EnergyInfo: 1, HBLKMBHGLNO: 3011, LOCEBOCJGEC: 0, Interaction: not null, BBEMIGELGJC: not null } &&
                initial.IJOJMJOMELA.Count == 0 && initial.IMNNLHCAKML.Count == 0);
            check("no reading or claiming before opening", (await Read(1001)).Retcode != 0 &&
                (await Unlock(1001)).Retcode != 0 && Doing(104011013));
            var opened = await Open();
            check("opening one pack advances to unlocking and publishes just the card and clue deltas",
                opened.Retcode == 0 && opened.NLAANGNGAIA[9910] == 1 && opened.KMNLFHLINFB.Count == 3 &&
                opened.LOCEBOCJGEC == 3011 && Doing(104011014));
            check("duplicate and mixed card batches consume nothing",
                (await Unlock(1001, 1001)).Retcode != 0 && (await Unlock(1001, 101)).Retcode != 0 &&
                (await Query()).IJOJMJOMELA[9910] == 1 && Doing(104011014));
            var unlocked = await Unlock(1001);
            check("unlock consumes the card and clues and starts reading",
                unlocked.Retcode == 0 && unlocked.BHFHFONGHML.SequenceEqual(new uint[] { 1001 }) &&
                unlocked.CLLIKPONHOC.Id == 10 && unlocked.IJOJMJOMELA.Count == 0 && unlocked.IMNNLHCAKML.Count == 0 &&
                Doing(104011015) && (await Unlock(1001)).Retcode == (uint)Retcode.RetTarotBookStoryAlreadyUnlock);
            var read = await Read(1001);
            check("reading the story starts the next talk and does not double count a replay",
                read.Retcode == 0 && read.BBEMIGELGJC.ILKLAJBGKKI.Single(s => s.Id == 1001).HasPassed &&
                Doing(104011016) && (await Read(1001)).Retcode == (uint)Retcode.RetTarotBookStoryAlreadyFinish);
            check("an unknown interaction cannot be completed", (await FinishInteraction(uint.MaxValue)).Retcode != 0);
            var interactions = await Send(CmdIds.TarotBookUnlockInteractionCsReq,
                new TarotBookUnlockInteractionCsReq { FEEGJLAMKLJ = { 1u } },
                CmdIds.TarotBookUnlockInteractionScRsp, TarotBookUnlockInteractionScRsp.Parser);
            check("tutorial interaction unlock and finish are distinct",
                interactions.CLNOMEFFHKG.Contains(1u) && (await Query()).Interaction.FPPJGGJCJIH.Contains(1u) &&
                (await FinishInteraction(1)).Retcode == 0 && (await Query()).Interaction.HKFDNIFACFH.Contains(1u) &&
                (await FinishInteraction(1)).Retcode == (uint)Retcode.RetTarotBookInteractionAlreadyFinish);
            missions.Data.EnableMissionOverride = false;
            var all = await Send(CmdIds.TarotBookMultiOpenPackAndUnlockStoryCsReq,
                new TarotBookMultiOpenPackAndUnlockStoryCsReq(), CmdIds.TarotBookMultiOpenPackAndUnlockStoryScRsp,
                TarotBookMultiOpenPackAndUnlockStoryScRsp.Parser);
            check("bulk opening preserves read history, unlocks every remaining story and exhausts the book",
                all.Retcode == 0 && all.LNOAAOAFJJE.Distinct().Count() == 64 && !all.LNOAAOAFJJE.Contains(1001u) &&
                all.BBEMIGELGJC.ILKLAJBGKKI.Count == 65 && all.BBEMIGELGJC.ILKLAJBGKKI.Count(x => x.HasPassed) == 1 &&
                all.EnergyInfo == 0 && all.IJOJMJOMELA.Count == 0 && (await Open()).Retcode != 0);
            DatabaseHelper.Instance!.SaveDatabase();
            await using var db = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}");
            await db.OpenAsync();
            var stored = EntityStores.Map[typeof(PlayerTarotBookData)].LoadAll(db).OfType<PlayerTarotBookData>()
                .Single(row => row.Uid == player.Uid).Book;
            check("saved Tarot Book preserves unlocks, read states and interaction history",
                stored.Opened.Length == 13 && stored.Unlocked.Length == 65 && stored.Read.SequenceEqual(new uint[] { 1001 }) &&
                stored.FinishedInteractions.Contains(1u));
        }
        finally
        {
            GameData.TarotBookConfig = saved;
            player.Connection = null;
        }
    }
}
