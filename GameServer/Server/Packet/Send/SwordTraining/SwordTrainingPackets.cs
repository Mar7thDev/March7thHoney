using March7thHoney.Data;
using March7thHoney.Database.Inventory;
using March7thHoney.Database.SwordTraining;
using March7thHoney.Kcp;
using March7thHoney.Proto;
using static March7thHoney.GameServer.Game.Activity.SwordTraining.SwordTrainingRules;

namespace March7thHoney.GameServer.Server.Packet.Send.SwordTraining;

public static class SwordTrainingPackets
{
    private static IEnumerable<uint> Ids(IEnumerable<int> values) => values.Select(i => (uint)i);

    private static GIHLNOIACIH UnlockInfo(SwordTrainingRecord data)
    {
        var info = new GIHLNOIACIH();
        foreach (var line in GameData.SwordTrainingConfig.Lines.Values.Where(x => x.Unlock > 0))
        {
            var complete = data.FinishedLines.Contains(line.Unlock - 100);
            info.KFOFAKDPGJC.Add(new FDANEJNFABF { Id = (uint)line.Unlock, Progress = complete ? 1u : 0u });
            if (complete) info.MNIIFCOOOML.Add((uint)line.Unlock);
        }
        return info;
    }

    public static GetSwordTrainingDataScRsp Query(SwordTrainingRecord data)
    {
        var rsp = new GetSwordTrainingDataScRsp
        {
            PABJCCKBGEB = (uint)data.MaxDay,
            BBEKBJPHEJK = UnlockInfo(data),
            GPGIMFMGGKG = data.Viewed,
            AJGOEJHKOKE = Game(data.Run)
        };
        rsp.JBJNHJNMPAP.AddRange(Ids(data.FinishedStories));
        rsp.IEPANMCFKJL.AddRange(Ids(data.FinishedLines));
        rsp.CICCAIENFGA.AddRange(Ids(data.Resumable.Keys));
        return rsp;
    }

    public static BasePacket Unlock(SwordTrainingRecord data)
    {
        var info = UnlockInfo(data);
        var notify = new SwordTrainingUnlockSyncScNotify();
        notify.KFOFAKDPGJC.AddRange(info.KFOFAKDPGJC);
        notify.MNIIFCOOOML.AddRange(info.MNIIFCOOOML);
        return BasePacket.Create(CmdIds.SwordTrainingUnlockSyncScNotify, notify);
    }

    private static LBBNBAEKGCJ TurnInfo(SwordRun run)
    {
        var turn = Turn(run);
        var info = new LBBNBAEKGCJ { AFPHLNMGPHK = (uint)TurnId(run) };
        if (turn.Exam != 0)
            info.FKPDOHGKJJK = new KLNGFBHIADA { DGONPFLCOMO = (uint)turn.Exam };
        else
        {
            var action = new IEALCLFLDMP { CurPhase = (SwordTrainingDailyPhaseType)Math.Min(run.Phase, 4) };
            action.JAJNHOKCAHH.AddRange(Ids(run.Plan));
            foreach (var ability in run.Offered)
                action.COOMKNFDNLH.Add(new GOCNLGIDBLM { AMNDNDNPLCA = (uint)ability, JALHKMEOOPN = (uint)ability });
            info.NMIJKPKNPLE = action;
        }
        return info;
    }

    // SwordTrainingGameInstance._InitStateByPendingAction selects the client state by the oneof tag.
    private static NPGJDCIBFDD Pending(SwordRun run)
    {
        var pending = new NPGJDCIBFDD();
        if (run.Story > 0)
            pending.KGPMPPHJHLD = new JADFEJKNOCO { LNAHJENGELA = (uint)run.Story };
        else if (run.ChoosingEnding) pending.OLHMHOOMGCK = new OKOJCBKENEJ();
        else if (run.ExamFinished) pending.MHLPJEDILFJ = new IKGLCLFLAKO();
        else if (Turn(run).Exam > 0) pending.DOCGLPKMHDM = new AKFBNFPFKJJ();
        else if (run.EventId > 0) pending.NCLBFAALLFJ = new GELEHDAJMED { DialogueId = (uint)run.EventId };
        else if (run.Phase > 0) pending.KNDKCOGGEKL = new PJKNNJGEEBJ();
        else pending.NGOCELLBHCF = new BLJHLKBNGEC();
        return pending;
    }

    private static IEnumerable<LBBGLAHFJKN> Status(SwordRun run) =>
        run.Status.Select((value, index) => new LBBGLAHFJKN { EGBFNFCEPHD = (EJCBOKGJFHE)(index + 1), Value = (uint)value });

    public static EINKHFKDCCD? Game(SwordRun? run)
    {
        if (run == null) return null;
        var info = new EINKHFKDCCD
        {
            IMGDMDDKHDL = (uint)run.Day,
            DOBHAEAGEDG = new HFKKEDPMKKF { GameStoryLineId = (uint)run.Line },
            GFAANLGDEOB = TurnInfo(run),
            FMIGOKIDKJL = Pending(run),
            HCEAHMKBFFK = new HCHNKKNDJCN { Mood = (uint)run.Mood, KPJHKDOMEMJ = (uint)run.MoodLimit },
            SkillInfo = new BCPMPHNADMN { GMANNHPPFPK = (uint)run.Trace, LMEDKDNNNKL = (uint)Rank(run) },
            CLKDEHDODBB = new HFMLKIIOGBP()
        };
        info.DOBHAEAGEDG.JBJNHJNMPAP.AddRange(Ids(run.Stories));
        info.HCEAHMKBFFK.StatusList.AddRange(Status(run));
        info.SkillInfo.PGBJIJPACCE.AddRange(Ids(run.Skills));
        foreach (var id in GameData.SwordTrainingConfig.Actions.Keys.Select(key => key / 10).Distinct())
            info.CLKDEHDODBB.BELEDENKGGI.Add(new GFFDDJHNJPN
                { QueuePosition = (uint)id, Level = id <= 4 ? (uint)run.Levels[id - 1] : 1u });
        return info;
    }

    private static BasePacket Sync(IEnumerable<LJGKNFCFLLB> changes, BHJOFLJGNKN source = BHJOFLJGNKN.Action)
    {
        var update = new SwordTrainingGameSyncChangeScNotify();
        foreach (var detail in changes) update.DGNGMJMPFGK.Add(new GIJKCHKMPJG { Detail = detail, Source = source });
        return BasePacket.Create(CmdIds.SwordTrainingGameSyncChangeScNotify, update);
    }

    public static BasePacket Change(SwordRun before, SwordRun run, int action)
    {
        var changes = new List<LJGKNFCFLLB>();
        for (var i = 0; i < run.Status.Length; i++)
        {
            if (before.Status[i] != run.Status[i])
                changes.Add(new LJGKNFCFLLB { DEIMCENJPKP = new BJKPJIBNPHC
                {
                    EGBFNFCEPHD = (EJCBOKGJFHE)(i + 1), HFNNNGHBHGG = (uint)before.Status[i],
                    DCPDNBALDOA = (uint)run.Status[i]
                } });
            if (before.Levels[i] != run.Levels[i])
                changes.Add(new LJGKNFCFLLB { HANCFMMMFNF = new GIJLACBOPEE
                {
                    QueuePosition = (uint)(i + 1), HJMEJNMAILK = (uint)before.Levels[i], Level = (uint)run.Levels[i]
                } });
        }
        if (before.Mood != run.Mood)
            changes.Add(new LJGKNFCFLLB { CIDOEGFPHEN = new FBKIJNOFIAH
                { HFNNNGHBHGG = (uint)before.Mood, DCPDNBALDOA = (uint)run.Mood } });
        if (run.EventId != 0)
            changes.Add(new LJGKNFCFLLB { FOGBMALOAOK = new DAEDLFEEGIB { DialogueId = (uint)run.EventId } });
        return Sync(changes, action > 0 ? BHJOFLJGNKN.Action : BHJOFLJGNKN.Nclbfaallfj);
    }

    private static LJGKNFCFLLB StoryChange(SwordRun run, bool repeat) => new()
    {
        GOLOGIHJOPF = new JADFEJKNOCO { LNAHJENGELA = (uint)run.Story, JBJIKKOCNLP = repeat }
    };

    public static BasePacket Story(SwordRun run, bool repeat) => Sync([StoryChange(run, repeat)]);
    public static BasePacket SelectEnding() => Sync([new LJGKNFCFLLB { GBNOIFNDPJB = new OKOJCBKENEJ() }]);
    public static BasePacket RankChanged(SwordRun run) => Sync([new LJGKNFCFLLB { MIFOJPGIFDD = (uint)Rank(run) }]);

    public static BasePacket TurnChanged(SwordRun run)
    {
        var changes = new List<LJGKNFCFLLB>();
        if (run.Story > 0) changes.Add(StoryChange(run, false));
        changes.Add(new LJGKNFCFLLB { LMAGJOOLKII = new MCECLBDBENF { IMGDMDDKHDL = (uint)run.Day, Turn = TurnInfo(run) } });
        return Sync(changes);
    }

    public static BasePacket DayResult(SwordRun run)
    {
        var settle = new SwordTrainingActionTurnSettleScNotify { GEAJILJKBIK = (uint)run.Mood };
        settle.BINKDPMJLFG.AddRange(Status(run));
        return BasePacket.Create(CmdIds.SwordTrainingActionTurnSettleScNotify, settle);
    }

    public static BasePacket Settle(SwordRun run, int ending, List<ItemData> items)
    {
        // The settlement module maps wire values 1, 2, 3 to success, give-up and battle loss respectively.
        var settle = new SwordTrainingGameSettleScNotify
        {
            GameStoryLineId = (uint)run.Line, Turn = (uint)run.Day, Reason = (IPPKHOFKMHM)(ending > 0 ? 1 : 2),
            CDBGPMABMGM = (uint)Power(run), LBNLIJBPKHI = (uint)ending, Reward = new ItemList()
        };
        settle.BHFHFONGHML.AddRange(Ids(run.Stories));
        if (run.EndingStory > 0) settle.BHFHFONGHML.Add((uint)run.EndingStory);
        settle.Reward.ItemList_.AddRange(items.Select(x => x.ToProto()));
        return BasePacket.Create(CmdIds.SwordTrainingGameSettleScNotify, settle);
    }
}
