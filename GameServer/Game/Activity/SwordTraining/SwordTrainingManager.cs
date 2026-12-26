using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Inventory;
using March7thHoney.Database.SwordTraining;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.GameServer.Server.Packet.Send.SwordTraining;
using March7thHoney.Kcp;
using March7thHoney.Proto;
using MemoryPack;
using static March7thHoney.GameServer.Game.Activity.SwordTraining.SwordTrainingRules;

namespace March7thHoney.GameServer.Game.Activity.SwordTraining;

public sealed partial class SwordTrainingManager(PlayerInstance player) : BasePlayerComponent(player)
{
    private readonly PlayerSwordTrainingData _data =
        DatabaseHelper.Instance!.GetInstanceOrCreateNew<PlayerSwordTrainingData>(player.Uid);
    private static SwordTrainingConfig Rules => GameData.SwordTrainingConfig;
    public SwordTrainingRecord Data => _data.Record;
    private const Retcode WrongPhase = Retcode.RetSwordTrainingNoPendingActionMatch;
    private const Retcode NoGame = Retcode.RetSwordTrainingNoActiveGame;
    private readonly SemaphoreSlim _operations = new(1, 1);

    public async ValueTask<Retcode> Execute(Func<ValueTask<Retcode>> action, bool atomicReward = false)
    {
        await _operations.WaitAsync();
        try
        {
            if (Player.BattleInstance != null) return Retcode.RetInBattleNow;
            // Fixed rewards own the DB transaction and must not wait on their own flush hold.
            using var hold = atomicReward ? null : DatabaseHelper.HoldFlush(Player.Uid);
            var rc = await action();
            if (rc == Retcode.RetSucc) DatabaseHelper.MarkDirty(Player.Uid);
            return rc;
        }
        finally
        {
            _operations.Release();
        }
    }

    public ValueTask<Retcode> Start(int line, bool resume)
    {
        if (Data.Run != null) return ValueTask.FromResult(Retcode.RetSwordTrainingGameAlreadyExist);
        if (!Rules.Lines.TryGetValue(line, out var route) || route.Turns.Length == 0 ||
            Rules.Initial.Length != 4 || !route.Turns.All(Rules.Turns.ContainsKey))
            return ValueTask.FromResult(Retcode.RetSwordTrainingStorylineConfigNotFound);
        if (Player.Data.Level < 21 || !MissionManager.IsActivityModuleScheduled(5001501) ||
            (Player.MissionManager is { Enabled: true } missions &&
             missions.GetSubMissionStatus(802410101) != MissionPhaseEnum.Finish &&
             missions.GetSubMissionStatus(802410103) != MissionPhaseEnum.Finish) ||
            (route.Unlock > 0 && !Data.FinishedLines.Contains(route.Unlock - 100)))
            return ValueTask.FromResult(Retcode.RetSwordTrainingUnlockNotFinish);

        if (resume)
        {
            if (!Data.Resumable.Remove(line, out var run))
                return ValueTask.FromResult(Retcode.RetSwordTrainingNoRestoreGameAvailable);
            Data.Run = run;
        }
        else
        {
            Data.Resumable.Remove(line);
            Data.Run = NewRun(line, Data.FinishedLines.Count);
        }
        Data.Checkpoint = Copy(Data.Run);
        Data.MaxDay = Math.Max(Data.MaxDay, Data.Run.Day);
        return ValueTask.FromResult(Retcode.RetSucc);
    }

    private static SwordRun Copy(SwordRun run) => MemoryPackSerializer.Deserialize<SwordRun>(
        MemoryPackSerializer.Serialize(run)) ?? throw new InvalidDataException("Missing training checkpoint");

    public ValueTask<Retcode> Restore()
    {
        if (Data.Run is not { ExamFinished: true, ExamWon: false } run)
            return ValueTask.FromResult(Retcode.RetSwordTrainingRestoreWithoutExamFailed);
        if (Data.Checkpoint is not { } checkpoint || checkpoint.Line != run.Line)
            return ValueTask.FromResult(Retcode.RetSwordTrainingNoRestoreGameAvailable);
        Data.Run = Copy(checkpoint);
        return ValueTask.FromResult(Retcode.RetSucc);
    }

    public async ValueTask<Retcode> GiveUp()
    {
        if (Data.Run is not { } run) return NoGame;
        Data.Resumable[run.Line] = run;
        Data.Run = null;
        Data.Checkpoint = null;
        await Player.SendPacket(SwordTrainingPackets.Settle(run, 0, []));
        return Retcode.RetSucc;
    }

    public ValueTask<Retcode> Plan(int[] actions, int[] selected)
    {
        if (Data.Run is not { } run) return ValueTask.FromResult(NoGame);
        var turn = Turn(run);
        if (turn.Exam > 0 || run.Story > 0 || run.Plan.Length > 0) return ValueTask.FromResult(WrongPhase);
        if (actions.Length != 4 || actions.Any(a => !turn.Actions.Contains(a)))
            return ValueTask.FromResult(Retcode.RetReqParaInvalid);
        if (selected.Length != turn.Picks || selected.Distinct().Count() != selected.Length ||
            selected.Any(i => !run.Offered.Contains(i)))
            return ValueTask.FromResult(Retcode.RetSwordTrainingPartnerAbilityInvalid);
        run.Plan = actions;
        run.Selected = selected;
        run.Phase = 1;
        return ValueTask.FromResult(Retcode.RetSucc);
    }

    public async ValueTask<Retcode> ConfirmPhase(int phase)
    {
        if (Data.Run is not { } run) return NoGame;
        if (run.Plan.Length != 4 || phase != run.Phase || phase is < 1 or > 4 ||
            run.EventId != 0 || run.Story != 0) return WrongPhase;
        var action = run.Plan[phase - 1];
        var before = Copy(run);
        ApplyAction(run, action);
        run.Phase++;
        // The client supplies the event options but no server schedule. Give a choice on alternate
        // training days, after noon, and keep that choice pending on reconnect.
        if (phase == 2 && run.Day % 2 == 0 && Rules.Events.Length > 0)
            run.EventId = Rules.Events[Random.Shared.Next(Rules.Events.Length)];
        await Player.SendPacket(SwordTrainingPackets.Change(before, run, action));
        await Trigger(MissionFinishTypeEnum.SwordTrainingDoAction, action);
        await CheckStats();
        if (phase == 4)
        {
            await Trigger(MissionFinishTypeEnum.SwordTrainingTurnActionsIn);
            await Trigger(MissionFinishTypeEnum.SwordTrainingActionTurnStatusChange);
            await Player.SendPacket(SwordTrainingPackets.DayResult(run));
            await NextDay(run);
        }
        return Retcode.RetSucc;
    }

    public async ValueTask<Retcode> Dialogue(int option)
    {
        if (Data.Run is not { } run) return NoGame;
        if (run.EventId == 0 || option / 10 != run.EventId || !Rules.Options.TryGetValue(option, out var effects))
            return Retcode.RetSwordTrainingOptionMismatch;
        var before = Copy(run);
        foreach (var id in effects) ApplyDirect(run, Rules.Effects[id]);
        run.EventId = 0;
        await Player.SendPacket(SwordTrainingPackets.Change(before, run, 0));
        await CheckStats();
        return Retcode.RetSucc;
    }

    private async ValueTask NextDay(SwordRun run)
    {
        run.Day++;
        Data.MaxDay = Math.Max(Data.MaxDay, run.Day);
        PrepareDay(run);
        // Each route has four adventure scenes. Keep their order stable across checkpoints.
        var chapter = run.Day switch { 2 => 1, 6 => 2, 11 => 3, 14 => 4, _ => 0 };
        if (chapter != 0 && Rules.Stories.ContainsKey(run.Line * 100 + chapter))
            run.Story = run.Line * 100 + chapter;
        if (run.Day is 6 or 11) Data.Checkpoint = Copy(run);
        await Player.SendPacket(SwordTrainingPackets.TurnChanged(run));
    }

    public async ValueTask<Retcode> Learn(int id)
    {
        if (Data.Run is not { } run) return NoGame;
        if (!Rules.Skills.TryGetValue(id, out var skill)) return Retcode.RetReqParaInvalid;
        if (run.Skills.Contains(id)) return Retcode.RetSwordTrainingSkillAlreadyLearned;
        if (skill.Parents.Any(parent => !run.Skills.Contains(parent))) return Retcode.RetSwordTrainingParentSkillNotLearned;
        if (!Check(run, skill.Check)) return Retcode.RetSwordTrainingConditionNotMeet;
        var previousRank = Rank(run);
        run.Skills.Add(id);
        if (run.Trace == id) run.Trace = 0;
        if (Rank(run) != previousRank) await Player.SendPacket(SwordTrainingPackets.RankChanged(run));
        if (!Data.Learned.Contains(id))
        {
            Data.Learned.Add(id);
            await Trigger(MissionFinishTypeEnum.SwordTrainingLearnDifferentSkill, id);
        }
        await Trigger(MissionFinishTypeEnum.SwordTrainingLearnSkill, id);
        await Trigger(MissionFinishTypeEnum.SwordTrainingCombatPower);
        return Retcode.RetSucc;
    }

    public ValueTask<Retcode> Trace(int id)
    {
        if (Data.Run is not { } run) return ValueTask.FromResult(NoGame);
        if (id != 0 && (!Rules.Skills.ContainsKey(id) || run.Skills.Contains(id)))
            return ValueTask.FromResult(Retcode.RetReqParaInvalid);
        run.Trace = id;
        return ValueTask.FromResult(Retcode.RetSucc);
    }

    public async ValueTask<Retcode> ConfirmExam()
    {
        if (Data.Run is not { } run) return NoGame;
        if (!run.ExamFinished || !run.ExamWon || run.ChoosingEnding || run.EndingStory != 0) return WrongPhase;
        if (run.Day < Rules.Lines[run.Line].Turns.Length)
            await NextDay(run);
        else
        {
            run.ChoosingEnding = true;
            await Player.SendPacket(SwordTrainingPackets.SelectEnding());
        }
        return Retcode.RetSucc;
    }

    public async ValueTask<Retcode> ChooseEnding(int story)
    {
        if (Data.Run is not { } run) return NoGame;
        if (!run.ChoosingEnding || !Rules.Lines[run.Line].Endings.Contains(story) ||
            !Rules.EndingMissions.TryGetValue(story, out var main)) return Retcode.RetSwordTrainingEndingStoryNotMatch;
        run.ChoosingEnding = false;
        run.EndingStory = story;
        run.Story = story;
        if (Player.MissionManager is { Enabled: true } missions) await missions.AcceptMainMission(main);
        await Player.SendPacket(SwordTrainingPackets.Story(run, Data.FinishedStories.Contains(story)));
        return Retcode.RetSucc;
    }

    public async ValueTask<Retcode> ConfirmStory(int story)
    {
        if (Data.Run is not { } run) return NoGame;
        if (story <= 0 || run.Story != story) return WrongPhase;
        if (run.EndingStory > 0) return await Complete(run, story);
        if (!Rules.Stories.TryGetValue(story, out var effects)) return Retcode.RetSwordTrainingStoryConfigNotFound;
        var before = Copy(run);
        if (!run.Stories.Contains(story)) run.Stories.Add(story);
        if (!Data.FinishedStories.Contains(story)) Data.FinishedStories.Add(story);
        foreach (var id in effects) ApplyDirect(run, Rules.Effects[id]);
        run.Story = 0;
        await Player.SendPacket(SwordTrainingPackets.Change(before, run, 0));
        return Retcode.RetSucc;
    }

    private async ValueTask<Retcode> Complete(SwordRun run, int story)
    {
        if (!Rules.Endings.TryGetValue(story, out var ending)) return Retcode.RetSwordTrainingEndingStoryNotMatch;
        var firstLine = !Data.FinishedLines.Contains(run.Line);
        var reward = Rules.Lines[run.Line].Reward;
        if (firstLine && (Player.InventoryManager == null || !GameData.RewardDataData.ContainsKey(reward)))
            return Retcode.RetFail;
        if (Player.MissionManager is { Enabled: true } missions &&
            missions.GetMainMissionStatus(Rules.EndingMissions[story]) != MissionPhaseEnum.Finish)
            return Retcode.RetSwordTrainingEndingNotFinish;

        var firstEnding = !Data.Endings.Contains(ending);
        var previous = Data;
        void Apply()
        {
            if (firstEnding) Data.Endings.Add(ending);
            if (!Data.FinishedStories.Contains(story)) Data.FinishedStories.Add(story);
            if (firstLine) Data.FinishedLines.Add(run.Line);
            Data.Viewed = false;
            Data.Run = null;
            Data.Checkpoint = null;
        }
        List<ItemData> items = [];
        if (firstLine)
        {
            if (Player.InventoryManager is not { } inventory) return Retcode.RetFail;
            var next = MemoryPackSerializer.Deserialize<SwordTrainingRecord>(MemoryPackSerializer.Serialize(previous));
            if (next == null) return Retcode.RetFail;
            var result = inventory.CommitFixedRewards([reward], _data,
                () => { _data.Record = next; Apply(); }, () => _data.Record = previous, out items);
            if (result != Retcode.RetSucc) return result;
            await inventory.NotifyFixedRewards(items);
            await Trigger(MissionFinishTypeEnum.SwordTrainingFinishNewStoryLine, run.Line);
            await Player.SendPacket(SwordTrainingPackets.Unlock(Data));
        }
        else Apply();
        if (firstEnding) await Trigger(MissionFinishTypeEnum.SwordTrainingFinishNewEnding, ending);
        await Player.SendPacket(SwordTrainingPackets.Settle(run, ending, items));
        return Retcode.RetSucc;
    }

    public ValueTask<Retcode> MarkViewed()
    {
        if (Data.Endings.Count == 0) return ValueTask.FromResult(Retcode.RetSwordTrainingEndingNotFinish);
        Data.Viewed = true;
        return ValueTask.FromResult(Retcode.RetSucc);
    }

    private async ValueTask CheckStats()
    {
        await Trigger(MissionFinishTypeEnum.SwordTrainingStatusValue);
        await Trigger(MissionFinishTypeEnum.SwordTrainingMoodValue);
    }

    private async ValueTask Trigger(MissionFinishTypeEnum type, int value = 0)
    {
        if (Player.MissionManager is { } missions) await missions.TriggerCountEvent(type, 1, value);
    }
}
