using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.TrackPhoto;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Player.Components;
using March7thHoney.GameServer.Game.Scene;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Activity.TrackPhoto;

/// <summary>
///     A camera stage runs inside a temporary raid. The saved data holds only high scores. The live entity
///     numbers, attempt and return scene belong to the current connection.
/// </summary>
public sealed partial class TrackPhotoManager(PlayerInstance player) : BasePlayerComponent(player)
{
    private readonly Lock _stateLock = new();
    private uint _nextSerial;
    private Run? _raid;

    private sealed record Run(TrackPhotoStageConfig Stage, SceneInstance World, RaidSceneData Scene,
        Dictionary<uint, TrackPhotoTargetConfig> Targets)
    {
        public uint Serial { get; set; }
        public bool Active { get; set; }
        public bool Settling { get; set; }
    }

    private PlayerTrackPhotoData Data { get; } =
        DatabaseHelper.Instance!.GetInstanceOrCreateNew<PlayerTrackPhotoData>(player.Uid);

    private static TrackPhotoConfig Config => GameData.TrackPhotoConfig;

    private Run? Current => _raid != null && ReferenceEquals(Player.SceneInstance, _raid.World) ? _raid : null;

    private bool IsAvailable(TrackPhotoStageConfig stage)
    {
        var now = ServerTimeProvider.GetServerUnixSec(Player.Data);
        return GameData.ActivityConfig.ScheduleData.Any(row => row.ActivityId == stage.ActivityModuleID &&
                   row.BeginTime <= now && now <= row.EndTime) &&
               (stage.UnlockSubMissionID == 0 ||
                Player.MissionManager?.GetSubMissionStatus(stage.UnlockSubMissionID) == MissionPhaseEnum.Finish);
    }

    public GetTrackPhotoActivityDataScRsp GetData()
    {
        lock (_stateLock)
        {
            var result = new GetTrackPhotoActivityDataScRsp();
            foreach (var stage in Config.Stages.OrderBy(stage => stage.StageID))
                if (Data.BestScores.TryGetValue(stage.StageID, out var best))
                    result.PEDCKGNNPAJ.Add(new IFBJJJOBGHB { StageId = stage.StageID, MaxScore = best });
            return result;
        }
    }

    public StartTrackPhotoStageScRsp Start(StartTrackPhotoStageCsReq request)
    {
        lock (_stateLock)
        {
            // PhotoGraphSystem.StartTrackPhoto sends field 15 false, RestartTrackPhoto sends true.
            if (Current is not { Settling: false } run || request.StageId != run.Stage.StageID ||
                !IsAvailable(run.Stage) || request.LCPPNDPKHPH && run.Serial == 0 ||
                !request.LCPPNDPKHPH && run.Serial != 0 && !run.Active)
                return new StartTrackPhotoStageScRsp { Retcode = (uint)Retcode.RetReqParaInvalid };

            if (run.Serial == 0 || request.LCPPNDPKHPH)
            {
                _nextSerial = _nextSerial == uint.MaxValue ? 1 : _nextSerial + 1;
                run.Serial = _nextSerial;
                run.Active = true;
            }
            return new StartTrackPhotoStageScRsp { TransNo = run.Serial };
        }
    }

    public QuitTrackPhotoStageScRsp Quit(uint stageId)
    {
        lock (_stateLock)
        {
            if (Current is not { Settling: false } run || stageId != run.Stage.StageID)
                return new QuitTrackPhotoStageScRsp { Retcode = (uint)Retcode.RetReqParaInvalid };
            run.Active = false;
            return new QuitTrackPhotoStageScRsp();
        }
    }

    public async ValueTask<SettleTrackPhotoStageScRsp> Settle(SettleTrackPhotoStageCsReq request)
    {
        Run run;
        TrackPhotoSettlement settlement;
        using var hold = DatabaseHelper.HoldFlush(Player.Uid);
        lock (_stateLock)
        {
            if (Current is not { Active: true, Settling: false } current || current.Stage.StageID != request.StageId ||
                !TryScore(current, request, out var score))
                return new SettleTrackPhotoStageScRsp
                    { StageId = request.StageId, Retcode = (uint)Retcode.RetReqParaInvalid };

            run = current;
            run.Active = false;
            run.Settling = true;
            Data.BestScores[request.StageId] = Math.Max(Data.BestScores.GetValueOrDefault(request.StageId), score);
            var totalStars = Config.Stages.Sum(stage => stage.Stars(Data.BestScores.GetValueOrDefault(stage.StageID)));
            settlement = new TrackPhotoSettlement(request.StageId, score, run.Stage.Stars(score), totalStars);
            DatabaseHelper.MarkDirty(Player.Uid);
        }

        try
        {
            if (Player.MissionManager is { } missions)
            {
                await missions.HandleFinishType(MissionFinishTypeEnum.TrackPhotoSettleStageCnt, settlement, false);
                await missions.HandleFinishType(MissionFinishTypeEnum.TrackPhotoStageStarCnt, settlement);
            }

            // The result panel reads score_id as this attempt's score and resolves the count by entity id.
            var response = new SettleTrackPhotoStageScRsp { StageId = request.StageId, ScoreId = settlement.Score };
            response.PIGLHELGMIJ.AddRange(request.PIGLHELGMIJ.Select(shot => shot.Clone()));
            return response;
        }
        finally
        {
            lock (_stateLock) run.Settling = false;
        }
    }

    private static bool TryScore(Run run, SettleTrackPhotoStageCsReq request, out uint score)
    {
        score = 0;
        if (request.PIGLHELGMIJ.Count > run.Targets.Count) return false;
        var seen = new HashSet<uint>();
        foreach (var shot in request.PIGLHELGMIJ)
        {
            // ActivityTrackPhotoStageInstance skips Repeated shots. The client sends ServerEntityID and isExtra,
            // never the NPC's group-local id or its own calculated score.
            if (!seen.Add(shot.EntityId) || !run.Targets.TryGetValue(shot.EntityId, out var target) ||
                shot.ADGCOJLMGAH && target.ExtraScore == 0) return false;
            var credited = (ulong)target.Score + (shot.ADGCOJLMGAH ? target.ExtraScore : 0);
            if (credited + score > run.Stage.MaxScore) return false;
            score += (uint)credited;
        }
        return true;
    }
}

public sealed record TrackPhotoSettlement(uint StageId, uint Score, int Stars, int TotalStars);
