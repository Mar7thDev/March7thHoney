using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.MatchThree;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

/// <summary>The steps read the save, so a level won or a bird perched before the step was accepted still counts.</summary>
public abstract class MissionHandlerMatchThree : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.GetComponentOrDefault<MatchThreeManager>() is not { } match ||
            player.MissionManager is not { } missions) return;
        switch (info.FinishType)
        {
            case MissionFinishTypeEnum.MatchThreeFinishLevel when match.HasFinished(info.ParamInt1):
            // ParamInt2 is the perch and ParamInt3 the bird.
            case MissionFinishTypeEnum.MatchThreeBirdPos
                when match.Data.Birds.GetValueOrDefault(info.ParamInt3) == info.ParamInt2:
                await missions.FinishSubMission(info.ID);
                break;
            case MissionFinishTypeEnum.MatchThreeV2FinishSomeSpecificLevels:
                var won = info.ParamIntList?.Count(match.Data.FinishedV2Levels.Contains) ?? 0;
                if (won >= info.Progress) await missions.FinishSubMission(info.ID);
                else if (won > 0 && won != missions.GetMissionProgress(info.ID))
                    await missions.SetMissionProgress(info.ID, won);
                break;
        }
    }

    public override ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg) => ValueTask.CompletedTask;
}

[MissionFinishType(MissionFinishTypeEnum.MatchThreeFinishLevel)]
public sealed class MissionHandlerMatchThreeFinishLevel : MissionHandlerMatchThree;

[MissionFinishType(MissionFinishTypeEnum.MatchThreeBirdPos)]
public sealed class MissionHandlerMatchThreeBirdPos : MissionHandlerMatchThree;

[MissionFinishType(MissionFinishTypeEnum.MatchThreeV2FinishSomeSpecificLevels)]
public sealed class MissionHandlerMatchThreeV2FinishLevels : MissionHandlerMatchThree;
