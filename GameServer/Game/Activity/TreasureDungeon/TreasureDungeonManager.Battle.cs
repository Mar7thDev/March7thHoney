using March7thHoney.Data;
using March7thHoney.Database.Avatar;
using March7thHoney.Database.Lineup;
using March7thHoney.Database.TreasureDungeon;
using March7thHoney.GameServer.Game.Battle;
using March7thHoney.GameServer.Game.Lineup;
using March7thHoney.GameServer.Server.Packet.Send.TreasureDungeon;
using March7thHoney.Proto;
using March7thHoney.Util;
using MemoryPack;
using static March7thHoney.Proto.TreasureDungeonRecordType;
using LineupInfo = March7thHoney.Database.Lineup.LineupInfo;

namespace March7thHoney.GameServer.Game.Activity.TreasureDungeon;

public sealed partial class TreasureDungeonManager
{
    // The latest battle. QuitBattle drops it without a result, so only Player.BattleInstance tells whether a fight is
    // still open.
    private Encounter? _encounter;

    private sealed record Encounter(TreasureRun Run, int Index, List<uint> Team);

    private BaseAvatarInfo? Resolve(uint id, bool trial, int world)
    {
        if (id is 0 or > int.MaxValue) return null;
        if (trial) return ChallengeSupport.CreateTrial((int)id, world);
        var own = Player.AvatarManager?.GetFormalAvatar((int)id);
        return own != null && (own.AvatarId == id || own.BaseAvatarId == id) ? own : null;
    }

    private bool TryAddMember(TreasureRun run, uint id, bool trial)
    {
        if (Resolve(id, trial, run.World) is not { } avatar ||
            run.Members.Any(m => m.BaseId == avatar.BaseAvatarId || m.Id == id)) return false;
        run.Members.Add(new TreasureMember { Id = id, BaseId = avatar.BaseAvatarId, Trial = trial });
        return true;
    }

    private static bool MatchTeam(TreasureRun run, IList<IOKGDDDHHPD> members, out List<uint> team)
    {
        team = [];
        if (members.Count > GameConstants.MAX_LINEUP_AVATAR_COUNT) return false;
        if (members.Count == 0)
        {
            team.AddRange(run.Selected);
            return team.Count > 0;
        }
        foreach (var entry in members)
        {
            var member = run.Members.FirstOrDefault(m => m.Id == entry.AvatarId);
            if (member is not { Hp: > 0 } || team.Contains(member.Id) ||
                (member.Trial
                    ? entry.AvatarType != AvatarType.AvatarTrialType
                    : entry.AvatarType is not (AvatarType.AvatarFormalType or AvatarType.AvatarUpgradeAvailableType)))
                return false;
            team.Add(member.Id);
        }
        return true;
    }

    internal FightTreasureDungeonMonsterScRsp Fight(FightTreasureDungeonMonsterCsReq request)
    {
        static FightTreasureDungeonMonsterScRsp Error(Retcode code) => new() { Retcode = (uint)code };

        if (Player.BattleInstance != null) return Error(Busy.Code);
        if (!Current(request.EICEKDBENKM, request.GDNEHLEOMOM, out var index, out var rule))
            return Error(Invalid.Code);
        var run = Data.Progress.Runs[request.EICEKDBENKM];
        var tile = run.Tiles[index];
        if (!CanInteract(run, index) || !IsEnemy(tile) || !MatchTeam(run, request.AvatarList, out var team))
            return Error(Invalid.Code);
        var floor = rule.Floors[run.Floor];
        if (run.World < 0 || run.World >= floor.HardLevels.Length ||
            !GameData.PlaneEventData.TryGetValue(tile.Event * 10 + run.World, out var evt) ||
            evt.StageID != tile.Param || evt.EventID != tile.Event || evt.WorldLevel != run.World ||
            !GameData.StageConfigData.TryGetValue(evt.StageID, out var stage) || stage.MonsterList.Count == 0 ||
            Player.AvatarManager is not { } avatars) return Error(Missing.Code);
        var roster = new List<AvatarLineupData>();
        foreach (var id in team)
        {
            var member = run.Members.First(m => m.Id == id);
            var avatar = Resolve(member.Id, member.Trial, run.World);
            // Expedition health belongs to a copy of the party. No changes leak into a town lineup
            // or a different activity using the same formal character.
            if (avatar is FormalAvatarInfo formal)
                avatar = MemoryPackSerializer.Deserialize<FormalAvatarInfo>(MemoryPackSerializer.Serialize(formal));
            if (avatar == null || member.BaseId != avatar.BaseAvatarId) return Error(Retcode.RetAvatarNotExist);
            avatar.SetCurHp(member.Hp, true);
            avatar.SetCurSp(member.Sp, true);
            roster.Add(new AvatarLineupData(avatar,
                member.Trial ? AvatarType.AvatarTrialType : AvatarType.AvatarFormalType,
                member.Trial ? null : avatar.AvatarId));
        }

        var lineup = new LineupInfo
        {
            LineupType = (int)ExtraLineupType.LineupTreasureDungeon,
            LeaderAvatarId = roster[0].AvatarInfo.BaseAvatarId,
            AvatarData = avatars.Data,
            BaseAvatars = roster.Select(member => new LineupAvatarInfo
            {
                BaseAvatarId = member.AvatarInfo.BaseAvatarId,
                SpecialAvatarId = member.AvatarInfo is SpecialAvatarInfo trial ? trial.SpecialAvatarId : 0
            }).ToList()
        };
        var attempt = new Encounter(run, index, team);
        var battle = new BattleInstance(Player, lineup, [stage])
        {
            WorldLevel = run.World, CustomLevel = floor.HardLevels[run.World], LeaderIndexOverride = 0,
            ActivityLineupOverride = roster, ActivityResultValidator = result => Valid(attempt, result)
        };
        AddBattleEffects(battle, run, index);
        Player.QuestManager?.OnBattleStart(battle);
        var wire = battle.ToProto();
        if (!wire.MonsterWaveList.Any(w => w.MonsterList.Count > 0)) return Error(Missing.Code);
        foreach (var wave in wire.MonsterWaveList)
        {
            wave.MonsterParam ??= new SceneMonsterWaveParam();
            wave.MonsterParam.HardLevelGroup = (uint)floor.HardGroup;
            wave.MonsterParam.EliteGroup = (uint)floor.EliteGroup;
            wave.MonsterParam.Level = (uint)floor.HardLevels[run.World];
        }
        battle.OnBattleEnd += (_, result) => Settle(attempt, result);
        _encounter = attempt;
        Player.BattleInstance = battle;
        return new FightTreasureDungeonMonsterScRsp { BattleInfo = wire };
    }

    private void AddBattleEffects(BattleInstance battle, TreasureRun run, int index)
    {
        void Add(int id, float value = 0, float bonus = 0)
        {
            if (id <= 0 || !GameData.MazeBuffData.ContainsKey(id * 10 + 1)) return;
            var boost = new MazeBuff(id, 1, -1) { WaveFlag = -1 };
            if (value > 0) boost.DynamicValues["#ADF_1"] = value;
            if (bonus > 0) boost.DynamicValues["#ADF_2"] = bonus;
            battle.Buffs.Add(boost);
        }

        var group = Config.Dungeons[run.Id].Group;
        var boosts = Config.Groups[group];
        var stats = Data.Progress.Groups[group];
        if (stats.Attack > 0)
            Add(boosts.AttackBuff, stats.Attack / 100f, stats.Attack * boosts.AttackRatio / 10000f);
        if (stats.Defence > 0) Add(boosts.DefenceBuff, stats.Defence / 100f);
        foreach (var id in run.Buffs.Keys)
        {
            if (!Config.Buffs.TryGetValue(id, out var buff) || buff.Type != "BattleAddMazeBuff") continue;
            Add(buff.MazeBuff);
            if (GameData.BattleTargetConfigData.TryGetValue(buff.Target, out var target))
                battle.AddBattleTarget(5, buff.Target, 0, target.TargetParam);
        }
        var grid = Config.Grids[run.Tiles[index].Rule];
        if (Config.GridBuffs.TryGetValue(grid.OnOpen, out var local))
        {
            var level = Stacks(run, index, local);
            if (local.Type == "EnhanceAfterAction" && local.Params.Length == 2 && level > 0)
                Add((int)local.Params[1], level * 0.15f);
            if (local.Type == "EnhanceByAroundUnopenGrid" && level > 0) Add(local.MazeBuff, level * 0.15f);
        }
        foreach (var n in Neighbors(index))
        {
            var other = run.Tiles[n];
            if (!other.Open || !IsEnemy(other)) continue;
            if (Config.GridBuffs.GetValueOrDefault(Config.Grids[other.Rule].OnOpen) is
                { Type: "AuraAroundMazeBuff" } aura) Add(aura.MazeBuff);
        }
    }

    private bool Valid(Encounter attempt, PVEBattleResultCsReq result)
    {
        if (!ReferenceEquals(attempt, _encounter) ||
            !ReferenceEquals(Data.Progress.Runs.GetValueOrDefault(attempt.Run.Id), attempt.Run)) return false;
        if (result.EndStatus == BattleEndStatus.BattleEndQuit) return true;
        if (result.EndStatus is not (BattleEndStatus.BattleEndWin or BattleEndStatus.BattleEndLose) ||
            result.Stt is not { } stats || stats.BattleAvatarList.Count > attempt.Team.Count) return false;
        HashSet<uint> seen = [];
        foreach (var row in stats.BattleAvatarList)
        {
            if (!seen.Add(row.Id) || !attempt.Team.Contains(row.Id) || row.AvatarStatus is not { } status ||
                !double.IsFinite(status.MaxHp) || !double.IsFinite(status.LeftHp) ||
                !double.IsFinite(status.MaxSp) || !double.IsFinite(status.LeftSp) ||
                status.MaxHp <= 0 || status.LeftHp < 0 || status.LeftHp > status.MaxHp ||
                status.LeftSp < 0 || status.MaxSp < 0) return false;
        }
        return result.EndStatus != BattleEndStatus.BattleEndWin || stats.BattleAvatarList.Count < attempt.Team.Count ||
               stats.BattleAvatarList.Any(row => row.AvatarStatus.LeftHp > 0);
    }

    private async ValueTask Settle(Encounter attempt, PVEBattleResultCsReq result)
    {
        await Requests.WaitAsync();
        try
        {
            if (!ReferenceEquals(attempt, _encounter)) return;
            _encounter = null;
            if (result.EndStatus == BattleEndStatus.BattleEndQuit) return;
            var data = Copy();
            var run = data.Runs[attempt.Run.Id];
            var rule = Config.Dungeons[run.Id];
            var stats = result.Stt;
            run.Selected = [.. attempt.Team];
            List<ENGHACADBKI> records = [];
            foreach (var row in stats.BattleAvatarList)
            {
                var member = run.Members.First(m => m.Id == row.Id);
                var state = row.AvatarStatus;
                member.Hp = state.LeftHp <= 0 ? 0 : Math.Clamp((int)(state.LeftHp / state.MaxHp * 10000), 1, 10000);
                member.Sp = GameData.AvatarEnergy.FromBattleResult(member.BaseId, state.LeftSp, state.MaxSp);
                if (member.Hp == 0) RecordDeath(member, records);
            }
            UpdateSurvivors(run, records);
            var won = result.EndStatus == BattleEndStatus.BattleEndWin;
            if (won && (!Defeat(run, attempt.Index, records) || !BattleBonuses(data, run, stats, records) ||
                        !Tick(run, rule, attempt.Index, records))) return;
            var step = won && Alive(run) ? Store(data, run, records) : End(data, run, false, records);
            if (step.Level != null) await Player.SendPacket(new PacketTreasureDungeonDataScNotify(step.Level));
            await Report(step);
        }
        finally
        {
            Requests.Release();
        }
    }

    private static bool BattleBonuses(TreasureProgress data, TreasureRun run, BattleStatistics stats,
        List<ENGHACADBKI> records)
    {
        var rule = Config.Dungeons[run.Id];
        foreach (var id in run.Buffs.Keys.ToArray())
        {
            var buff = Config.Buffs[id];
            if (buff.Type != "BattleAddMazeBuff") continue;
            if (run.Buffs[id] > 0 && --run.Buffs[id] == 0) run.Buffs.Remove(id);
            if (buff.Target <= 0 || !GameData.BattleTargetConfigData.TryGetValue(buff.Target, out var target)) continue;
            var success = stats.BattleTargetInfo.Values.SelectMany(row => row.BattleTargetList_)
                .Any(row => row.Id == buff.Target && row.Progress >= target.TargetParam);
            records.Add(Record(success ? TreasureDungeonRecordBattleBuffTriggerSuccess :
                TreasureDungeonRecordBattleBuffTriggerFail, buff.Target));
            if (!success) continue;
            switch (buff.Target)
            {
                case 5000402:
                    RecoverExplore(run, rule, buff.Bonus, records);
                    records.Add(Record(TreasureDungeonRecordBattleBuffAddExplore, buff.Bonus));
                    break;
                case 5000403:
                    for (var i = 0; i < run.Tiles.Count; i++)
                        if (!run.Tiles[i].Open) Reveal(run, i, records);
                    records.Add(Record(TreasureDungeonRecordBattleBuffOpenGrid, buff.Bonus));
                    break;
                case 5000401 or 5000404 or 5000405:
                    var item = buff.Target switch { 5000401 => 6u, 5000404 => 2u, _ => 3u };
                    if (!Grant(data, run, rule, item, buff.Bonus, records)) return false;
                    records.Add(Record(TreasureDungeonRecordBattleBuffAddItem, (int)item));
                    break;
            }
        }
        return true;
    }
}
