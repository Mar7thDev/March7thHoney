using March7thHoney.Data;
using March7thHoney.Database;
using March7thHoney.Enums.Scene;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Scene;

public partial class SceneInstance
{
    private readonly Dictionary<int, uint> _sessionGroupStates = [];

    private bool SaveGroupState(int id) =>
        Excel.PlaneType != PlaneTypeEnum.Rogue &&
        FloorInfo?.Groups.GetValueOrDefault(id)?.SaveType is SaveTypeEnum.Save or SaveTypeEnum.Permanent;

    public uint GetGroupState(int groupId)
    {
        var rule = GameData.SceneGroupStates.Find(FloorId, groupId);
        if (rule == null) return 1;
        var states = SaveGroupState(groupId)
            ? Player.SceneData?.GroupStates.GetValueOrDefault(FloorId)
            : _sessionGroupStates;
        return states?.GetValueOrDefault(groupId, rule.Initial) ?? rule.Initial;
    }

    /// <summary>
    ///     RequestGroupStateChange includes both the previous state (field 13) and its target (field 5).
    ///     The client compares both when matching its response. A duplicate after a lost reply can be
    ///     acknowledged, but cannot start a second mission transition.
    /// </summary>
    internal Retcode ChangeGroupState(GroupStateInfo request, out bool changed)
    {
        changed = false;
        if (request.EntryId == 0 || request.EntryId != EntryId || request.GroupId is 0 or > int.MaxValue)
            return Retcode.RetReqParaInvalid;
        var id = (int)request.GroupId;
        if (FloorInfo?.Groups.ContainsKey(id) != true || !Groups.Contains(id)) return Retcode.RetGroupNotExist;
        var rule = GameData.SceneGroupStates.Find(FloorId, id);
        var source = request.GMEHAMCHJBK;
        var target = request.GroupState;
        if (source == target || rule?.To.GetValueOrDefault(source)?.Contains(target) != true)
            return Retcode.RetGroupStateNotMatch;

        var current = GetGroupState(id);
        if (current == target) return Retcode.RetSucc;
        if (current != source) return Retcode.RetGroupStateNotMatch;

        if (SaveGroupState(id))
        {
            if (Player.SceneData is not { } scene) return Retcode.RetFail;
            if (!scene.GroupStates.TryGetValue(FloorId, out var state)) scene.GroupStates[FloorId] = state = [];
            state[id] = target;
            DatabaseHelper.MarkDirty(Player.Uid);
        }
        else
        {
            _sessionGroupStates[id] = target;
        }

        changed = true;
        return Retcode.RetSucc;
    }
}
