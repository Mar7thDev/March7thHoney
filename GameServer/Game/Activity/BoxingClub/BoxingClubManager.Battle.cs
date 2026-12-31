using March7thHoney.Data;
using March7thHoney.Database;
using March7thHoney.Database.Avatar;
using March7thHoney.Database.BoxingClub;
using March7thHoney.Database.Inventory;
using March7thHoney.Database.Lineup;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Battle;
using March7thHoney.GameServer.Game.Lineup;
using March7thHoney.GameServer.Server.Packet.Send.BoxingClub;
using March7thHoney.GameServer.Server.Packet.Send.Player;
using March7thHoney.Proto;
using March7thHoney.Util;
using LineupInfo = March7thHoney.Database.Lineup.LineupInfo;

namespace March7thHoney.GameServer.Game.Activity.BoxingClub;

internal readonly record struct BoxingClubClear(int Challenge, int Rounds);

public sealed partial class BoxingClubManager
{
    private Retcode SetTeam(BoxingClubChallenge row, BoxingClubRun run, IReadOnlyList<AKLDICEFCIL> members)
    {
        if (members.Count == 0) return Retcode.RetChallengeLineupEmpty;
        if (members.Count > GameConstants.MAX_LINEUP_AVATAR_COUNT) return Retcode.RetReqParaInvalid;
        if (members.Any(member => member.AvatarType is not (AvatarType.AvatarTrialType or AvatarType.AvatarFormalType or AvatarType.AvatarUpgradeAvailableType)))
            return Retcode.RetChallengeLineupAvatarTypeInvalid;
        if (members.Any(member => member.AvatarId is 0 or > int.MaxValue) ||
            members.DistinctBy(member => member.AvatarId).Count() != members.Count) return Retcode.RetReqParaInvalid;
        var team = members.Select(member => (int)member.AvatarId).ToList();
        var trials = members.Where(member => member.AvatarType == AvatarType.AvatarTrialType)
            .Select(member => (int)member.AvatarId).ToList();
        var code = ResolveTeam(row, team, trials, out _);
        if (code != Retcode.RetSucc) return code;
        run.Team = team;
        run.TrialIds = trials;
        return Retcode.RetSucc;
    }

    private Retcode ResolveTeam(BoxingClubChallenge row, List<int> team, List<int> trials,
        out List<AvatarLineupData> roster)
    {
        roster = [];
        if (Player.AvatarManager is not { } avatars) return Retcode.RetFail;
        if (team.Count == 0) return Retcode.RetChallengeLineupEmpty;
        if (trials.Count > 0 && !BoxingClubRules.Scheduled(Player, row.TrialModule))
            return Retcode.RetChallengeLineupAvatarTypeInvalid;
        foreach (var id in team)
        {
            var trial = trials.Contains(id);
            BaseAvatarInfo? avatar;
            if (trial)
            {
                if (!row.Trials.Contains(id)) return Retcode.RetChallengeLineupAvatarTypeInvalid;
                avatar = ChallengeSupport.CreateTrial(id, Player.Data.WorldLevel);
            }
            else
            {
                avatar = avatars.GetFormalAvatar(id);
                if (avatar != null && id != avatar.AvatarId && id != avatar.BaseAvatarId)
                    return Retcode.RetAvatarNotExist;
            }
            if (avatar == null) return Retcode.RetAvatarNotExist;
            if (roster.Any(slot => slot.AvatarInfo.BaseAvatarId == avatar.BaseAvatarId))
                return Retcode.RetLineupAvatarAlreadyIn;
            roster.Add(new AvatarLineupData(avatar, trial ? AvatarType.AvatarTrialType : AvatarType.AvatarFormalType,
                trial ? null : avatar.AvatarId));
        }
        return Retcode.RetSucc;
    }

    public (Retcode Code, BattleInstance? Battle) Start(uint id)
    {
        lock (_gate)
        {
            if (Player.BattleInstance != null) return (Retcode.RetInBattleNow, null);
            if (Challenge(id) is not { } row || !Unlocked(row)) return (Retcode.RetBoxingClubChallengeNotOpen, null);
            if (Data.Challenges.GetValueOrDefault(row.Id)?.Current is not { } run || !Valid(row, run) ||
                row.Exhibition && run.OptionalBuffs.Count != run.StageIndex) return (Retcode.RetReqParaInvalid, null);

            var world = Player.Data.WorldLevel;
            var round = row.Rounds[run.StageIndex];
            if (world is < 0 or > 6 ||
                !GameData.PlaneEventData.TryGetValue(round.EventId * 10 + world, out var plane) ||
                plane.EventID != round.EventId || plane.WorldLevel != world ||
                !GameData.StageConfigData.TryGetValue(plane.StageID, out var stage) || stage.MonsterList.Count == 0)
                return (Retcode.RetStageConfigNotExist, null);
            var code = ResolveTeam(row, run.Team, run.TrialIds, out var roster);
            if (code != Retcode.RetSucc) return (code, null);
            List<int> buffs = [row.CoreBuff];
            if (row.Exhibition) buffs.AddRange(run.OptionalBuffs);
            else buffs.AddRange(row.Rounds.Take(run.StageIndex).Select(step => step.RewardBuff));
            if (buffs.Any(buff => !GameData.MazeBuffData.ContainsKey(buff * 10 + 1)))
                return (Retcode.RetStageConfigNotExist, null);

            var lineup = new LineupInfo
            {
                LineupType = (int)ExtraLineupType.LineupBoxingClub,
                LeaderAvatarId = roster[0].AvatarInfo.BaseAvatarId,
                AvatarData = Player.AvatarManager?.Data,
                BaseAvatars = roster.Select(slot => new LineupAvatarInfo
                {
                    BaseAvatarId = slot.AvatarInfo.BaseAvatarId,
                    SpecialAvatarId = slot.AvatarInfo is SpecialAvatarInfo trial ? trial.SpecialAvatarId : 0
                }).ToList()
            };
            var battle = new BattleInstance(Player, lineup, [stage])
            {
                WorldLevel = world,
                LeaderIndexOverride = 0,
                RoundLimit = BoxingClubRules.RoundLimit,
                ActivityLineupOverride = roster,
                ActivityResultValidator = request => ValidateResult(row, run, request)
            };
            foreach (var buff in buffs) battle.Buffs.Add(new MazeBuff(buff, 1, -1) { WaveFlag = -1 });
            Player.QuestManager?.OnBattleStart(battle);
            battle.OnBattleEnd += (_, request) => Settle(row, run, request);
            run.RosterLocked = true;
            _fighting = run;
            Player.BattleInstance = battle;
            DatabaseHelper.MarkDirty(Player.Uid);
            return (Retcode.RetSucc, battle);
        }
    }

    private bool ValidateResult(BoxingClubChallenge row, BoxingClubRun run, PVEBattleResultCsReq request)
    {
        lock (_gate)
        {
            if (!ReferenceEquals(_fighting, run) || !ReferenceEquals(Data.Challenges.GetValueOrDefault(row.Id)?.Current, run))
                return false;
            if (request.EndStatus == BattleEndStatus.BattleEndQuit) return true;
            if (request.EndStatus is not (BattleEndStatus.BattleEndWin or BattleEndStatus.BattleEndLose) ||
                request.Stt is not { } stats || stats.RoundCnt > BoxingClubRules.RoundLimit ||
                !ChallengeSupport.Matches(stats, 0)) return false;
            if (request.EndStatus == BattleEndStatus.BattleEndLose) return true;
            if (stats.EndReason == BattleEndReason.TurnLimit) return false;
            return row.Exhibition || run.StageIndex + 1 < row.Rounds.Length ||
                   Data.Challenges[row.Id].FirstClearTaken || GameData.RewardDataData.ContainsKey(row.Reward);
        }
    }

    private async ValueTask Settle(BoxingClubChallenge row, BoxingClubRun run, PVEBattleResultCsReq request)
    {
        List<ItemData> items = [];
        CIEEKOEECHB? next = null;
        var result = Retcode.RetSucc;
        var won = request.EndStatus == BattleEndStatus.BattleEndWin;
        int rounds;
        lock (_gate)
        {
            if (!ReferenceEquals(_fighting, run)) return;
            _fighting = null;
            if (!Data.Challenges.TryGetValue(row.Id, out var record) || !ReferenceEquals(record.Current, run)) return;
            // Quit returns to the current opponent. A defeat ends the run and the player can draw again.
            if (request.EndStatus == BattleEndStatus.BattleEndQuit) return;
            rounds = run.Rounds + Math.Max(1, (int)request.Stt.RoundCnt);
            if (!won)
            {
                record.Current = null;
            }
            else if (run.StageIndex + 1 < row.Rounds.Length)
            {
                run.StageIndex++;
                run.Rounds = rounds;
                next = Snapshot(row, record);
            }
            else
            {
                var previous = record.BestRounds;
                var taken = record.FirstClearTaken;
                void Complete()
                {
                    record.Current = null;
                    record.FirstClearTaken = true;
                    record.BestRounds = previous <= 0 ? rounds : Math.Min(previous, rounds);
                }
                void Undo()
                {
                    record.Current = run;
                    record.FirstClearTaken = taken;
                    record.BestRounds = previous;
                }
                // The exhibition has an empty first-pass package (100). Its prizes come from the
                // permanent quest tiers. The league pays a fixed package exactly once per division.
                if (taken || row.Exhibition) Complete();
                else if (Player.InventoryManager is { } inventory)
                    result = inventory.CommitFixedRewards([row.Reward], Data, Complete, Undo, out items);
                else result = Retcode.RetFail;
            }
            if (result == Retcode.RetSucc) DatabaseHelper.MarkDirty(Player.Uid);
        }

        if (result != Retcode.RetSucc)
        {
            await Player.SendPacket(new PacketRetcodeNotify(result));
            return;
        }
        if (next != null)
        {
            await Player.SendPacket(BoxingClubPackets.Update(next));
            return;
        }
        if (items.Count > 0 && Player.InventoryManager is { } rewards) await rewards.NotifyFixedRewards(items);
        await Player.SendPacket(BoxingClubPackets.Reward(row.Id, rounds, won, items));
        if (won && Player.MissionManager is { } missions)
            await missions.HandleFinishType(MissionFinishTypeEnum.BoxingClubAccomplish,
                new BoxingClubClear(row.Id, rounds));
    }
}
