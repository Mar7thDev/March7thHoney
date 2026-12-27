using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

/// <summary>The client's report of one finished dice combat stage.</summary>
public sealed record DiceCombatStageFinished(int StageId, bool IsWin);

/// <summary>
///     Finish a dice combat stage listed in ParamIntList. ParamInt1 = 1 asks for a win and ParamInt2 = 1 for a
///     defeat: mission 1054003 has one of each on stage 1002, each followed by its own talk.
/// </summary>
[MissionFinishType(MissionFinishTypeEnum.DiceCombatFinishPVEStage)]
public class MissionHandlerDiceCombatFinishPVEStage : MissionFinishTypeHandler
{
    public static bool Matches(SubMissionInfo info, DiceCombatStageFinished e) =>
        info.ParamIntList?.Contains(e.StageId) == true && e.IsWin == (info.ParamInt2 != 1);

    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (arg is DiceCombatStageFinished e && Matches(info, e))
            await player.MissionManager!.FinishSubMission(info.ID);
    }

    public override ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg) => ValueTask.CompletedTask;
}
