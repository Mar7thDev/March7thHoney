using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Item;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

/// <summary>One synthesis request that produced an item.</summary>
public sealed record ItemComposed(ItemSubTypeEnum SubType, ItemMainTypeEnum MainType);

/// <summary>One use of an item.</summary>
public sealed record ItemUsed(ItemSubTypeEnum SubType);

/// <summary>Raised once per won battle that the player opened by attacking an enemy weakness.</summary>
[MissionFinishType(MissionFinishTypeEnum.ExcellentEnterBattleAndWin)]
public class MissionHandlerExcellentEnterBattleAndWin : MissionCountEventHandler
{
    protected override MissionFinishTypeEnum FinishType => MissionFinishTypeEnum.ExcellentEnterBattleAndWin;
}

/// <summary>Raised per photo the client reports.</summary>
[MissionFinishType(MissionFinishTypeEnum.TakePictureCnt)]
public class MissionHandlerTakePictureCnt : MissionCountEventHandler
{
    protected override MissionFinishTypeEnum FinishType => MissionFinishTypeEnum.TakePictureCnt;
}

/// <summary>
///     Synthesize something of a listed kind. The codes are item sub types; the task titles also use 601 for any
///     material and 9 for consumables.
/// </summary>
[MissionFinishType(MissionFinishTypeEnum.ItemCompose)]
public class MissionHandlerItemCompose : MissionFinishTypeHandler
{
    public static bool Matches(List<int>? kinds, ItemComposed e) =>
        kinds != null && kinds.Any(kind => kind == (int)e.SubType ||
                                           kind == (int)ItemSubTypeEnum.Material && e.MainType == ItemMainTypeEnum.Material ||
                                           kind == 9 && e.SubType == ItemSubTypeEnum.Food);

    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (arg is not ItemComposed e || !Matches(info.ParamIntList, e)) return;
        var mission = player.MissionManager!;
        await mission.AddMissionProgress(info.ID, 1);
        if (mission.GetMissionProgress(info.ID) >= Math.Max(info.Progress, 1)) await mission.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (arg is ItemComposed e && Matches(excel.ParamIntList, e))
            await player.QuestManager!.AddQuestProgress(quest.QuestID, 1);
    }
}

/// <summary>Use an item of the sub type in ParamInt1 (the task titles also use 9 for consumables).</summary>
[MissionFinishType(MissionFinishTypeEnum.UseItemWithType)]
public class MissionHandlerUseItemWithType : MissionFinishTypeHandler
{
    public static bool Matches(int kind, ItemUsed e) =>
        kind == (int)e.SubType || kind == 9 && e.SubType == ItemSubTypeEnum.Food;

    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (arg is not ItemUsed e || !Matches(info.ParamInt1, e)) return;
        var mission = player.MissionManager!;
        await mission.AddMissionProgress(info.ID, 1);
        if (mission.GetMissionProgress(info.ID) >= Math.Max(info.Progress, 1)) await mission.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (arg is ItemUsed e && Matches(excel.ParamInt1, e))
            await player.QuestManager!.AddQuestProgress(quest.QuestID, 1);
    }
}
