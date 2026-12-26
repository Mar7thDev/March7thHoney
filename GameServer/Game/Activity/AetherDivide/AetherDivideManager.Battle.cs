using March7thHoney.Data;
using March7thHoney.Database;
using March7thHoney.Database.AetherDivide;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Battle;
using March7thHoney.GameServer.Game.Scene;
using March7thHoney.GameServer.Game.Scene.Entity;
using March7thHoney.GameServer.Server.Packet.Send.AetherDivide;
using March7thHoney.GameServer.Server.Packet.Send.Battle;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.AetherDivide;

internal sealed record AetherEncounter(BattleInstance Instance, int Duel, EntityMonster? Actor, int CaptureId,
    int FirstReward, bool Trial, List<(int Slot, AetherSpirit Spirit)> Team, uint Seed);

public sealed partial class AetherDivideManager
{
    private AetherEncounter? _encounter;

    /// <summary>
    ///     The open duel. QuitBattle drops the battle without a result; a duel left behind that way would keep every
    ///     later battle and map transfer refused until the next login.
    /// </summary>
    internal AetherEncounter? Encounter =>
        _encounter is { } match && ReferenceEquals(match.Instance, Player.BattleInstance) ? match : null;

    private static long ActorId(int floor, int group, int instance) =>
        ((long)floor << 32) | ((long)group << 20) | (uint)instance;

    internal bool Defeated(int floor, int group, int instance) =>
        Rules.Gyms.ContainsKey(floor) && State.ClearedActors.Contains(ActorId(floor, group, instance));

    internal (Retcode Result, AetherEncounter? Fight) Challenge(int id, int slot)
    {
        lock (_gate)
        {
            if (!CanManage || !CanDuel(id, true)) return (Retcode.RetReqParaInvalid, null);
            var row = Rules.Duels[id];
            return Begin(row.Event, slot, duel: id);
        }
    }

    internal (Retcode Result, AetherEncounter? Fight) Stage(int eventId)
    {
        lock (_gate)
        {
            if (!CanManage || Player.SceneInstance is not { } scene) return (Retcode.RetReqParaInvalid, null);
            var duel = Rules.Duels.FirstOrDefault(d => d.Value.Event == eventId);
            if (duel.Value != null) return Challenge(duel.Key, State.CurrentSlot);
            if (!Rules.Gyms.TryGetValue(scene.FloorId, out var gym) || !CanEnterGym(scene.EntryId))
                return (Retcode.RetReqParaInvalid, null);
            if (gym.Trainers.TryGetValue(eventId, out var reward))
                return Begin(eventId, State.CurrentSlot, firstReward: reward);
            // The standalone training simulation uses a trial party and gives no first-clear loot.
            if (scene.FloorId == 43103001 && eventId == 43103006)
                return Begin(eventId, State.CurrentSlot);
            return (Retcode.RetReqParaInvalid, null);
        }
    }

    internal (Retcode Result, AetherEncounter? Fight) Attack(StartAetherDivideSceneBattleCsReq request)
    {
        lock (_gate)
        {
            if (!CanManage || Player.SceneInstance is not { } scene ||
                !CanEnterGym(scene.EntryId) || !Rules.Gyms.TryGetValue(scene.FloorId, out var gym))
                return (Retcode.RetReqParaInvalid, null);
            var source = scene.Entities.GetValueOrDefault((int)request.AttackedByEntityId);
            var hits = request.AssistMonsterEntityIdList.Concat(
                request.AssistMonsterEntityInfo.SelectMany(group => group.EntityIdList)).Distinct().ToArray();
            EntityMonster? actor = null;
            if (source is AvatarSceneInfo && hits.Length == 1)
                actor = scene.Entities.GetValueOrDefault((int)hits[0]) as EntityMonster;
            if (source is EntityMonster ambush && hits.Any(id => scene.AvatarInfo.ContainsKey((int)id)))
                actor = ambush;
            if (actor is not { IsAlive: true, IsGmSpawned: false } ||
                !gym.Captures.TryGetValue(actor.EventId, out var spirit) ||
                Defeated(scene.FloorId, actor.GroupId, actor.InstId))
                return (Retcode.RetSceneEntityNotExist, null);
            // The first zone's lieutenant is also a mandatory defeat objective behind the badge door.
            if (actor.EventId == 43103015 && Player.MissionManager is { Enabled: true } missions &&
                missions.GetSubMissionStatus(801410210) != MissionPhaseEnum.Accept)
                return (Retcode.RetReqParaInvalid, null);
            return Begin(actor.EventId, State.CurrentSlot, actor: actor, captureId: spirit);
        }
    }

    private (Retcode, AetherEncounter?) Begin(int eventId, int slot, int duel = 0, EntityMonster? actor = null,
        int captureId = 0, int firstReward = 0)
    {
        if (Player.LineupManager?.GetCurLineup() is not { } lineup || Encounter != null ||
            !GameData.StageConfigData.TryGetValue(eventId, out var stage) || stage.MonsterList.Count == 0)
            return (Retcode.RetReqParaInvalid, null);
        var state = Reconcile();
        List<(int, AetherSpirit)> team = [];
        var trial = stage.TrialAvatarList.Count > 0;
        if (slot == 0) slot = state.CurrentSlot;
        if (!ValidSlot((uint)slot)) return (Retcode.RetAetherDivideLineupInvalid, null);
        if (trial)
        {
            foreach (var trialId in stage.TrialAvatarList)
            {
                if (!Rules.Trials.TryGetValue(trialId, out var row) || !Rules.Spirits.TryGetValue(row.Spirit, out var rule))
                    return (Retcode.RetAetherDivideLineupInvalid, null);
                team.Add((team.Count, new AetherSpirit { Id = row.Spirit, Level = row.Promotion, Energy = rule.Energy }));
            }
        }
        else
        {
            var members = state.Teams.GetValueOrDefault(slot) ?? [];
            if (members.Length > 4 || members.Count(i => Rules.Spirits.GetValueOrDefault(i)?.Elite == true) > 1 ||
                members.Where(id => id != 0).Distinct().Count() != members.Count(id => id != 0))
                return (Retcode.RetAetherDivideLineupInvalid, null);
            for (var index = 0; index < members.Length; index++)
            {
                if (members[index] == 0) continue;
                if (!state.Spirits.TryGetValue(members[index], out var spirit) || !Rules.Spirits.ContainsKey(spirit.Id))
                    return (Retcode.RetAetherDivideLineupInvalid, null);
                team.Add((index, spirit));
            }
        }
        if (team.Count == 0) return (Retcode.RetAetherDivideNoLineup, null);
        var battle = new BattleInstance(Player, lineup, [stage])
        {
            EventId = eventId, WorldLevel = Player.Data.WorldLevel,
            ActivityResultValidator = result => result.BattleId != 0 && result.StageId == eventId
        };
        if (duel != 0 && state.LastChallengeSlot != slot)
            Save(state with { LastChallengeSlot = slot });
        var encounter = new AetherEncounter(battle, duel, actor, captureId, firstReward, trial, team, (uint)Random.Shared.Next());
        _encounter = encounter;
        Player.BattleInstance = battle;
        return (Retcode.RetSucc, encounter);
    }

    private (Retcode Result, List<ItemData> Items) Win(AetherEncounter match, PVEBattleResultCsReq report)
    {
        var state = State;
        var next = state;
        var stage = match.Instance.StageId;
        if (!state.Stages.Contains(stage)) next = next with { Stages = [.. state.Stages, stage] };
        if (match.Duel != 0 && !state.Completed.Contains(match.Duel))
            next = next with { Completed = [.. state.Completed, match.Duel] };
        if (!match.Trial && report.Stt?.ECFFMBFGPOJ is { Count: > 0 } stats)
        {
            var spirits = new Dictionary<int, AetherSpirit>(state.Spirits);
            foreach (var row in stats)
            {
                if (!match.Team.Any(p => p.Spirit.Id == row.Id) || row.SpBar == null ||
                    !spirits.TryGetValue((int)row.Id, out var spirit) ||
                    !Rules.Spirits.TryGetValue(spirit.Id, out var rule)) continue;
                spirits[spirit.Id] = spirit with { Energy = (int)Math.Min((uint)rule.Energy, row.SpBar.CurSp) };
            }
            next = next with { Spirits = spirits };
        }

        if (match.Actor is { } actor)
        {
            var key = ActorId(actor.Scene.FloorId, actor.GroupId, actor.InstId);
            if (!actor.IsAlive || !ReferenceEquals(actor.Scene, Player.SceneInstance) ||
                actor.Scene.Entities.GetValueOrDefault(actor.EntityId) != actor || state.ClearedActors.Contains(key) ||
                !Rules.Spirits.TryGetValue(match.CaptureId, out var rule) ||
                Player.InventoryManager is not { } bag) return (Retcode.RetSceneEntityNotExist, []);
            next = next with { ClearedActors = [.. state.ClearedActors, key] };
            if (!state.Spirits.ContainsKey(match.CaptureId)) next = AddSpirit(next, match.CaptureId, rule);
            var rc = bag.CaptureSpirit(Data, next, rule.Item);
            return (rc, rc == Retcode.RetSucc ? [new ItemData { ItemId = rule.Item, Count = 1 }] : []);
        }

        if (match.FirstReward > 0 && !state.Stages.Contains(stage))
        {
            if (Player.InventoryManager is not { } bag) return (Retcode.RetFail, []);
            var rc = bag.CommitFixedRewards([match.FirstReward], Data, () => Data.Roster = next,
                () => Data.Roster = state, out var items);
            return (rc, items);
        }
        Save(next);
        return (Retcode.RetSucc, []);
    }

    internal async ValueTask Settle(PVEBattleResultCsReq report)
    {
        AetherEncounter? match;
        List<ItemData> items = [];
        var win = report.EndStatus == BattleEndStatus.BattleEndWin;
        var rc = Retcode.RetSucc;
        var newlyWon = false;
        lock (_gate)
        {
            match = _encounter;
            if (match == null || Player.BattleInstance != match.Instance || report.BattleId != match.Instance.BattleId ||
                report.StageId != match.Instance.StageId || Player.Data.FloorId != match.Instance.OriginFloorId)
                rc = Retcode.RetReqParaInvalid;
            else
            {
                if (win)
                {
                    newlyWon = match.Duel != 0 && !State.Completed.Contains(match.Duel);
                    (rc, items) = Win(match, report);
                }
                if (rc == Retcode.RetSucc)
                {
                    match.Instance.BattleEndStatus = report.EndStatus;
                    _encounter = null;
                    Player.BattleInstance = null;
                }
            }
        }
        if (match == null || rc != Retcode.RetSucc)
        {
            await Player.SendPacket(new PacketPVEBattleResultScRsp(rc));
            return;
        }

        if (win)
        {
            if (items.Count > 0 && Player.InventoryManager is { } inventory)
                await inventory.NotifyFixedRewards(items);
            if (match.Actor is { } actor)
            {
                await actor.Kill(false, grantLoot: false);
                await Player.SendPacket(AetherPackets.Lineup(State, 1));
            }
            if (newlyWon)
                await Player.SendPacket(BasePacket.Create(CmdIds.AetherDivideFinishChallengeScNotify,
                    new AetherDivideFinishChallengeScNotify { ChallengeId = (uint)match.Duel }));
            if (!match.Trial) await Player.SendPacket(AetherPackets.Spirits(this, State.Spirits.Values));
            await Advance();
            if (State.EndlessMission == 0 && CanEndless()) await NextOpponent(false);
        }
        await Player.SendPacket(AetherPackets.Settle(report, match, items));
    }
}
