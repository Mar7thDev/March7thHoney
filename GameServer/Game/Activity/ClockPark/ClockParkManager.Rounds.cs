using March7thHoney.Data.Custom;
using March7thHoney.Database.ClockPark;
using March7thHoney.Enums.Activity;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.ClockPark;

public sealed partial class ClockParkManager
{
    private static Step Deal(ClockParkProgress data, ClockParkRun run, ClockParkScript script, ClockParkChapter chapter)
    {
        if (chapter.Rounds.Count == 0) return InvalidConfig;
        run.Round = chapter.Rounds[run.CompletedRounds % chapter.Rounds.Count];
        run.Phase = ClockParkPhaseEnum.Dice;
        if (chapter.ChainRoot != 0)
        {
            if (run.Chain.Count == 0 || run.Chain.Any(id => !Config.Cards.ContainsKey(id))) return InvalidConfig;
            run.Cards = [.. run.Chain];
            run.Chain.Clear();
            run.Dice = [(uint)Random.Shared.Next(1, 7)];
            return Continue;
        }

        if (!Config.Hands.TryGetValue(run.Chapter, out var hands) || hands.Count == 0 ||
            !script.Endless && run.CompletedRounds >= hands.Count) return InvalidConfig;
        var hand = hands[run.CompletedRounds % hands.Count];
        if (hand.Count == 0 || hand.Any(id => !Config.Cards.ContainsKey(id)) ||
            hand.Sum(id => Config.Cards[id].Slots) != 3) return InvalidConfig;

        // ClockParkRound provides the round kind, but the deal weights are absent. Use a shuffled
        // low, middle and high die for a solvable hand, with an occasional triple-six bonus.
        run.Cards = [.. hand];
        uint[] dice = Random.Shared.Next(36) == 0
            ? new uint[] { 6, 6, 6 }
            : [(uint)Random.Shared.Next(1, 3), (uint)Random.Shared.Next(3, 5), (uint)Random.Shared.Next(5, 7)];
        Random.Shared.Shuffle(dice);
        run.Dice = [.. dice];
        data.MostSixes = Math.Max(data.MostSixes, dice.Count(face => face == 6));
        return Continue;
    }

    private static Step PrepareBranch(ClockParkProgress data, ClockParkRun run, ClockParkScript script,
        ClockParkChapter chapter)
    {
        if (chapter.BranchRound == 0 || !Config.Cards.ContainsKey(chapter.BranchCard)) return InvalidConfig;
        run.Phase = ClockParkPhaseEnum.Branch;
        run.Round = chapter.BranchRound;
        run.Cards = [chapter.BranchCard];
        // A two-way branch has one slot and two dice. A low roll leads to the alternate route,
        // which the client unlocks on a replay after the true ending.
        run.Dice = chapter.Next.Contains(script.Alternate) && TrueEndingReached(data, run.Script)
            ? [1, 5] : [5];
        return new Step(Retcode.RetSucc, ClockParkPlayStatus.ClockParkPlayNormalPass);
    }

    private static bool TrueEndingReached(ClockParkProgress data, uint script) =>
        data.Chapters.TryGetValue(script, out var reached) &&
        data.Endings.Any(id => reached.Contains(id) && Config.Chapters.GetValueOrDefault(id)?.Ending == "TrueEnding");

    private static Step PlayCards(ClockParkProgress data, ClockParkRun run, ClockParkScript script,
        ClockParkChapter chapter, IIMHLPBEDDH placement)
    {
        // CreateDicePlacement sends the face values on each card and the unused faces separately.
        // The client permits either all dice used (chain) or all slots filled (branch).
        if (placement.LONFKFCFDND.Count > run.Cards.Count || placement.KCNEKEGGAGG.Count > run.Dice.Count)
            return InvalidDice;
        var remaining = new List<uint>(run.Dice);
        var seen = new HashSet<uint>();
        var actions = new List<(int Priority, ClockParkAction Action, int Face)>();
        var occupied = 0;
        foreach (var played in placement.LONFKFCFDND)
        {
            if (!seen.Add(played.CardId) || !run.Cards.Contains(played.CardId) ||
                !Config.Cards.TryGetValue(played.CardId, out var card)) return InvalidDice;
            var count = played.KCNEKEGGAGG.Count;
            if (count == 0) continue;
            if (count != card.Slots) return InvalidDice;
            var face = 0;
            foreach (var die in played.KCNEKEGGAGG)
            {
                if (!remaining.Remove(die)) return InvalidDice;
                face += (int)die;
            }
            var action = card.Actions.FirstOrDefault(row => row.Faces.Contains((uint)face));
            if (action == null) return InvalidDice;
            actions.Add((card.Priority, action, face));
            occupied += count;
        }

        if (occupied == 0 || remaining.Count > 0 && occupied != run.Cards.Sum(id => Config.Cards[id].Slots) ||
            !remaining.Order().SequenceEqual(placement.KCNEKEGGAGG.Order())) return InvalidDice;
        var changes = new int[3];
        var percents = new int[3];
        uint destination = 0;
        foreach (var (_, action, face) in actions.OrderBy(entry => entry.Priority))
        foreach (var effectId in action.Effects)
        {
            if (!Config.Effects.TryGetValue(effectId, out var effect)) return InvalidConfig;
            switch (effect.Type)
            {
                case "None":
                    break;
                case "AttributeChange":
                    Add(changes, effect, 1);
                    break;
                case "AttributeChangeByDice":
                    Add(changes, effect, face);
                    break;
                case "AttributeChangePercent":
                    Add(percents, effect, 1);
                    break;
                case "GainBuff":
                    if (effect.A <= 0 || !Config.Buffs.ContainsKey((uint)effect.A)) return InvalidConfig;
                    run.Buffs.Add((uint)effect.A);
                    break;
                case "AddCardToMust":
                    if (!Config.Cards.ContainsKey((uint)effect.B)) return InvalidConfig;
                    if (!run.Chain.Contains((uint)effect.B)) run.Chain.Add((uint)effect.B);
                    break;
                case "ToChapter":
                    if (destination != 0) return InvalidConfig;
                    destination = (uint)effect.A;
                    break;
                default:
                    return new Step(Retcode.RetClockParkEffectError);
            }
        }

        if (run.Phase == ClockParkPhaseEnum.Branch)
        {
            if (!chapter.Next.Contains(destination) || destination == script.Alternate && !TrueEndingReached(data, run.Script))
                return InvalidDice;
            return OpenChapter(data, run, destination) ? Continue : InvalidConfig;
        }

        var rates = new int[] { 1, 1, 1 };
        foreach (var id in run.Buffs)
        {
            if (!Config.Buffs.TryGetValue(id, out var buff) || buff.Attribute is < 0 or > 2 ||
                buff.Rate is <= 0 or > 12 || buff.Uses != 1) return InvalidConfig;
            rates[buff.Attribute] = Math.Max(rates[buff.Attribute], buff.Rate);
        }
        // A gain multiplier is consumed by a positive change to that attribute.
        run.Buffs.RemoveAll(id => changes[Config.Buffs[id].Attribute] > 0);
        run.Buffs = run.Buffs.Distinct().ToList();
        for (var i = 0; i < 3; i++)
        {
            var gain = changes[i] > 0 ? changes[i] * rates[i] : changes[i];
            run.Attributes[i] = Math.Clamp(run.Attributes[i] + gain + run.Attributes[i] * percents[i] / 100, 0, script.Max);
        }
        data.BestBalancedAttribute = Math.Max(data.BestBalancedAttribute, run.Attributes.Min());

        run.CompletedRounds++;
        if (script.Endless)
        {
            run.Score += Config.EndlessRoundScore;
            if (run.CompletedRounds >= Config.EndlessRoundLimit)
                return new Step(Retcode.RetSucc, ClockParkPlayStatus.ClockParkPlayFinishScript);
        }
        if (script.Endless || run.CompletedRounds < chapter.Rounds.Count) return Deal(data, run, script, chapter);
        if (chapter.SpecialRound == 0) return Check(data, run, chapter);
        if (!Config.Cards.ContainsKey(chapter.SpecialCard)) return InvalidConfig;
        run.Cards = [chapter.SpecialCard];
        run.Dice = [1];
        run.Round = chapter.SpecialRound;
        switch (chapter.SpecialType)
        {
            case "MovieGame": run.Phase = ClockParkPhaseEnum.Movie; break;
            case "HanuShooting": run.Phase = ClockParkPhaseEnum.Shooting; break;
            case "SlotMachine":
                run.Phase = ClockParkPhaseEnum.Lottery;
                run.LotteryToken = (uint)Random.Shared.Next(1, int.MaxValue);
                break;
            default: return InvalidConfig;
        }
        return Continue;
    }

    private static void Add(int[] values, ClockParkEffect effect, int multiplier)
    {
        values[0] += effect.A * multiplier;
        values[1] += effect.B * multiplier;
        values[2] += effect.C * multiplier;
    }

    private static Step Check(ClockParkProgress data, ClockParkRun run, ClockParkChapter chapter)
    {
        if (!Config.Checks.TryGetValue(chapter.Check, out var check) || check.Targets.Length != 3)
            return InvalidConfig;
        var sum = run.Attributes.Sum();
        var compared = check.Targets.Select((value, index) => (value, index)).Where(entry => entry.value > 0).ToList();
        if (compared.Count == 0) return InvalidConfig;
        run.Passed = check.Sum ? sum >= check.Targets[0] : compared.All(e => run.Attributes[e.index] >= e.value);
        if (run.Passed && (check.Sum ? sum == check.Targets[0] : compared.All(e => run.Attributes[e.index] == e.value)))
            data.ExactCheck = true;
        run.Phase = ClockParkPhaseEnum.Check;
        run.Dice.Clear();
        run.Cards.Clear();
        return Continue;
    }

    private static Step CompleteGame(ClockParkProgress data, ClockParkRun run, ClockParkScript script,
        ClockParkChapter chapter, bool won, uint scoreLevel)
    {
        if (scoreLevel > 3 || !Config.Cards.TryGetValue(chapter.SpecialCard, out var card) ||
            card.Actions.FirstOrDefault() is not { } action) return InvalidState;
        if (won)
        {
            foreach (var id in action.Success)
            {
                if (!Config.Effects.TryGetValue(id, out var effect) ||
                    effect.Type != "AttributeChangeByGameScore" || scoreLevel >= effect.Values.Count)
                    return InvalidConfig;
                Add(run.Attributes, effect, effect.Values[(int)scoreLevel]);
            }
            for (var i = 0; i < 3; i++) run.Attributes[i] = Math.Clamp(run.Attributes[i], 0, script.Max);
            data.BestBalancedAttribute = Math.Max(data.BestBalancedAttribute, run.Attributes.Min());
        }
        return Check(data, run, chapter);
    }

    private static Step PlayLottery(ClockParkProgress data, ClockParkRun run, ClockParkScript script,
        ClockParkChapter chapter, IGJLLHMJKPC request)
    {
        if (!request.IMKGOKGKDPH) return Check(data, run, chapter);
        if (request.GachaRandom != run.LotteryToken) return new Step(Retcode.RetClockParkSlotMachineGachaReqDuplicated);
        if (run.LotteryUses >= Config.LotteryLimit) return new Step(Retcode.RetClockParkSlotMachineGachaCntExceedLimit);
        if (!Config.Cards.TryGetValue(chapter.SpecialCard, out var card) ||
            card.Actions.FirstOrDefault() is not { } action) return InvalidConfig;
        var effects = action.Effects.Select(id => Config.Effects.GetValueOrDefault(id)).ToList();
        var cost = effects.FirstOrDefault(effect => effect?.Type == "LotteryCost");
        var choices = effects.FirstOrDefault(effect => effect?.Type == "LotteryIDList")?.Values;
        if (cost == null || choices == null || choices.Count == 0 || choices.Any(id =>
                Config.Lottery.GetValueOrDefault((uint)id) is not { Weight: > 0, Gains.Length: 3 })) return InvalidConfig;
        var prices = new[] { cost.A, cost.B, cost.C };
        if (prices.Where((price, i) => price < 0 || price > run.Attributes[i]).Any())
            return new Step(Retcode.RetClockParkSlotMachineCostNotEnough);

        var roll = Random.Shared.Next(choices.Sum(id => Config.Lottery[(uint)id].Weight));
        foreach (var id in choices)
        {
            var prize = Config.Lottery[(uint)id];
            roll -= prize.Weight;
            if (roll >= 0) continue;
            for (var i = 0; i < 3; i++)
                run.Attributes[i] = Math.Clamp(run.Attributes[i] + prize.Gains[i] - prices[i], 0, script.Max);
            data.BestBalancedAttribute = Math.Max(data.BestBalancedAttribute, run.Attributes.Min());
            run.LotteryUses++;
            run.LotteryToken++;
            return new Step(Retcode.RetSucc, Lottery: (uint)id);
        }

        return InvalidConfig;
    }
}
