using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Scene;

namespace March7thHoney.GameServer.Game.Mission;

/// <summary>Only objectives already active on the source map may consume a successful departure.</summary>
internal sealed record SceneDeparture(int Plane, int Floor, int DestinationPlane, int DestinationFloor,
    HashSet<int> Objectives);

public partial class MissionManager
{
    internal SceneDeparture? CaptureDeparture(SceneInstance? source, int plane, int floor)
    {
        if (!Enabled || source == null || source.PlaneId == plane && source.FloorId == floor) return null;
        var pending = GetRunningSubMissionList().Where(step => step.FinishType switch
        {
            MissionFinishTypeEnum.LeavePlane => source.PlaneId != plane && step.ParamInt1 == source.PlaneId,
            MissionFinishTypeEnum.LeaveFloor => source.FloorId != floor && step.ParamInt1 == source.PlaneId &&
                                                step.ParamInt2 == source.FloorId,
            _ => false
        }).Select(step => step.ID).ToHashSet();
        return pending.Count == 0 ? null : new SceneDeparture(source.PlaneId, source.FloorId, plane, floor, pending);
    }

    internal async ValueTask CompleteDeparture(SceneDeparture departure)
    {
        if (departure.Floor != departure.DestinationFloor)
            await HandleFinishType(MissionFinishTypeEnum.LeaveFloor, departure, pushQuest: false);
        if (departure.Plane != departure.DestinationPlane)
            await HandleFinishType(MissionFinishTypeEnum.LeavePlane, departure, pushQuest: false);
    }
}
