using March7thHoney.Data;
using March7thHoney.Database;
using March7thHoney.Enums.Mission;
using March7thHoney.Enums.Scene;
using March7thHoney.GameServer.Game.Scene.Entity;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Scene;

public partial class SceneInstance
{
    private const int CorridorGym = 43103001;
    private const int CloudfordGym = 43103002;
    private const int MineGym = 43103004;
    private readonly SemaphoreSlim _gymPress = new(1, 1);

    // Requests for the same stove can overlap while the inventory sends its sync. Check the live
    // entity, state and price under one lock and hold the periodic save through the prop transition.
    internal async ValueTask<(EntityProp? Prop, Retcode Status)> TryInteractProp(int entityId, int interaction)
    {
        if (FloorId is not (CorridorGym or CloudfordGym or MineGym))
            return (await InteractPropCore(entityId, interaction), Retcode.RetSucc);

        await _gymPress.WaitAsync();
        try
        {
            if (Player.SceneInstance != this || Entities.GetValueOrDefault(entityId) is not EntityProp prop ||
                prop.IsGmSpawned) return (null, Retcode.RetReqParaInvalid);
            if (!GameData.InteractConfigData.TryGetValue(interaction, out var config) || config.SrcState != prop.State)
                return (prop, Retcode.RetSucc);

            using var hold = DatabaseHelper.HoldFlush(Player.Uid);
            var status = await CheckGymInteraction(prop, interaction);
            if (status != Retcode.RetSucc) return (prop, status);
            return (await InteractPropCore(entityId, interaction), Retcode.RetSucc);
        }
        finally
        {
            _gymPress.Release();
        }
    }

    private bool GymPropOpen(int group, int instance) => FindProp(group, instance)?.State == PropStateEnum.Open;

    private async ValueTask<Retcode> CheckGymInteraction(EntityProp prop, int interaction)
    {
        var group = prop.GroupId;
        var instance = prop.InstId;
        var story = Player.MissionManager?.Enabled == true;
        if (FloorId == CorridorGym)
        {
            // InteractConfig 3019 costs one 149959. Only the four StoveTrigger props use it.
            // The other stoves light by contact (1010) and cannot consume an ignition charge.
            if (group == 6 && instance is 300003 or 300009 or 300011 or 300020)
            {
                if (interaction != 3019) return Retcode.RetReqParaInvalid;
                if (!story) return Retcode.RetSucc;
                return Player.InventoryManager is { } inventory && await inventory.TryRemoveItems([(149959, 1L)])
                    ? Retcode.RetSucc
                    : Retcode.RetItemNotEnough;
            }

            // The badge gate's console uses CheckItem, so 250401 stays in the bag.
            if (group == 4 && instance == 300005)
            {
                if (interaction != 3020) return Retcode.RetReqParaInvalid;
                return !story || Player.InventoryManager?.GetRemovableCount(250401) > 0
                    ? Retcode.RetSucc
                    : Retcode.RetItemNotEnough;
            }
            if (interaction is 3019 or 3020) return Retcode.RetReqParaInvalid;
            if (group == 4 && instance is 300004 or 300006 or 300008 or 300010 &&
                !CorridorDoorAvailable(instance)) return Retcode.RetMissionNotDoing;
        }

        if (FloorId == CloudfordGym && group == 7 && instance is 300001 or 300002 &&
            !GymPropOpen(17, instance)) return Retcode.RetMissionNotDoing;

        // The robot waypoint is reversible. Only the distinct FinishProp can complete an active
        // attempt. A future controller must stay untouched until its own conversation starts it.
        if (FloorId == MineGym && story)
        {
            var objective = (group, instance) switch
            {
                (10, 300006) => 801410508,
                (11, 300006) => 801410511,
                (20, 300008) => 801410513,
                (15, 300005) => 801410515,
                _ => 0
            };
            if (objective != 0 && (interaction != 1010 ||
                Player.MissionManager?.GetSubMissionStatus(objective) != MissionPhaseEnum.Accept))
                return Retcode.RetMissionNotDoing;
        }
        return Retcode.RetSucc;
    }

    private bool CorridorDoorAvailable(int instance) => instance switch
    {
        300004 => GymPropOpen(4, 300005),
        300006 => Player.MissionManager?.GetSubMissionStatus(801410230) is
            MissionPhaseEnum.Accept or MissionPhaseEnum.Finish,
        300008 => GymPropOpen(6, 300006) && GymPropOpen(6, 300023),
        300010 => GymPropOpen(6, 300020) && GymPropOpen(6, 300021),
        300012 => GymPropOpen(4, 300009) || GymPropOpen(4, 300013) ||
                  Player.MissionManager?.GetSubMissionStatus(801410223) == MissionPhaseEnum.Finish,
        _ => false
    };

    // Re-evaluate both when a source changes and on re-entry. The graph's delayed camera callbacks
    // may have been interrupted by teleporting away. A live callback can safely repeat the open.
    internal async ValueTask ApplyAetherGymLinks()
    {
        if (FloorId == CorridorGym)
        {
            foreach (var door in CorridorDoors)
                if (CorridorDoorAvailable(door)) await Open(4, door);
        }
        else if (FloorId == CloudfordGym)
        {
            // Maze_AetherDivide_Raid2CheckMission uses the same instance ids for patterns and doors.
            if (GymPropOpen(17, 300001)) await Open(7, 300001);
            if (GymPropOpen(17, 300002)) await Open(7, 300002);
        }

        async ValueTask Open(int group, int instance)
        {
            if (FindProp(group, instance) is { State: PropStateEnum.Closed } gate &&
                gate.Excel.PropStateList.Contains(PropStateEnum.Open))
                await gate.SetState(PropStateEnum.Open);
        }
    }

    private static readonly int[] CorridorDoors = [300004, 300006, 300008, 300010, 300012];
}
