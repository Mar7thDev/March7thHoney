using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database.SwordTraining;

namespace March7thHoney.GameServer.Game.Activity.SwordTraining;

public static class SwordTrainingRules
{
    private static SwordTrainingConfig Rules => GameData.SwordTrainingConfig;
    public static int TurnId(SwordRun run) => Rules.Lines[run.Line].Turns[run.Day - 1];
    public static SwordTurn Turn(SwordRun run) => Rules.Turns[TurnId(run)];
    public static int Power(SwordRun run) => run.Skills.Sum(id => Rules.Skills[id].Power);
    public static int Rank(SwordRun run) => Rules.RankThresholds.Count(threshold => Power(run) >= threshold);

    public static SwordRun NewRun(int line, int cleared)
    {
        var run = new SwordRun { Line = line, Status = [.. Rules.Initial] };
        // The extra starting status and the increase to the training level are rewards for distinct routes.
        if (cleared > 0)
        {
            var start = 50000 + Math.Min(cleared, 3) * 1000;
            for (var id = start + 1; id <= start + 10; id++)
                if (Rules.Effects.TryGetValue(id, out var effect)) ApplyDirect(run, effect);
        }
        PrepareDay(run);
        return run;
    }

    public static void PrepareDay(SwordRun run)
    {
        run.Plan = [];
        run.Selected = [];
        run.DayStart = [.. run.Status];
        run.Phase = 0;
        run.ExamFinished = false;
        run.ExamWon = false;
        run.EventId = 0;
        var turn = Turn(run);
        run.Offered = turn.Group > 0 ? DrawAbilities(turn.Group, Math.Max(2, turn.Picks + 1)) : [];
    }

    // PartnerGroup rows can point at weighted child groups or at individual abilities.
    private static int[] DrawAbilities(int group, int count)
    {
        if (!Rules.Groups.TryGetValue(group, out var pool)) return [];
        if (pool.All(Rules.Abilities.ContainsKey)) return pool;
        var candidates = pool.Where(Rules.Groups.ContainsKey)
            .ToDictionary(id => id, id => Rules.Groups[id].Where(Rules.Abilities.ContainsKey).Distinct().ToList());
        var result = new List<int>();
        while (result.Count < count)
        {
            var available = candidates.Where(pair => pair.Value.Count > 0).ToList();
            var total = available.Sum(pair => Rules.GroupWeights.GetValueOrDefault(pair.Key));
            if (total <= 0) break;
            var roll = Random.Shared.Next(total);
            var selected = available.First(pair => (roll -= Rules.GroupWeights[pair.Key]) < 0).Value;
            var ability = selected[Random.Shared.Next(selected.Count)];
            result.Add(ability);
            foreach (var list in candidates.Values) list.Remove(ability);
        }
        return result.ToArray();
    }

    public static bool Check(SwordRun run, int id, int action = 0, int depth = 0)
    {
        if (id == 0) return true;
        if (depth > 10 || !Rules.Conditions.TryGetValue(id, out var row)) return false;
        var p = row.Args;
        if (p.Length == 0) return false;
        return row.Type switch
        {
            "StatusGreaterOrEqual" => p.Length >= 2 && p[0] is >= 1 and <= 4 && run.Status[p[0] - 1] >= p[1],
            "ConditionAnd" => p.All(i => Check(run, i, action, depth + 1)),
            "ConditionOr" => p.Any(i => Check(run, i, action, depth + 1)),
            "CurStoryLine" => run.Line == p[0],
            "CurTurnGreaterOrEqual" => run.Day >= p[0],
            "CurActionID" => action == p[0],
            "CurActionPhaseAt" => run.Phase == p[0],
            "CurActionType" => (action <= 4 ? 1 : 2) == p[0],
            "PlanActionTypeGreaterOrEqual" => run.Plan.Distinct().Count() >= p[0],
            "PlanActionCntGreaterOrEqual" => p.Length >= 2 && run.Plan.Count(x => x == p[0]) >= p[1],
            "ActionCntLess" => p.Length >= 2 && run.Plan.Take(run.Phase - 1).Count(x => x == p[0]) < p[1],
            _ => false
        };
    }

    public static void ApplyDirect(SwordRun run, SwordRule effect)
    {
        var p = effect.Args;
        if (p.Length == 0) return;
        switch (effect.Type)
        {
            case "AddStatus":
                for (var i = 0; i < Math.Min(4, p.Length); i++)
                    run.Status[i] = Math.Clamp(run.Status[i] + p[i], 0, 9999);
                break;
            case "AddMood": run.Mood = Math.Min(run.MoodLimit, run.Mood + p[0]); break;
            case "SubMood": run.Mood = Math.Max(0, run.Mood - p[0]); break;
            case "SetMoodLimit": run.MoodLimit = p[0]; break;
            case "AddActionLevel" when p.Length > 1 && p[0] is >= 1 and <= 4:
                run.Levels[p[0] - 1] = Math.Clamp(run.Levels[p[0] - 1] + p[1], 1, 5);
                break;
        }
    }

    public static void ApplyAction(SwordRun run, int action)
    {
        var level = action <= 4 ? run.Levels[action - 1] : 1;
        var effects = Rules.Actions[action * 10 + level].Select(id => Rules.Effects[id]).ToList();
        var bonus = run.Selected.SelectMany(id => Rules.Abilities[id])
            .Concat(run.Stories.SelectMany(id => Rules.Stories.GetValueOrDefault(id) ?? []))
            .Select(id => Rules.Effects[id]).Where(e => Check(run, e.Check, action) &&
                (e.Actions.Length == 0 || e.Actions.Contains(0) || e.Actions.Contains(action))).ToList();
        foreach (var post in bonus.Where(e => e.Type == "AddEffectsPostAction").ToArray())
            if (run.Phase > 1)
                bonus.AddRange(post.Args.Select(id => Rules.Effects[id]));

        int Sum(string type) => bonus.Where(e => e.Type == type).Sum(e => e.Args[0]);
        int At(string type, int stat) => bonus.Where(e => e.Type == type && e.Args[0] == stat).Sum(e => e.Args[1]);
        var moodBonus = run.Mood switch { < 20 => -80, < 40 => -20, < 80 => 0, _ => 30 };
        var ratio = Math.Max(0, 100 + (action <= 4 ? moodBonus : 0) + Sum("AddTrainRatio") -
            Sum("SubTrainRatio") + Sum("AddCurrentTrainRatioByRemainMood") * run.Mood);
        var delta = effects.Where(e => e.Type == "AddMood").Sum(e => e.Args[0]) + Sum("AddMoodIncreaseValue") -
            effects.Where(e => e.Type == "SubMood").Sum(e => e.Args[0]) *
            Math.Max(0, 100 + Sum("AddMoodCostRatio") - Sum("SubMoodCostRatio")) / 100;
        var overflow = Math.Max(0, run.Mood + delta - run.MoodLimit);
        for (var i = 0; i < 4; i++)
        {
            var points = effects.Where(e => e.Type == "AddStatus").Sum(e => e.Args[i]);
            points += At("AddStatusIncreaseValue", i + 1);
            points = points * ratio / 100;
            points += points * At("ExtraTargetStatusGetRatio", i + 1) / 100;
            points += bonus.Where(e => e.Type == "AddStatusByRemainMood").Sum(e => e.Args[i] * run.Mood / 100);
            points += bonus.Where(e => e.Type == "AddStatusByOverflowMood").Sum(e => e.Args[i] * overflow / 100);
            run.Status[i] = Math.Clamp(run.Status[i] + points, 0, 9999);
        }
        run.Mood = Math.Clamp(run.Mood + delta, 0, run.MoodLimit);
    }
}
