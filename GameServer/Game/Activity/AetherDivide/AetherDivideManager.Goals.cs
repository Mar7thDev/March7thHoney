using March7thHoney.Data;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.Kcp;
using March7thHoney.Proto;
using Goal = March7thHoney.Enums.Mission.MissionFinishTypeEnum;

namespace March7thHoney.GameServer.Game.Activity.AetherDivide;

public sealed partial class AetherDivideManager
{
    private static readonly Goal[] Goals =
    [
        Goal.AetherDivideCollectSpiritType, Goal.AetherDivideCollectSpiritId, Goal.AetherDivideTrainerLevel,
        Goal.AetherDivideCollectPassiveSkillType, Goal.AetherDivideSpiritLevel, Goal.AetherDivideFinishHyperlinkDuel,
        Goal.AetherDivideCertainFinishHyperlinkDuel, Goal.StageWinList
    ];

    public int Progress(Goal type, int value, List<int>? ids)
    {
        if (!_data.IsValueCreated) return 0;
        var state = State;
        return type switch
        {
            Goal.AetherDivideCollectSpiritType => state.Spirits.Count,
            Goal.AetherDivideCollectSpiritId => ids?.Distinct().Count(state.Spirits.ContainsKey) ?? 0,
            Goal.AetherDivideCollectPassiveSkillType => state.KnownChips.Length,
            Goal.AetherDivideTrainerLevel => TrainerLevel >= value ? 1 : 0,
            Goal.AetherDivideSpiritLevel => state.Spirits.Values.Count(s => s.Level >= value),
            Goal.AetherDivideFinishHyperlinkDuel => state.Completed.Count(id => IsMatch(id) &&
                Rules.Duels.TryGetValue(id, out var row) && (value == 0 || row.Rank == value)),
            Goal.AetherDivideCertainFinishHyperlinkDuel => state.Completed.Contains(value) ? 1 : 0,
            Goal.StageWinList => ids?.Intersect(state.Stages).Count() ?? 0,
            _ => 0
        };
    }

    internal async ValueTask Advance()
    {
        if (Player.MissionManager is not { } missions) return;
        foreach (var goal in Goals) await missions.HandleFinishType(goal, null, false);
        if (Player.QuestManager is { } quests) await quests.SyncQuest();
    }

    private bool RankDone(int rank) => Rules.Duels.Where(p => IsMatch(p.Key) && p.Value.Rank == rank)
        .Select(p => p.Key).ToArray() is { Length: > 0 } ids && ids.All(State.Completed.Contains);

    private bool CanEndless() => Finished(8014106) && RankDone(5);

    private bool CanDuel(int id, bool checkObjective)
    {
        if (!Open || !Rules.Duels.TryGetValue(id, out var duel) || Player.MissionManager is not { } missions) return false;
        if (duel.Objective != 0)
            return (Player.SceneInstance?.FloorId == duel.Floor &&
                    (!missions.Enabled || missions.GetSubMissionStatus(duel.Objective) == MissionPhaseEnum.Accept)) ||
                   !checkObjective && Done(duel.Objective);
        if (IsEndless(id)) return CanEndless() && duel.Mission == State.EndlessMission;
        if (!IsMatch(id) || !Finished(8014102) || duel.Rank == 5 && !Finished(8014106) ||
            duel.Rank > 1 && !RankDone(duel.Rank - 1)) return false;
        return !checkObjective || !missions.Enabled ||
               missions.GetMainMissionStatus(duel.Mission) is MissionPhaseEnum.Accept or MissionPhaseEnum.Finish;
    }

    public async ValueTask<Retcode> NextOpponent(bool refresh)
    {
        int selected;
        lock (_gate)
        {
            if (!CanManage || !CanEndless()) return Retcode.RetReqParaInvalid;
            var previous = State.EndlessMission;
            if (!refresh && previous != 0) return Retcode.RetSucc;
            var options = Rules.Duels.Where(p => IsEndless(p.Key) && p.Value.Mission != previous)
                .OrderBy(p => State.Completed.Contains(p.Key)).ThenBy(p => p.Key).ToList();
            if (options.Count == 0) return Retcode.RetReqParaInvalid;
            selected = options[0].Value.Mission;
            Save(State with { EndlessMission = selected });
        }
        if (Player.MissionManager is { Enabled: true } missions &&
            missions.GetMainMissionStatus(selected) == MissionPhaseEnum.None)
            await missions.AcceptMainMission(selected);
        await Player.SendPacket(BasePacket.Create(CmdIds.AetherDivideRefreshEndlessScNotify,
            new AetherDivideRefreshEndlessScNotify { JAOAHONIBJI = (uint)selected }));
        return Retcode.RetSucc;
    }

    public async ValueTask<(Retcode Result, List<ItemData> Items)> Claim(int id)
    {
        List<ItemData> items;
        lock (_gate)
        {
            var state = State;
            if (!CanManage || !IsMatch(id) || !Rules.Duels.TryGetValue(id, out var duel) ||
                !state.Completed.Contains(id) || !GameData.RewardDataData.ContainsKey(duel.Reward) ||
                Player.InventoryManager is not { } inventory) return (Retcode.RetQuestNotFinish, []);
            if (state.Claimed.Contains(id)) return (Retcode.RetQuestRewardAlreadyTaken, []);
            var next = state with { Claimed = [.. state.Claimed, id] };
            var rc = inventory.CommitFixedRewards([duel.Reward], Data,
                () => Data.Roster = next, () => Data.Roster = state, out items);
            if (rc != Retcode.RetSucc) return (rc, []);
        }
        if (Player.InventoryManager is { } bag) await bag.NotifyFixedRewards(items);
        foreach (var item in items) await Obtained(item.ItemId);
        return (Retcode.RetSucc, items);
    }
}
