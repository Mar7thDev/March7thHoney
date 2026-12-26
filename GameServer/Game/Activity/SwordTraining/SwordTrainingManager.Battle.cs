using March7thHoney.Data;
using March7thHoney.Database.Avatar;
using March7thHoney.Database.Lineup;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Battle;
using March7thHoney.GameServer.Game.Lineup;
using March7thHoney.Proto;
using static March7thHoney.GameServer.Game.Activity.SwordTraining.SwordTrainingRules;
using LineupInfo = March7thHoney.Database.Lineup.LineupInfo;

namespace March7thHoney.GameServer.Game.Activity.SwordTraining;

public sealed partial class SwordTrainingManager
{
    private const int TrainingAvatar = 1036022;

    public async ValueTask<(Retcode Result, SceneBattleInfo? Battle)> StartBattle(bool story)
    {
        await _operations.WaitAsync();
        try
        {
            if (Player.BattleInstance != null) return (Retcode.RetInBattleNow, null);
            if (Data.Run is not { } run) return (NoGame, null);
            var turn = Turn(run);
            var eventId = 0;
            if (story)
            {
                if (run.EndingStory == 0 || run.Story != run.EndingStory) return (WrongPhase, null);
                var mainId = Rules.EndingMissions[run.EndingStory];
                var target = Player.MissionManager?.GetRunningSubMissionList().FirstOrDefault(s =>
                    s.MainMissionID == mainId && s.FinishType == MissionFinishTypeEnum.StageWin);
                eventId = target?.ParamInt1 ?? (run.EndingStory == 1 ? 20241205 : 0);
                if (eventId == 0) return (Retcode.RetSwordTrainingDirectBattleDisable, null);
            }
            else if (run.ExamFinished || turn.Exam == 0 || !Rules.Exams.TryGetValue(turn.Exam, out eventId))
                return (WrongPhase, null);

            if (!BattleManager.TryResolveStartStage(eventId, 0, out var stage) || stage == null)
                return (Retcode.RetStageConfigNotExist, null);
            var row = GameData.SpecialAvatarData.Values.Where(a => a.SpecialAvatarID == TrainingAvatar)
                .OrderBy(a => a.WorldLevel).FirstOrDefault();
            // The event trainee has a SpecialAvatar row and its own skill buffs. A normal,
            // obtainable AvatarConfig entry is not required for this plot-only path.
            if (row == null || row.AvatarID <= 0 || Player.AvatarManager is not { } avatars)
                return (Retcode.RetAvatarNotExist, null);

            // A run owns its trainee. No save mutation or switch of the player's active party is needed.
            var trial = new SpecialAvatarInfo
            {
                SpecialAvatarId = TrainingAvatar, AvatarId = row.AvatarID,
                BaseAvatarId = GameData.MultiplePathAvatarConfigData.GetValueOrDefault(row.AvatarID)?.BaseAvatarID ?? row.AvatarID
            };
            trial.PathInfos.Add(row.AvatarID, new PathInfo(row.AvatarID) { EnhanceId = row.EnhancedID });
            trial.CheckLevel(row.WorldLevel);
            trial.GetCurPathInfo().GetSkillTree();
            var lineup = new LineupInfo
            {
                LineupType = (int)ExtraLineupType.LineupActivity, LeaderAvatarId = trial.BaseAvatarId,
                AvatarData = avatars.Data,
                BaseAvatars = [new LineupAvatarInfo { BaseAvatarId = trial.BaseAvatarId, SpecialAvatarId = TrainingAvatar }]
            };
            var battle = new BattleInstance(Player, lineup, [stage])
            {
                WorldLevel = row.WorldLevel, LeaderIndexOverride = 0, EventId = eventId,
                ActivityLineupOverride = [new AvatarLineupData(trial, AvatarType.AvatarTrialType)]
            };
            foreach (var buffId in run.Skills.Select(skill => Rules.Skills[skill].Buff).Prepend(3112999).Distinct())
                if (GameData.MazeBuffData.ContainsKey(buffId * 10 + 1))
                    battle.Buffs.Add(new MazeBuff(buffId, 1, -1) { WaveFlag = -1 });
            var day = run.Day;
            if (!story)
                battle.OnBattleEnd += async (_, result) =>
                {
                    await Execute(() =>
                    {
                        if (Data.Run != run || run.Day != day || run.ExamFinished) return ValueTask.FromResult(WrongPhase);
                        run.ExamWon = result.EndStatus == BattleEndStatus.BattleEndWin;
                        run.ExamFinished = true;
                        return ValueTask.FromResult(Retcode.RetSucc);
                    });
                };
            Player.QuestManager?.OnBattleStart(battle);
            var proto = battle.ToProto();
            Player.BattleInstance = battle;
            return (Retcode.RetSucc, proto);
        }
        finally
        {
            _operations.Release();
        }
    }
}
