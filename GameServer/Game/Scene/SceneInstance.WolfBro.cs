using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Scene;
using March7thHoney.Enums.Mission;
using March7thHoney.Enums.Scene;
using March7thHoney.GameServer.Game.Scene.Entity;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Scene;

public partial class SceneInstance
{
    internal SemaphoreSlim BoardRequests { get; } = new(1, 1);

    internal readonly record struct BoardReply(Retcode Code, GGHOBPBFFOB? Game = null);
    private static readonly BoardReply InvalidBoard = new(Retcode.RetReqParaInvalid);

    private bool IsLoadedBoard(uint id, out WolfBroRule rule)
    {
        if (GameData.SceneGroupStates.WolfBro.TryGetValue(id, out var board) &&
            FloorId == board.Floor && Groups.Contains(board.Control) &&
            FloorInfo?.Groups.ContainsKey(board.Control) == true)
        {
            rule = board;
            return true;
        }

        rule = new WolfBroRule();
        return false;
    }

    internal BoardReply OpenHanu(uint id, MotionInfo? anchor = null, GroupStateInfo? control = null)
    {
        if (Player.SceneData is not { } scene || !IsLoadedBoard(id, out var rule)) return InvalidBoard;
        if (control != null && (control.GroupId != rule.Control || control.GroupState != 1 ||
                control.GMEHAMCHJBK != 0 || control.EntryId != 0 && control.EntryId != EntryId)) return InvalidBoard;
        var current = GetGroupState(rule.Control);
        if (current == 0)
        {
            if (control == null) return InvalidBoard;
            var start = control.Clone();
            start.EntryId = (uint)EntryId;
            if (ChangeGroupState(start, out _) != Retcode.RetSucc) return InvalidBoard;
        }
        else if (current is not (1 or 2)) return InvalidBoard;

        // WolfBroPuzzleBoard.StartPuzzle requests GetGameData on an already initialized control
        // group. A first visit on a legacy save may therefore lack a separate Start command.
        if (!scene.WolfBroGames.TryGetValue(id, out var game) || game.Floor != FloorId)
        {
            scene.WolfBroGames[id] = game = new WolfBroGame
            {
                Floor = FloorId,
                Transaction = Guid.NewGuid().ToString("N"),
                Pos = anchor?.Pos is { } pos ? new Position(pos) : new Position(Player.Data.Pos ?? new Position()),
                Rot = anchor?.Rot is { } rot ? new Position(rot) : new Position(Player.Data.Rot ?? new Position())
            };
        }
        if (!game.Playing)
        {
            game.Playing = true;
            DatabaseHelper.MarkDirty(Player.Uid);
        }
        return Snapshot(id, game);
    }

    internal BoardReply SaveHanu(uint id, MotionInfo? motion)
    {
        if (motion?.Pos == null || !IsLoadedBoard(id, out _) ||
            Player.SceneData?.WolfBroGames.GetValueOrDefault(id) is not { Playing: true } game) return InvalidBoard;
        game.Pos = new Position(motion.Pos);
        game.Rot = motion.Rot == null ? new Position() : new Position(motion.Rot);
        game.Archive = game.Current.Copy();
        DatabaseHelper.MarkDirty(Player.Uid);
        return Snapshot(id, game);
    }

    internal BoardReply RestoreHanu(uint id)
    {
        if (!IsLoadedBoard(id, out _) ||
            Player.SceneData?.WolfBroGames.GetValueOrDefault(id) is not { Playing: true } game) return InvalidBoard;
        // Checkpoints are local to the fake avatar. The actual party must not teleport on a restore.
        game.Current = game.Archive.Copy();
        DatabaseHelper.MarkDirty(Player.Uid);
        return Snapshot(id, game);
    }

    internal BoardReply QuitHanu(uint id)
    {
        if (!IsLoadedBoard(id, out var rule) ||
            Player.SceneData?.WolfBroGames.GetValueOrDefault(id) is not { Playing: true } game) return InvalidBoard;
        if (GetGroupState(rule.Control) == 2)
        {
            var normal = new GroupStateInfo
                { EntryId = (uint)EntryId, GroupId = (uint)rule.Control, GMEHAMCHJBK = 2, GroupState = 1 };
            if (ChangeGroupState(normal, out _) != Retcode.RetSucc) return InvalidBoard;
        }
        game.Playing = false;
        DatabaseHelper.MarkDirty(Player.Uid);
        return Snapshot(id, game);
    }

    private (uint Id, WolfBroGame Game, WolfBroRule Rule)? ActiveHanu()
    {
        if (Player.SceneData is not { } scene) return null;
        (uint Id, WolfBroGame Game, WolfBroRule Rule)? found = null;
        foreach (var (id, game) in scene.WolfBroGames)
        {
            if (!game.Playing || game.Floor != FloorId || !IsLoadedBoard(id, out var rule) ||
                GetGroupState(rule.Control) != 2) continue;
            // Projectile messages carry no board ID. Never guess between two active transformations.
            if (found != null) return null;
            found = (id, game, rule);
        }
        return found;
    }

    internal async ValueTask<BoardReply> ActivateHanu(WolfBroGameActivateBulletCsReq req)
    {
        if (ActiveHanu() is not { } board || !board.Rule.Groups.Contains((int)req.GroupId) ||
            GetEntitiesInGroup<EntityProp>((int)req.GroupId).FirstOrDefault(p => !p.IsGmSpawned &&
                p.Excel.ID == 103068 && p.InstId == req.DAKENPDMDDJ) is not { } launcher) return InvalidBoard;
        if (board.Id == 16 && Player.MissionManager is { Enabled: true } missions &&
            missions.GetSubMissionStatus(802212122) is not (MissionPhaseEnum.Accept or MissionPhaseEnum.Finish))
            return InvalidBoard;
        var ammo = board.Game.Current;
        ammo.Activated = true;
        // Returning to the launcher with no ammo grants a single round. Repeated activations do not stack.
        if (ammo.Count == 0) ammo.Count = 1;
        DatabaseHelper.MarkDirty(Player.Uid);
        await launcher.SetState(PropStateEnum.Open);
        if (Player.MissionManager is { } manager) await manager.OnPlayerInteractWithProp();
        return Snapshot(board.Id, board.Game);
    }

    internal async ValueTask<BoardReply> PickUpHanu(Vector? position)
    {
        if (position == null || ActiveHanu() is not { } board || !board.Game.Current.Activated) return InvalidBoard;
        var ammo = board.Game.Current;
        var limit = GameData.SceneGroupStates.AmmoLimit;
        var index = ammo.Drops.FindIndex(p => p.X == position.X && p.Y == position.Y && p.Z == position.Z);
        if (index < 0 || ammo.Count >= limit) return InvalidBoard;
        ammo.Drops.RemoveAt(index);
        ammo.Count++;
        DatabaseHelper.MarkDirty(Player.Uid);
        if (ammo.Count == limit && Player.MissionManager is { } missions)
            await missions.HandleFinishType(MissionFinishTypeEnum.WolfBroBulletCntReachMax, ammo.Count);
        return Snapshot(board.Id, board.Game);
    }

    internal async ValueTask<BoardReply> FireHanu(IList<uint> targets, bool explosion)
    {
        if (ActiveHanu() is not { } board || !board.Game.Current.Activated || Player.BattleInstance != null)
            return InvalidBoard;
        var ammo = board.Game.Current;
        if ((!explosion && ammo.Count == 0) || (explosion && targets.Count == 0) ||
            targets.Count > Entities.Count || targets.Distinct().Count() != targets.Count) return InvalidBoard;

        // The board sends server entity IDs, never monster template IDs. Validate the entire hit
        // list first so one cross-group target cannot partially consume ammo or remove an enemy.
        List<EntityMonster> enemies = [];
        foreach (var target in targets)
        {
            if (Entities.GetValueOrDefault((int)target) is not EntityMonster { IsAlive: true, IsGmSpawned: false } enemy ||
                enemy.Scene != this || !board.Rule.MonsterGroups.Contains(enemy.GroupId) ||
                FloorInfo?.Groups.GetValueOrDefault(enemy.GroupId)?.MonsterList.Any(m => m.ID == enemy.InstId) != true)
                return InvalidBoard;
            enemies.Add(enemy);
        }

        if (!explosion) ammo.Count--;
        foreach (var enemy in enemies)
        {
            if (!board.Game.Defeated.TryGetValue(enemy.GroupId, out var group))
                board.Game.Defeated[enemy.GroupId] = group = [];
            if (!group.Contains(enemy.InstId)) group.Add(enemy.InstId);
            if (!ammo.Drops.Any(p => p.X == enemy.Position.X && p.Y == enemy.Position.Y && p.Z == enemy.Position.Z))
                ammo.Drops.Add(new Position(enemy.Position));
        }
        DatabaseHelper.MarkDirty(Player.Uid);
        foreach (var enemy in enemies)
            await enemy.Kill(false, grantLoot: false);
        if (enemies.Count != 0 && Player.MissionManager is { } missions)
            await missions.HandleFinishType(MissionFinishTypeEnum.WolfBroKillMonster, enemies.Count);
        return Snapshot(board.Id, board.Game);
    }

    internal bool WasDefeatedByHanu(int group, int instance) =>
        Player.SceneData?.WolfBroGames.Values.Any(game => game.Floor == FloorId &&
            game.Defeated.GetValueOrDefault(group)?.Contains(instance) == true) == true;

    internal async ValueTask OnFilmingMonsterDefeated(EntityMonster monster)
    {
        if (monster.IsGmSpawned || monster.IsAlive || monster.Scene != this || FloorId != 44305001 ||
            monster.GroupId != 12 || Player.RaidManager?.Data.CurRaidId != 44305001 ||
            Player.MissionManager?.GetSubMissionStatus(802212119) != MissionPhaseEnum.Accept ||
            GetFloorSavedValue("AllMonsterKilled") != 0 ||
            GetEntitiesInGroup<EntityMonster>(12).Any(other => other.IsAlive && !other.IsGmSpawned)) return;
        await UpdateFloorSavedValue("AllMonsterKilled", 1);
    }

    internal async ValueTask OnFilmingBoardHit(GroupStateInfo change)
    {
        if (FloorId != 44305001 || change.GroupId is < 27 or > 31 || change.GroupState != 1 ||
            Player.RaidManager?.Data.CurRaidId != 44305001 || GetFloorSavedValue("AllMonsterKilled") != 0) return;
        await UpdateFloorSavedValue($"BoardHit_0{change.GroupId - 26}", 1);
        if (GetFloorSavedValue("Ending") == 0) await UpdateFloorSavedValue("Ending", 1);
    }

    internal async ValueTask CompleteFilmingChallenge()
    {
        // The last sequence checks the five board hits and then sets LastMissionCheck. Its exported
        // SetFloorSavedValue nodes omit the parameters, but the matching saved values and goal remain.
        if (FloorId != 44305001 || Player.RaidManager?.Data.CurRaidId != 44305001 ||
            GetFloorSavedValue("AllMonsterKilled") != 1 || GetFloorSavedValue("LastMissionCheck") != 0 ||
            Player.MissionManager?.GetSubMissionStatus(802212123) != MissionPhaseEnum.Accept) return;
        for (var index = 1; index <= 5; index++)
            if (GetFloorSavedValue($"BoardHit_0{index}") == 1 && GetFloorSavedValue($"BoardHitCheck_{index}") == 0)
                await UpdateFloorSavedValue($"BoardHitCheck_{index}", 1);
        await UpdateFloorSavedValue("LastMissionCheck", 1);
    }

    private static BoardReply Snapshot(uint id, WolfBroGame game) => new(Retcode.RetSucc, new GGHOBPBFFOB
    {
        Id = id,
        Uuid = game.Transaction,
        IsBulletActivated = game.Current.Activated,
        CHCOPKAKBNO = game.Current.Count,
        PAOEJKABFEP = { game.Current.Drops.Select(pos => pos.ToProto()) },
        BBEMIGELGJC = new KDFPANILFOH
        {
            Motion = new MotionInfo { Pos = game.Pos.ToProto(), Rot = game.Rot.ToProto() },
            IsBulletActivated = game.Archive.Activated,
            CHCOPKAKBNO = game.Archive.Count,
            PAOEJKABFEP = { game.Archive.Drops.Select(pos => pos.ToProto()) }
        }
    });
}
