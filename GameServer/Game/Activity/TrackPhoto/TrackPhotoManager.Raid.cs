using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Enums.Scene;
using March7thHoney.GameServer.Game.Scene;
using March7thHoney.GameServer.Game.Scene.Entity;
using March7thHoney.GameServer.Server.Packet.Send.Lineup;
using March7thHoney.GameServer.Server.Packet.Send.Scene;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Activity.TrackPhoto;

public sealed partial class TrackPhotoManager
{
    private sealed class PhotoEntityLoader(SceneInstance scene) : SceneEntityLoader(scene)
    {
        public override bool PersistsPropState => false;
    }

    public static bool IsPhotoRaid(uint raidId) => raidId != 0 && Config.Stages.Any(row => row.RaidID == raidId);

    public bool InRaid
    {
        get { lock (_stateLock) return Current != null; }
    }

    public SceneInfo? GetRaidScene()
    {
        lock (_stateLock) return Current?.Scene.SceneInfo.Clone();
    }

    public LineupInfo? GetRaidLineup()
    {
        lock (_stateLock) return Current?.Scene.Lineup.Clone();
    }

    public async ValueTask<StartRaidScRsp> EnterRaid(StartRaidCsReq request)
    {
        var stage = Config.Stages.Find(row => row.RaidID == request.RaidId);
        if (stage == null || !IsAvailable(stage) || Player.SceneInstance is not { } world ||
            world.IsInstanceRunPlane || Player.BattleInstance != null || Player.RaidManager?.Data.CurRaidId > 0 ||
            Player.B51RacingManager?.GetRaidScene() != null || request.WorldLevel != 0 ||
            !GameData.MapEntranceData.TryGetValue(stage.RaidID, out var entrance) ||
            !GameData.MazePlaneData.TryGetValue(entrance.PlaneID, out var plane) || plane.PlaneType != PlaneTypeEnum.Raid)
            return new StartRaidScRsp { Retcode = (uint)Retcode.RetReqParaInvalid };

        lock (_stateLock)
        {
            if (Current is { } current) return Resume(current, request.RaidId);
        }

        // The six camera raids have no MainMissionIDList. Build the real floor without moving the saved
        // character, firing world-enter hooks or writing a permanent RaidRecord.
        var raid = new SceneInstance(Player, plane, entrance.FloorID, entrance.ID) { LastEntityId = world.LastEntityId };
        if (raid.FloorInfo is not { } floor) return new StartRaidScRsp { Retcode = (uint)Retcode.RetFail };
        var anchor = floor.GetAnchorInfo(entrance.StartGroupID != 0 ? entrance.StartGroupID : floor.StartGroupID,
            entrance.StartAnchorID != 0 ? entrance.StartAnchorID : floor.StartAnchorID);
        var lineup = Player.LineupManager?.GetCurLineup()?.ToProto();
        if (anchor == null || lineup == null || lineup.AvatarList.Count == 0 || world.AvatarInfo.Count == 0)
            return new StartRaidScRsp { Retcode = (uint)Retcode.RetFail };

        var loader = new PhotoEntityLoader(raid);
        raid.EntityLoader = loader;
        await loader.LoadEntity();
        var targets = new Dictionary<uint, TrackPhotoTargetConfig>();
        foreach (var npc in raid.Entities.Values.OfType<EntityNpc>())
            if (Config.Targets.Find(row => row.NpcTemplateID == npc.NpcId) is { } row)
                targets[(uint)npc.EntityId] = row;

        // Only the target templates contribute. Spectators on stages two and four are not photo subjects.
        if (targets.Count != stage.TotalTrashCanNum || targets.Count == 0 ||
            targets.Values.Sum(target => (long)target.Score + target.ExtraScore) != stage.MaxScore ||
            stage.StarList.Count == 0 || stage.StarList.Any(value => value == 0 || value > stage.MaxScore))
            return new StartRaidScRsp { Retcode = (uint)Retcode.RetFail };

        var scene = raid.ToProto();
        scene.SceneMissionInfo = Player.MissionManager?.BuildSceneMissionInfo(floor, raid.FloorId)
                                 ?? new MissionStatusBySceneInfo();
        var actors = scene.EntityGroupList[0].EntityList;
        foreach (var avatar in world.AvatarInfo.Values)
        {
            var actor = avatar.ToProto();
            actor.Motion = new MotionInfo { Pos = anchor.ToPositionProto().ToProto(), Rot = anchor.ToRotationProto().ToProto() };
            actors.Add(actor);
        }
        scene.LeaderEntityId = actors.Any(actor => actor.EntityId == world.LeaderEntityId)
            ? (uint)world.LeaderEntityId : actors[0].EntityId;
        lineup.IsVirtual = true;
        lineup.Name = string.Empty;
        lineup.Index = 0;
        lineup.PlaneId = scene.PlaneId;
        var snapshot = new RaidSceneData { SceneInfo = scene, Lineup = lineup, RaidId = request.RaidId };

        lock (_stateLock)
        {
            if (!ReferenceEquals(world, Player.SceneInstance))
                return new StartRaidScRsp { Retcode = (uint)Retcode.RetFail };
            if (Current is { } current) return Resume(current, request.RaidId);
            _raid = new Run(stage, world, snapshot, targets);
            return new StartRaidScRsp { Scene = snapshot.Clone() };
        }
    }

    private static StartRaidScRsp Resume(Run run, uint raidId) => run.Scene.RaidId == raidId
        ? new StartRaidScRsp { Scene = run.Scene.Clone() }
        : new StartRaidScRsp { Retcode = (uint)Retcode.RetReqParaInvalid };

    public bool HandleSceneMove(SceneEntityMoveCsReq request)
    {
        lock (_stateLock)
        {
            if (Current is not { } run) return IsPhotoRaid(request.EntryId);
            if (request.EntryId != run.Scene.SceneInfo.EntryId) return true;
            foreach (var motion in request.EntityMotionList)
            {
                var actor = run.Scene.SceneInfo.EntityGroupList[0].EntityList
                    .FirstOrDefault(entity => entity.EntityId == motion.EntityId && entity.Actor != null);
                if (actor != null && motion.Motion != null) actor.Motion = motion.Motion.Clone();
            }
            return true;
        }
    }

    public async ValueTask<LeaveRaidScRsp> LeaveRaid(uint raidId)
    {
        Run run;
        lock (_stateLock)
        {
            if (Current is not { Settling: false } current || current.Scene.RaidId != raidId)
                return new LeaveRaidScRsp { RaidId = raidId, Retcode = (uint)Retcode.RetReqParaInvalid };
            run = current;
            _raid = null;
        }

        await Player.SendPacket(new PacketVirtualLineupDestroyNotify((int)run.Scene.SceneInfo.PlaneId));
        await Player.SendPacket(new PacketEnterSceneByServerScNotify(run.World));
        return new LeaveRaidScRsp { RaidId = raidId };
    }
}
