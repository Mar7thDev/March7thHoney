using March7thHoney.Data;
using March7thHoney.Enums.Mission;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Mission;

public partial class MissionManager
{
    private static readonly (string Key, int SubId)[] TrainChartSwitches =
    [
        ("FSV_StarMapPropState", 106500203), ("FSV_StarMapState", 106500723)
    ];

    private readonly SemaphoreSlim _worldUnlock = new(1, 1);

    /// <summary>
    ///     WorldEarlyUnlockData.RequestEarlyUnlock names the selected world. The client's existing progress
    ///     checks read the opening main mission, so no independent "world complete" flag is needed.
    /// </summary>
    public async ValueTask<Retcode> UnlockWorld(uint worldId)
    {
        // OSBETAWin4.8.51 WorldUnlockConfig.InitMainMissionList. Both Planarcadia destinations have
        // the same starting mission. Neither one grants the later mission at the end of the preview.
        var mainId = worldId switch
        {
            401 => 1030101,
            501 => 1040101,
            601 or 602 => 1054008,
            701 => 1065000,
            _ => 0
        };
        if (mainId == 0) return Retcode.RetReqParaInvalid;
        if (!Enabled) return Retcode.RetSucc;

        await _worldUnlock.WaitAsync();
        try
        {
            if (GetMainMissionStatus(mainId) is MissionPhaseEnum.Accept or MissionPhaseEnum.Finish)
                return Retcode.RetSucc;
            // ConstValueCommon.WorldUnlock_System_UnlockID, checked by the client before offering the button.
            if (Player.QuestManager?.FuncUnlockChecker.GetUnlockStatus(10009) != true)
                return Retcode.RetFuncCheckFailed;
            if (!GameData.MainMissionData.TryGetValue(mainId, out var main) ||
                main.MissionInfo.StartSubMissionList.Count == 0 ||
                main.MissionInfo.StartSubMissionList.Any(id => !GameData.SubMissionInfoData.ContainsKey(id)))
                return Retcode.RetMissionNotExist;
            if (!IsMainMissionScheduled(mainId)) return Retcode.RetCommonActivityNotOpen;

            await AcceptMainMission(mainId);
            if (GetMainMissionStatus(mainId) is not (MissionPhaseEnum.Accept or MissionPhaseEnum.Finish))
                return Retcode.RetFail;
            MarkDirty();
            return Retcode.RetSucc;
        }
        finally
        {
            _worldUnlock.Release();
        }
    }

    /// <summary>
    ///     TrainExteriorConfig supplies the world 701 destinations. MazeFloorUnlock names the main or
    ///     sub-mission that opens each one. The pending jump itself must also be accepted when its own
    ///     completion is the unlock condition.
    /// </summary>
    public bool CanParkTrain(int floorId)
    {
        var (mainId, subId) = floorId switch
        {
            10601001 => (1065002, 106500203),
            20601001 => (1065008, 106500801),
            20602001 or 20609001 or 20609002 or 20609003 => (1065003, 106500351),
            20609005 => (1065007, 106500701),
            _ => (0, 0)
        };
        if (mainId == 0) return false;
        if (!Enabled || GetMainMissionStatus(mainId) == MissionPhaseEnum.Finish ||
            GetSubMissionStatus(subId) == MissionPhaseEnum.Finish) return true;
        return GetRunningSubMissionList().Any(step => step.FinishType == MissionFinishTypeEnum.StarRoadJump &&
            (step.ParamInt1 != 0 ? step.ParamInt1 : step.ParamIntList?.FirstOrDefault()) == floorId);
    }
}
