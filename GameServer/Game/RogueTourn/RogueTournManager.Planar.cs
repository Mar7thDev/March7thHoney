using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.RogueTourn;
using March7thHoney.Enums.Scene;
using March7thHoney.GameServer.Game.Activity;
using March7thHoney.GameServer.Game.Battle;
using March7thHoney.GameServer.Game.Inventory;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.RogueCommon;
using March7thHoney.GameServer.Game.Scene;
using March7thHoney.GameServer.Game.Scene.Entity;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.RogueTourn;

public partial class RogueTournManager
{
    private readonly SemaphoreSlim _planarGate = new(1, 1);
    private static PlanarOrnamentConfig PlanarRules => GameData.PlanarOrnaments;
    private const ExtraLineupType PlanarTeam = ExtraLineupType.LineupRelicRogue;
    internal RogueTournRunData? ArchivedRun { get; private set; }
    internal PlanarRun? CurrentPlanar => Player.SceneInstance?.GameModeType == GameModeTypeEnum.RelicRogue
        ? Data.Planar : null;

    // ArchiveData.IsExpired is false in the supplied client. It reads the season schedule for
    // display, not the old archive's EndTime (older servers wrote the settlement time there).
    private RogueTournRunData? ReadArchive(int slot)
    {
        if (slot <= 0 || ArchiveOf(slot) is not { } source ||
            !RogueRunBlob.TryLoad<RogueTournRunData>(source.Data, out var run) || run == null ||
            run.Status != RogueTournStates.RunFinished || !GameData.RogueTournAreaData.ContainsKey(run.AreaId)) return null;
        run.EnsureCollections();
        return run;
    }

    internal Retcode ChangeArchive(uint slot, string? name)
    {
        if (slot is 0 or > int.MaxValue || ArchiveOf((int)slot) is not { } source ||
            Data.Planar?.Slot == slot || name is { Length: > ArchiveNameMaxLength }) return Retcode.RetReqParaInvalid;
        if (name == null) Data.Archives.Remove(source);
        else source.Name = name;
        Save();
        return Retcode.RetSucc;
    }

    private bool ValidStage(int id, int difficulty, out PlanarStage stage) =>
        PlanarRules.TryResolve(id, difficulty, out stage) && Player.Data.WorldLevel >= stage.Level.WorldLevel &&
        GameData.StageConfigData.ContainsKey(stage.Event) && GameData.NpcMonsterDataData.ContainsKey(stage.Fight.Monster);

    private static bool HasArena()
    {
        var rules = PlanarRules;
        if (!GameData.MapEntranceData.TryGetValue(rules.Entry, out var entry) ||
            GameData.MazePlaneData.GetValueOrDefault(entry.PlaneID)?.PlaneType != PlaneTypeEnum.Rogue) return false;
        GameData.GetFloorInfo(entry.PlaneID, entry.FloorID, out var floor);
        return floor?.Groups.GetValueOrDefault(rules.MonsterGroup)?.MonsterList
            .Any(m => m.ID == rules.MonsterSlot && !m.IsDelete && !m.IsClientOnly) == true;
    }

    private PlanarRun? Team(IReadOnlyList<AvatarIdentifier> team)
    {
        var roster = Player.AvatarManager;
        if (roster == null || team.Count is 0 or > GameConstants.MAX_LINEUP_AVATAR_COUNT) return null;
        List<int> ids = [];
        var owner = 0;
        var support = 0;
        foreach (var member in team)
        {
            if (member.Id is 0 or > int.MaxValue || member.AssistUid > int.MaxValue) return null;
            var id = (int)member.Id;
            var uid = (int)member.AssistUid;
            if (uid == Player.Uid && member.AvatarType is AvatarType.AvatarFormalType or AvatarType.AvatarUpgradeAvailableType) uid = 0;
            if (uid != 0 && (owner != 0 || member.AvatarType is not (0 or AvatarType.AvatarAssistType))) return null;
            if (uid == 0 && member.AvatarType is not (0 or AvatarType.AvatarFormalType or AvatarType.AvatarUpgradeAvailableType)) return null;
            var avatar = uid == 0 ? roster.GetFormalAvatar(id) : ChallengeSupport.Resolve(Player, uid, id);
            if (avatar == null || ids.Contains(avatar.BaseAvatarId) ||
                (avatar.BaseAvatarId != id && avatar.AvatarId != id)) return null;
            ids.Add(avatar.BaseAvatarId);
            if (uid == 0) continue;
            owner = uid;
            support = avatar.BaseAvatarId;
        }
        return ids.Any(id => id != support)
            ? new PlanarRun { Team = [.. ids], SupportOwner = owner, SupportAvatar = support }
            : null;
    }

    private async ValueTask<bool> UsePlanarTeam(PlanarRun state)
    {
        if (Player.LineupManager is not { } teams || state.Team.Length == 0 ||
            state.Team.Any(id => id == state.SupportAvatar
                ? ChallengeSupport.Resolve(Player, state.SupportOwner, id) == null
                : Player.AvatarManager?.GetFormalAvatar(id) == null)) return false;
        var owned = state.Team.Where(id => id != state.SupportAvatar).ToList();
        if (!await RogueExtraLineup.Activate(Player, PlanarTeam, owned,
                new RogueLineupStart(TournLineupMp, RogueExtraLineup.HalfSp, RogueLineupRefill.RequestedFormalAvatars)))
            return false;
        if (teams.GetExtraLineup(PlanarTeam) is not { BaseAvatars: { } slots } lineup) return false;
        if (state.SupportOwner != 0)
            slots.Insert(Array.IndexOf(state.Team, state.SupportAvatar),
                new March7thHoney.Database.Lineup.LineupAvatarInfo
                    { BaseAvatarId = state.SupportAvatar, AssistUid = state.SupportOwner });
        lineup.LeaderAvatarId = owned[0];
        return teams.GetAvatarsFromCurTeam().Count == state.Team.Length;
    }

    private async ValueTask ReleasePlanarTeam()
    {
        if (Player.LineupManager is { } teams)
        {
            if (teams.Data.CurExtraLineup == (int)PlanarTeam + 10) await RogueExtraLineup.Release(Player);
            teams.Data.Lineups.Remove((int)PlanarTeam + 10);
        }
        ArchivedRun = null;
        Data.Planar = null;
        DatabaseHelper.MarkDirty(Player.Uid);
    }

    internal async ValueTask<bool> RestorePlanar()
    {
        if (Data.Planar is not { } saved) return false;
        var inside = Player.Data.EntryId == PlanarRules.Entry;
        if (inside && RunInstance == null && HasArena() && ValidStage(saved.Id, saved.Difficulty, out _) &&
            saved.Runs > 0 && saved.Runs <= PlanarRules.MaximumRuns && ReadArchive(saved.Slot) is { } run &&
            await UsePlanarTeam(saved))
        {
            ArchivedRun = run;
            return true;
        }
        await ReleasePlanarTeam();
        if (inside && !Player.TryPlaceAtEntrance(saved.ReturnEntry, saved.ReturnPosition, saved.ReturnRotation,
                PlaneTypeEnum.Rogue, PlaneTypeEnum.Raid, PlaneTypeEnum.Challenge))
            Player.TryPlaceAtEntrance(PlayerInstance.DefaultSpawnEntryId);
        return false;
    }

    internal async ValueTask<Retcode> EnterPlanar(int id, int difficulty, int slot, int runs,
        IReadOnlyList<AvatarIdentifier> team)
    {
        await _planarGate.WaitAsync();
        try
        {
            if (Player.BattleInstance != null || Data.Planar != null || RunInstance != null ||
                Player.SceneInstance is not { } source ||
                source.Excel.PlaneType is not (PlaneTypeEnum.Town or PlaneTypeEnum.Maze or PlaneTypeEnum.Train) ||
                Player.LineupManager?.GetCurLineup()?.IsExtraLineup() != false ||
                Player.StoryLineManager?.StoryLineData.CurStoryLineId > 0 ||
                Player.InventoryManager is not { } inventory) return Retcode.RetRogueStatusNotMatch;
            if (!ValidStage(id, difficulty, out var stage) || !HasArena() || ReadArchive(slot) is not { } run)
                return Retcode.RetRogueAreaInvalid;
            if (Team(team) is not { } state) return Retcode.RetReqParaInvalid;
            var price = inventory.PricePlanar(runs, false, out _, out _);
            if (price != Retcode.RetSucc) return price;
            if (Player.ActivityManager?.HasPlanarCapacity(stage, runs) != true) return Retcode.RetRelicExceedLimit;

            state.Id = id;
            state.Difficulty = difficulty;
            state.Slot = slot;
            state.Runs = runs;
            state.ReturnEntry = source.EntryId;
            state.ReturnPosition = Player.Data.Pos ?? new Position();
            state.ReturnRotation = Player.Data.Rot ?? new Position();
            if (!await UsePlanarTeam(state))
            {
                await ReleasePlanarTeam();
                return Retcode.RetLineupNotExist;
            }
            Data.Planar = state;
            ArchivedRun = run;
            var transferred = await Player.TryEnterScene(PlanarRules.Entry, 0, false);
            if (!transferred.Success || CurrentPlanar == null ||
                Player.SceneInstance?.Entities.Values.OfType<EntityMonster>().Any() != true)
            {
                await RestoreOrigin(state);
                return Retcode.RetRogueAreaInvalid;
            }
            DatabaseHelper.MarkDirty(Player.Uid);
            return Retcode.RetSucc;
        }
        finally { _planarGate.Release(); }
    }

    private async ValueTask RestoreOrigin(PlanarRun state)
    {
        await ReleasePlanarTeam();
        if (Player.TryPlaceAtEntrance(state.ReturnEntry, state.ReturnPosition, state.ReturnRotation,
                PlaneTypeEnum.Rogue, PlaneTypeEnum.Raid, PlaneTypeEnum.Challenge))
            await Player.LoadScene(Player.Data.PlaneId, Player.Data.FloorId, state.ReturnEntry, state.ReturnPosition,
                state.ReturnRotation, false);
        if (Player.SceneInstance == null || Player.SceneInstance.GameModeType == GameModeTypeEnum.RelicRogue)
            await Player.TryEnterScene(PlayerInstance.DefaultSpawnEntryId, 0, false);
    }

    internal async ValueTask<Retcode> LeavePlanar()
    {
        await _planarGate.WaitAsync();
        try
        {
            if (Player.BattleInstance != null || Data.Planar is not { } state) return Retcode.RetRogueStatusNotMatch;
            await RestoreOrigin(state);
            return Retcode.RetSucc;
        }
        finally { _planarGate.Release(); }
    }

    internal bool BindPlanarBattle(BattleInstance battle)
    {
        if (CurrentPlanar is not { } state || ArchivedRun is not { } run ||
            !ValidStage(state.Id, state.Difficulty, out var stage) ||
            battle.Lineup.LineupType != (int)PlanarTeam || battle.StageId != stage.Event ||
            battle.EntityMonsters is not [{ IsGmSpawned: false } target] || target.GroupId != PlanarRules.MonsterGroup ||
            target.InstId != PlanarRules.MonsterSlot || target.EventId != stage.Event ||
            target.MonsterData.ID != stage.Fight.Monster || Player.InventoryManager is not { } inventory ||
            inventory.PricePlanar(state.Runs, false, out _, out _) != Retcode.RetSucc)
            return false;

        state.CanRepeat = false;
        battle.EventId = stage.Event;
        battle.WorldLevel = stage.Level.WorldLevel;
        battle.Planar = state;
        battle.ActivityResultValidator = result => ReferenceEquals(CurrentPlanar, state) &&
            result.BattleId == battle.BattleId && result.StageId == stage.Event &&
            (result.Stt == null || ChallengeSupport.Matches(result.Stt, state.SupportOwner));
        foreach (var (id, level) in run.Buffs)
            battle.Buffs.Add(new MazeBuff(id, level, -1) { WaveFlag = -1 });
        return true;
    }

    internal async ValueTask<Retcode> FinishPlanar(BattleInstance battle, PVEBattleResultCsReq request)
    {
        // Recheck the identity under the same gate as a retry. No reply replay can debit the account twice.
        await _planarGate.WaitAsync();
        try
        {
            if (CurrentPlanar is not { } state || !ReferenceEquals(battle.Planar, state) ||
                !ReferenceEquals(battle, Player.BattleInstance) || state.CanRepeat ||
                !ValidStage(state.Id, state.Difficulty, out var stage) || Player.ActivityManager is not { } activity)
                return Retcode.RetRogueStatusNotMatch;
            if (request.EndStatus == BattleEndStatus.BattleEndWin)
            {
                var (result, payout) = await activity.SettlePlanar(stage, state.Runs, false);
                if (payout == null)
                {
                    // A change of balance or a full bag mid-fight cannot strand the player in a battle
                    // that has already ended on the client. Keep the boss available for a fresh attempt.
                    state.CanRepeat = true;
                    Player.BattleInstance = null;
                    DatabaseHelper.MarkDirty(Player.Uid);
                    return result;
                }
                battle.MonsterDropItems = payout.Drops;
                battle.BonusDrops.ItemList_.Add(payout.Bonus.Select(item => item.ToProto()));
            }
            state.CanRepeat = true;
            DatabaseHelper.MarkDirty(Player.Uid);
            return Retcode.RetSucc;
        }
        finally { _planarGate.Release(); }
    }

    internal async ValueTask<(Retcode Result, BattleInstance? Battle)> StartPlanarCombat(int eventId, bool repeat)
    {
        await _planarGate.WaitAsync();
        try
        {
            if (CurrentPlanar is not { } state || repeat && !state.CanRepeat || Player.BattleInstance != null ||
                !ValidStage(state.Id, state.Difficulty, out var stage) || !repeat && eventId != stage.Event ||
                Player.InventoryManager is not { } inventory || Player.SceneInstance is not { } scene ||
                Player.BattleManager is not { } battles ||
                scene.Entities.GetValueOrDefault(scene.LeaderEntityId) is not AvatarSceneInfo leader ||
                scene.Entities.Values.OfType<EntityMonster>().FirstOrDefault(m => m.IsAlive && m.EventId == stage.Event)
                    is not { } monster)
                return (Retcode.RetRogueStatusNotMatch, null);
            var rc = inventory.PricePlanar(state.Runs, false, out _, out _);
            if (rc != Retcode.RetSucc) return (rc, null);
            if (Player.ActivityManager?.HasPlanarCapacity(stage, state.Runs) != true)
                return (Retcode.RetRelicExceedLimit, null);
            var battle = await battles.StartBattle(leader, [monster], false);
            return battle == null ? (Retcode.RetRogueAreaInvalid, null) : (Retcode.RetSucc, battle);
        }
        finally { _planarGate.Release(); }
    }

    internal async ValueTask<(Retcode Result, PlanarPayout? Payout)> ExtractInstantly(int id, int difficulty, int count)
    {
        await _planarGate.WaitAsync();
        try
        {
            if (Player.BattleInstance != null || Data.Planar != null || RunInstance != null ||
                Player.ActivityManager is not { } activities || !ValidStage(id, difficulty, out var stage))
                return (Retcode.RetRogueStatusNotMatch, null);
            return await activities.SettlePlanar(stage, count, true);
        }
        finally { _planarGate.Release(); }
    }
}
