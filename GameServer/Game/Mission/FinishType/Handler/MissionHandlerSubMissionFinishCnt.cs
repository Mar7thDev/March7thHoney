using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.SubMissionFinishCnt)]
public class MissionHandlerSubMissionFinishCnt : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        var finishCount = 0;
        var cancelCount = 0;
        var anyRunning = false;
        foreach (var missionId in info.ParamIntList ?? [])
            switch (player.MissionManager!.GetSubMissionStatus(missionId))
            {
                case MissionPhaseEnum.Finish:
                    finishCount++;
                    break;
                case MissionPhaseEnum.Cancel:
                    cancelCount++;
                    break;
                case MissionPhaseEnum.Accept:
                    anyRunning = true;
                    break;
            }

        // A deleted sub counts, or a list whose subs were all deleted would never finish. While another listed sub
        // is running it does not: the lists name the last step of each alternative route, and taking one route
        // deletes the other's (206500911 deletes 206500943 and opens 206500915; 424032210 deletes 424032211 and
        // opens 424032212).
        if (!anyRunning) finishCount += cancelCount;

        if (finishCount >= info.Progress) // finish count >= progress, finish mission
        {
            await player.MissionManager!.FinishSubMission(info.ID);
        }
        else // update progress
        {
            if (player.MissionManager!.GetMissionProgress(info.ID) != finishCount)
                await player.MissionManager!.SetMissionProgress(info.ID, finishCount);
        }
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        var finishCount = 0;
        foreach (var missionId in excel.ParamIntList)
        {
            var status = player.MissionManager!.GetSubMissionStatus(missionId);
            if (status == MissionPhaseEnum.Finish || status == MissionPhaseEnum.Cancel) finishCount++;
        }

        await player.QuestManager!.UpdateQuestProgress(quest.QuestID, finishCount);
    }
}
