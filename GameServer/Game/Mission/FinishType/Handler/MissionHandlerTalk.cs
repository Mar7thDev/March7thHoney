using March7thHoney.Data;
using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

[MissionFinishType(MissionFinishTypeEnum.Talk)]
public sealed class MissionHandlerTalk : MissionFinishTypeHandler
{
    // The mirror in Fleeting Lights has one dialogue graph (401010506) and a second, graphless
    // listener (401013401) that unlocks Forgotten Hall. Only the source accepts a client report.
    internal static int TalkSource(SubMissionInfo info)
    {
        const string prefix = "Mission_";
        if (info.TakeType != SubMissionTakeTypeEnum.Auto || !string.IsNullOrEmpty(info.MissionJsonPath) ||
            info.FinishType != MissionFinishTypeEnum.Talk || string.IsNullOrEmpty(info.ParamStr1) ||
            !info.ParamStr1.StartsWith(prefix, StringComparison.Ordinal) ||
            !int.TryParse(info.ParamStr1.AsSpan(prefix.Length), out var id) || id == info.ID ||
            GameData.SubMissionInfoData.GetValueOrDefault(id)?.SubMissionInfo is not
                { FinishType: MissionFinishTypeEnum.Talk, MissionJsonPath.Length: > 0 } source ||
            source.ParamStr1 != info.ParamStr1) return 0;
        return id;
    }

    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        var source = TalkSource(info);
        if (source != 0 && player.MissionManager is { } missions &&
            missions.GetSubMissionStatus(source) == MissionPhaseEnum.Finish &&
            missions.GetSubMissionStatus(info.ID) == MissionPhaseEnum.Accept)
            await missions.FinishSubMission(info.ID);
    }

    // Quest talks are event-based and are resolved in HandleTalkStr.
    public override ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest, FinishWayExcel excel,
        object? arg) => ValueTask.CompletedTask;
}
