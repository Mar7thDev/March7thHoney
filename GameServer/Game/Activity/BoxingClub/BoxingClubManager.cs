using March7thHoney.Data;
using March7thHoney.Database;
using March7thHoney.Database.BoxingClub;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Activity.BoxingClub;

public sealed partial class BoxingClubManager(PlayerInstance player) : BasePlayerComponent(player)
{
    private readonly Lazy<PlayerBoxingClubData> _data = new(() => player.InitializeDatabase<PlayerBoxingClubData>());
    private PlayerBoxingClubData Data => _data.Value;
    private readonly Lock _gate = new();
    // The run of the latest battle. QuitBattle drops the battle without a result, so only Player.BattleInstance tells
    // whether a fight is still open.
    private BoxingClubRun? _fighting;

    private static BoxingClubChallenge? Challenge(uint id) =>
        BoxingClubRules.Challenges.FirstOrDefault(row => row.Id == id);

    private bool Unlocked(BoxingClubChallenge row)
    {
        if (Player.Data.Level < 21 || !BoxingClubRules.Scheduled(Player, row.Module) ||
            Player.MissionManager is not { } missions) return false;
        bool Finished(int id) => missions.GetMainMissionStatus(id) == MissionPhaseEnum.Finish;
        // Both permanent panels have the same chapter gate. The tabs inside the club
        // also check their own mission lists and the exhibition's invitation quest.
        if (!Finished(1011001) || !Finished(2010720) ||
            (row.Exhibition ? !Finished(1011503) || !Finished(8015202) : !Finished(2010701) || !Finished(2010708)))
            return false;
        return row.Previous == 0 || Data.Challenges.GetValueOrDefault(row.Previous)?.FirstClearTaken == true;
    }

    public List<CIEEKOEECHB> Query()
    {
        lock (_gate)
            return BoxingClubRules.Challenges.Where(row => BoxingClubRules.Scheduled(Player, row.Module))
                .Select(row => Snapshot(row, Data.Challenges.GetValueOrDefault(row.Id))).ToList();
    }

    internal int BestRounds(int challenge)
    {
        // A generic mission sweep must not create a Fight Club save on every account.
        var data = _data.IsValueCreated ? Data : DatabaseHelper.Instance?.GetInstance<PlayerBoxingClubData>(Player.Uid);
        lock (_gate)
            return data?.Challenges.GetValueOrDefault(challenge) is { FirstClearTaken: true } record
                ? record.BestRounds : 0;
    }

    private static bool Valid(BoxingClubChallenge row, BoxingClubRun run)
    {
        if (run.StageGroup != row.Group || run.StageIndex < 0 || run.StageIndex >= row.Rounds.Length ||
            run.Rounds < run.StageIndex || run.Rounds > run.StageIndex * BoxingClubRules.RoundLimit ||
            run.Team.Count > GameConstants.MAX_LINEUP_AVATAR_COUNT ||
            run.Team.Any(id => id <= 0) || run.Team.Distinct().Count() != run.Team.Count ||
            run.TrialIds.Any(id => !run.Team.Contains(id) || !row.Trials.Contains(id))) return false;
        if (!row.Exhibition) return run.Resonance == 0 && run.OptionalBuffs.Count == 0 && run.Team.Count != 0;
        if (run.Resonance != row.CoreBuff || run.OptionalBuffs.Count > run.StageIndex ||
            run.OptionalBuffs.Count < run.StageIndex - 1 || run.StageIndex > 0 && run.Team.Count == 0) return false;
        for (var i = 0; i < run.OptionalBuffs.Count; i++)
            if (row.Rounds[i + 1].Options?.Contains(run.OptionalBuffs[i]) != true) return false;
        return true;
    }

    private static CIEEKOEECHB Snapshot(BoxingClubChallenge row, BoxingClubRecord? record)
    {
        var snapshot = new CIEEKOEECHB { ChallengeId = (uint)row.Id };
        if (record == null) return snapshot;
        snapshot.MLOGJKEOCPP = record.FirstClearTaken;
        snapshot.LFFBKJBJJDD = (uint)Math.Max(0, record.BestRounds);
        if (record.Current is not { } run || !Valid(row, run)) return snapshot;

        // BoxingClubBattleRecord.UpdateDataByNetPacket indexes EventIDList with #12 directly.
        // Its selected buff list starts with the core (#7), followed by the choices in #11.
        snapshot.IFHHFBIJOFC = (uint)run.StageGroup;
        snapshot.StageIndex = (uint)run.StageIndex;
        snapshot.EAFICCLCLLA = (uint)run.Rounds;
        snapshot.HODLKBMKMCF = (uint)run.Resonance;
        snapshot.EJEFDFEFOMH.AddRange(run.OptionalBuffs.Select(id => (uint)id));
        foreach (var id in run.Team)
            snapshot.OOJOMKDMBBM.Add(new FLLJIHLMKDI
            {
                AvatarId = (uint)id, AvatarType = run.TrialIds.Contains(id)
                    ? AvatarType.AvatarTrialType : AvatarType.AvatarFormalType
            });
        return snapshot;
    }

    private (Retcode, CIEEKOEECHB?) Change(uint id, Func<BoxingClubChallenge, BoxingClubRecord, Retcode> action)
    {
        lock (_gate)
        {
            if (Player.BattleInstance != null) return (Retcode.RetInBattleNow, null);
            if (Challenge(id) is not { } row || !Unlocked(row)) return (Retcode.RetBoxingClubChallengeNotOpen, null);
            var record = Data.Challenges.GetValueOrDefault(row.Id) ?? new BoxingClubRecord();
            var code = action(row, record);
            if (code != Retcode.RetSucc) return (code, null);
            Data.Challenges = new Dictionary<int, BoxingClubRecord>(Data.Challenges) { [row.Id] = record };
            DatabaseHelper.MarkDirty(Player.Uid);
            return (Retcode.RetSucc, Snapshot(row, record));
        }
    }

    public (Retcode, CIEEKOEECHB?) ChooseCore(ChooseBoxingClubResonanceCsReq request) =>
        Change(request.ChallengeId, (row, record) =>
        {
            if (!row.Exhibition || request.HODLKBMKMCF != row.CoreBuff ||
                !GameData.MazeBuffData.ContainsKey(row.CoreBuff * 10 + 1)) return Retcode.RetReqParaInvalid;
            if (record.Current is { } current && Valid(row, current))
                return current.StageIndex == 0 && !current.RosterLocked ? Retcode.RetSucc : Retcode.RetReqParaInvalid;
            record.Current = new BoxingClubRun { StageGroup = row.Group, Resonance = row.CoreBuff };
            return Retcode.RetSucc;
        });

    public (Retcode, CIEEKOEECHB?) Match(MatchBoxingClubOpponentCsReq request) =>
        Change(request.ChallengeId, (row, record) =>
        {
            if (row.Exhibition || record.Current is { } current && Valid(row, current))
                return Retcode.RetReqParaInvalid;
            if (request.AvatarList.Count > 0 && !request.AvatarList.SequenceEqual(
                request.OOJOMKDMBBM.Select(slot => slot.AvatarId))) return Retcode.RetReqParaInvalid;
            var run = new BoxingClubRun { StageGroup = row.Group };
            var code = SetTeam(row, run, request.OOJOMKDMBBM);
            if (code == Retcode.RetSucc) record.Current = run;
            return code;
        });

    public (Retcode, CIEEKOEECHB?) SetExhibitionTeam(SetBoxingClubResonanceCsReq request) =>
        Change(request.ChallengeId, (row, record) =>
        {
            if (!row.Exhibition || record.Current is not { StageIndex: 0, RosterLocked: false } run || !Valid(row, run))
                return Retcode.RetReqParaInvalid;
            return SetTeam(row, run, request.OOJOMKDMBBM);
        });

    public (Retcode, CIEEKOEECHB?) ChooseBuff(ChooseBoxingClubStageOptionalBuffCsReq request) =>
        Change(request.ChallengeId, (row, record) =>
        {
            if (!row.Exhibition || record.Current is not { StageIndex: > 0 } run || !Valid(row, run) ||
                run.OptionalBuffs.Count != run.StageIndex - 1 || request.MFKAOHKPIPE > int.MaxValue)
                return Retcode.RetReqParaInvalid;
            var selected = (int)request.MFKAOHKPIPE;
            if (row.Rounds[run.StageIndex].Options?.Contains(selected) != true ||
                !GameData.MazeBuffData.ContainsKey(selected * 10 + 1)) return Retcode.RetReqParaInvalid;
            run.OptionalBuffs = [.. run.OptionalBuffs, selected];
            return Retcode.RetSucc;
        });

    public (Retcode, CIEEKOEECHB?) GiveUp(uint challenge) => Change(challenge, (_, record) =>
    {
        if (record.Current == null) return Retcode.RetReqParaInvalid;
        record.Current = null;
        return Retcode.RetSucc;
    });
}
