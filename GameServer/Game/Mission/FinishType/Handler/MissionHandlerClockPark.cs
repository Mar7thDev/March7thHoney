using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.ClockPark;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

public abstract class MissionHandlerClockPark : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.GetComponentOrDefault<ClockParkManager>() is not { } studio ||
            player.MissionManager is not { } missions || info.Progress <= 0) return;
        var value = studio.ObjectiveProgress(info.FinishType, info.ParamInt1, info.ParamInt2, info.ParamInt3,
            info.ParamIntList, info.Progress);
        if (value >= info.Progress) await missions.FinishSubMission(info.ID);
        else if (value > missions.GetMissionProgress(info.ID)) await missions.SetMissionProgress(info.ID, value);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (player.GetComponentOrDefault<ClockParkManager>() is not { } studio ||
            player.QuestManager is not { } quests || excel.Progress <= 0) return;
        var value = studio.ObjectiveProgress(excel.FinishType, excel.ParamInt1, excel.ParamInt2, excel.ParamInt3,
            excel.ParamIntList, excel.Progress);
        if (value > 0) await quests.UpdateQuestProgress(quest.QuestID, value);
    }
}

[MissionFinishType(MissionFinishTypeEnum.ClockParkProgress)]
public sealed class MissionHandlerClockParkProgress : MissionHandlerClockPark;

[MissionFinishType(MissionFinishTypeEnum.ClockParkReachEndingNum)]
public sealed class MissionHandlerClockParkReachEndingNum : MissionHandlerClockPark;

[MissionFinishType(MissionFinishTypeEnum.ClockParkReachSpecificEnding)]
public sealed class MissionHandlerClockParkReachSpecificEnding : MissionHandlerClockPark;

[MissionFinishType(MissionFinishTypeEnum.ClockParkReachAttribute)]
public sealed class MissionHandlerClockParkReachAttribute : MissionHandlerClockPark;

[MissionFinishType(MissionFinishTypeEnum.ClockParkReachEndlessScore)]
public sealed class MissionHandlerClockParkReachEndlessScore : MissionHandlerClockPark;

[MissionFinishType(MissionFinishTypeEnum.ClockParkEnterChapterList)]
public sealed class MissionHandlerClockParkEnterChapterList : MissionHandlerClockPark;

[MissionFinishType(MissionFinishTypeEnum.ClockParkGetSameDice)]
public sealed class MissionHandlerClockParkGetSameDice : MissionHandlerClockPark;

[MissionFinishType(MissionFinishTypeEnum.ClockParkPassCheckpointExactly)]
public sealed class MissionHandlerClockParkPassCheckpointExactly : MissionHandlerClockPark;
