using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.FinishMission)]
public class MissionHandlerFinishMission : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.MissionManager is not { } missions || info.ParamIntList is not { Count: > 0 } ids) return;
        // ListContain can require any N endings out of the same set, e.g. the successive training
        // objectives 802410105 through 802410113. Legacy rows without a threshold still require all.
        var count = ids.Distinct().Count(id => missions.GetMainMissionStatus(id) == MissionPhaseEnum.Finish);
        var required = info.Progress > 0 ? info.Progress : ids.Count;
        if (count >= required) await missions.FinishSubMission(info.ID);
        else if (count != missions.GetMissionProgress(info.ID)) await missions.SetMissionProgress(info.ID, count);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        var progress = 0;
        foreach (var mainMissionId in excel.ParamIntList)
            if (player.MissionManager!.GetMainMissionStatus(mainMissionId) == MissionPhaseEnum.Finish)
                progress++;

        await player.QuestManager!.UpdateQuestProgress(quest.QuestID, progress);
    }
}
