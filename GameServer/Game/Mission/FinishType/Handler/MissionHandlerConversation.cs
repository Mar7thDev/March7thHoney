using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

public abstract class MissionHandlerConversation : MissionFinishTypeHandler
{
    protected abstract bool Completed(PlayerInstance player, int id);

    private int Count(PlayerInstance player, List<int>? ids) =>
        ids?.Distinct().Count(id => id > 0 && Completed(player, id)) ?? 0;

    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (player.MissionManager is not { } missions ||
            missions.GetSubMissionStatus(info.ID) != MissionPhaseEnum.Accept) return;
        var count = Count(player, info.ParamIntList);
        if (count >= Math.Max(1, info.Progress)) await missions.FinishSubMission(info.ID);
        else if (missions.GetMissionProgress(info.ID) != count) await missions.SetMissionProgress(info.ID, count);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (player.QuestManager is { } quests)
            await quests.UpdateQuestProgress(quest.QuestID, Count(player, excel.ParamIntList));
    }
}

[MissionFinishType(MissionFinishTypeEnum.MultiMessagePerformSectionFinish)]
public sealed class MissionHandlerMultiMessagePerformSectionFinish : MissionHandlerConversation
{
    protected override bool Completed(PlayerInstance player, int id) =>
        player.MessageManager?.GetMessageSectionData(id)?.Status == MessageSectionStatus.MessageSectionFinish;
}

[MissionFinishType(MissionFinishTypeEnum.FinishFirstTalkPerformance)]
public sealed class MissionHandlerFinishFirstTalkPerformance : MissionHandlerConversation
{
    protected override bool Completed(PlayerInstance player, int id) =>
        player.MissionManager?.HasMetPerformance((uint)id) == true;
}
