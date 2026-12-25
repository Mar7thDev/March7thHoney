using March7thHoney.Data;
using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

/// <summary>
///     GroupPropertyValue read from the saved value of the property, whatever scene the player is in. That "IgnoreVerse"
///     means this is an assumption: the server keeps a single value per property, and the client does not evaluate the
///     type itself.
/// </summary>
[MissionFinishType(MissionFinishTypeEnum.GroupPropertyValueIgnoreVerse)]
public class MissionHandlerGroupPropertyValueIgnoreVerse : MissionFinishTypeHandler
{
    public override async ValueTask HandleMissionFinishType(PlayerInstance player, SubMissionInfo info, object? arg)
    {
        if (GetSavedProperty(player, info.LevelFloorID, info.ParamInt1, info.ParamStr1) == info.ParamInt2)
            await player.MissionManager!.FinishSubMission(info.ID);
    }

    public override async ValueTask HandleQuestFinishType(PlayerInstance player, QuestDataExcel quest,
        FinishWayExcel excel, object? arg)
    {
        if (GetSavedProperty(player, excel.MazeFloorID, excel.ParamInt1, excel.ParamStr1) == excel.ParamInt2)
            await player.QuestManager!.AddQuestProgress(quest.QuestID, 1);
    }

    // Null when the floor does not declare the property, so an absent one never equals an expected 0.
    private static int? GetSavedProperty(PlayerInstance player, int floorId, int groupId, string name)
    {
        if (player.SceneData?.GroupPropertyData.GetValueOrDefault(floorId)?.GetValueOrDefault(groupId) is { } saved &&
            saved.TryGetValue(name, out var value))
            return value;

        return GameData.GetFloorInfo(floorId)?.Groups.GetValueOrDefault(groupId)?.GroupPropertyMap.Values
            .FirstOrDefault(x => x.Name == name)?.DefaultValue;
    }
}

/// <summary>The FloorSavedValue handler already reads the saved value from any scene.</summary>
[MissionFinishType(MissionFinishTypeEnum.FloorSavedValueIgnoreVerse)]
public class MissionHandlerFloorSavedValueIgnoreVerse : MissionHandlerFloorSavedValue;
