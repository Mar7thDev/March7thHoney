using March7thHoney.Database.ClockPark;
using March7thHoney.Enums.Activity;
using March7thHoney.Enums.Mission;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.ClockPark;

public sealed partial class ClockParkManager
{
    public ClockParkGetInfoScRsp GetInfo()
    {
        var data = Data.Progress;
        var result = new ClockParkGetInfoScRsp
        {
            Progress = Progress(data),
            CDGICHDIIHH = data.Run?.Script ?? 0,
            LNKAKGOCAOF = data.HighestScore
        };
        foreach (var (id, script) in Config.Scripts.OrderBy(pair => pair.Key))
        {
            if (!data.Chapters.ContainsKey(id) && (!IsOpen || !IsUnlocked(script))) continue;
            var row = new DEGFFGKMFJJ { ScriptId = id };
            if (data.Chapters.TryGetValue(id, out var chapters)) row.CFJOGMJIHOE.AddRange(chapters);
            result.DCGDHFJLHCN.Add(row);
        }
        return result;
    }

    public ClockParkGetOngoingScriptInfoScRsp GetOngoing()
    {
        if (Data.Progress.Run is not { } run)
            return new ClockParkGetOngoingScriptInfoScRsp { Retcode = (uint)Retcode.RetClockParkNoOngoingScript };
        if (!Config.Chapters.TryGetValue(run.Chapter, out var chapter) || run.Attributes.Length != 3)
            return new ClockParkGetOngoingScriptInfoScRsp { Retcode = (uint)Retcode.RetClockParkConfigError };

        // SyncOnGoing reads the wait variant before switching UI states. A reconnect must receive
        // the original dice and the same transaction, including a partially consumed slot machine.
        var wait = new MDDIKNGBPPL { JGPHDBDHKKO = run.Round };
        switch (run.Phase)
        {
            case ClockParkPhaseEnum.SelectChapter: wait.ALFNNIIMBLM = true; break;
            case ClockParkPhaseEnum.Story: wait.ICPMABKBLCD = new CNOAGGFCDAL(); break;
            case ClockParkPhaseEnum.Dice:
            case ClockParkPhaseEnum.Branch:
                wait.FDNLIPKGBLM = new PEGDBKDLJDJ { CENIOBBIJMF = DiceProto(run) };
                break;
            case ClockParkPhaseEnum.Check:
                wait.BELJJJLLCBK = new FOFGKMONJHJ { OEKKAJJEGAK = run.Passed };
                break;
            case ClockParkPhaseEnum.Movie:
                wait.BPMEBJHDOFC = new KOCBHDOKFNF { CENIOBBIJMF = DiceProto(run) };
                break;
            case ClockParkPhaseEnum.Shooting:
                wait.DLNGPBMGMKM = new FFDLJDAGEML { CENIOBBIJMF = DiceProto(run) };
                break;
            case ClockParkPhaseEnum.Lottery:
                wait.HGHBDACDJKP = new IEFICANECDH
                {
                    CENIOBBIJMF = DiceProto(run), GachaRandom = run.LotteryToken,
                    NDNHCFBFPMH = Config.LotteryLimit - Math.Min(Config.LotteryLimit, run.LotteryUses)
                };
                break;
            default:
                return new ClockParkGetOngoingScriptInfoScRsp { Retcode = (uint)Retcode.RetClockParkConfigError };
        }

        var progress = new ClockParkGetOngoingScriptInfoScRsp
        {
            IMJFLCKFJGF = run.Transaction,
            ScriptId = run.Script,
            DCAHJELNJNP = run.Chapter,
            FKNBOIIMFLD = { run.Path },
            JIPPMKBDJJC = (uint)(run.CompletedRounds + (run.Phase == ClockParkPhaseEnum.Dice ? 1 : 0)),
            INDJEOAJJEN = chapter.Check,
            NGBJMEHDKHN = run.Score,
            HGDLJDAFHLI = wait,
            JOFJEIFLGBP = new LOBFOKCKPKB
            {
                AKKLILNJCPL = run.Attributes[0], PNOIJPDMCPG = run.Attributes[1], JEKOHIHJFMK = run.Attributes[2]
            },
            HABJHGPFGEB = Buffs(run)
        };
        return progress;
    }

    private static IIMHLPBEDDH DiceProto(ClockParkRun run)
    {
        var hand = new IIMHLPBEDDH();
        hand.KCNEKEGGAGG.AddRange(run.Dice);
        foreach (var id in run.Cards) hand.LONFKFCFDND.Add(new NIJHCCNMEGA { CardId = id });
        return hand;
    }

    private static ClockParkBuffList Buffs(ClockParkRun run)
    {
        var buffs = new ClockParkBuffList();
        foreach (var id in run.Buffs)
            buffs.BuffList.Add(new FAMLGHGHIOD { BuffId = id, UniqueId = ((ulong)run.Chapter << 32) | id,
                NOJLMNMPKDP = 1 });
        return buffs;
    }

    // All ClockParkBuff rows in the export are automatic gain modifiers. A manually requested buff
    // would require a different type and its authored cost, neither of which the current tables contain.
    public ClockParkUseBuffScRsp UseBuff(ClockParkUseBuffCsReq req)
    {
        var run = Data.Progress.Run;
        var result = run == null ? Retcode.RetClockParkNoOngoingScript :
            run.Script != req.CNHLAAHDPGA || run.Round != req.JGPHDBDHKKO
                ? Retcode.RetClockParkMismatchStatus : Retcode.RetClockParkNoBuff;
        return new ClockParkUseBuffScRsp
        {
            Retcode = (uint)result, CNHLAAHDPGA = req.CNHLAAHDPGA, JGPHDBDHKKO = req.JGPHDBDHKKO,
            HABJHGPFGEB = run == null ? new ClockParkBuffList() : Buffs(run)
        };
    }

    public int ObjectiveProgress(MissionFinishTypeEnum type, int param1, int param2, int param3,
        List<int>? targets, int required)
    {
        var data = Data.Progress;
        var passed = type switch
        {
            MissionFinishTypeEnum.ClockParkProgress => Progress(data) >= param1 && param1 > 0,
            MissionFinishTypeEnum.ClockParkReachEndingNum => data.Endings.Count >= param1,
            MissionFinishTypeEnum.ClockParkReachSpecificEnding => data.Endings.Contains((uint)param2) &&
                data.Chapters.GetValueOrDefault((uint)param1)?.Contains((uint)param2) == true,
            MissionFinishTypeEnum.ClockParkReachAttribute => data.BestBalancedAttribute >=
                Math.Max(param1, Math.Max(param2, param3)),
            MissionFinishTypeEnum.ClockParkReachEndlessScore => data.HighestScore >= param1 && param1 > 0,
            MissionFinishTypeEnum.ClockParkEnterChapterList => targets != null &&
                data.Chapters.Values.SelectMany(ids => ids).Any(id => targets.Contains((int)id)),
            MissionFinishTypeEnum.ClockParkGetSameDice => param2 == 6 && param1 > 0 && data.MostSixes >= param1,
            MissionFinishTypeEnum.ClockParkPassCheckpointExactly => data.ExactCheck,
            _ => false
        };
        if (type == MissionFinishTypeEnum.ClockParkReachEndingNum && param1 == 0)
            return Math.Min(required, data.Endings.Count);
        return passed ? required : 0;
    }

    internal async ValueTask NotifyObjectives(ClockParkProgress before)
    {
        if (Player.MissionManager is not { } missions || Player.QuestManager is not { } quests) return;
        var current = Data.Progress;
        if (ReferenceEquals(before, current)) return;
        var events = new List<MissionFinishTypeEnum>();
        if (before.Endings.Count != current.Endings.Count)
        {
            events.Add(MissionFinishTypeEnum.ClockParkProgress);
            events.Add(MissionFinishTypeEnum.ClockParkReachEndingNum);
            events.Add(MissionFinishTypeEnum.ClockParkReachSpecificEnding);
        }
        if (before.Chapters.Values.Sum(ids => ids.Count) != current.Chapters.Values.Sum(ids => ids.Count))
            events.Add(MissionFinishTypeEnum.ClockParkEnterChapterList);
        if (before.HighestScore != current.HighestScore) events.Add(MissionFinishTypeEnum.ClockParkReachEndlessScore);
        if (before.ExactCheck != current.ExactCheck) events.Add(MissionFinishTypeEnum.ClockParkPassCheckpointExactly);
        if (before.MostSixes != current.MostSixes) events.Add(MissionFinishTypeEnum.ClockParkGetSameDice);
        if (before.BestBalancedAttribute != current.BestBalancedAttribute)
            events.Add(MissionFinishTypeEnum.ClockParkReachAttribute);
        foreach (var finish in events) await missions.HandleFinishType(finish, pushQuest: false);
        if (events.Count > 0) await quests.SyncQuest();
    }
}
