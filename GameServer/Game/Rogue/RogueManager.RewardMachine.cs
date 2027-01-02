using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database.Inventory;
using March7thHoney.Enums.Item;
using March7thHoney.Enums.Scene;
using March7thHoney.GameServer.Game.Scene.Entity;
using March7thHoney.GameServer.Server.Packet.Send.Rogue;
using March7thHoney.GameServer.Server.Packet.Send.Scene;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Game.Rogue;

/// <summary>
///     The Immersion reward machine of Elite and Boss rooms: locked until the room's enemies are beaten, then it pays
///     Planar Ornaments for Trailblaze Power or an Immersifier, once in an Elite room and twice in a Boss room. The
///     client reads the claims left from the prop itself and closes the machine at zero. Worlds without an Immersion
///     Reward list (1 and 2) keep it locked.
/// </summary>
public partial class RogueManager
{
    public const int RewardMachinePropId = 1004;

    // ConstValueRogue: Rogue_Open_Chest_Cost_Stamina, Rogue_Open_Chest_Cost_Key, Rogue_Free_Drop_Gift_Max.
    private const int MachineStaminaCost = 40;
    private const int MachineKeyCost = 1;
    private const int MaxRewardKeys = 12;

    private static int MachineClaims(RogueRoomData room) => room.RoomType switch
    {
        RoomTypeElite => 1,
        RoomTypeBoss => 2,
        _ => 0
    };

    private static RogueRewardMachineConfig? MachineRewards(RogueInstance inst) =>
        GameData.RogueRewardMachineData.GetValueOrDefault(inst.AreaId);

    /// <summary>The claims left and the state of the current room's machine; null when it pays nothing.</summary>
    internal (int Left, PropStateEnum State)? GetRewardMachineState()
    {
        if (RogueInstance is not { } inst || inst.GetCurrentRoom() is not { } room || MachineClaims(room) == 0 ||
            MachineRewards(inst) == null) return null;
        var left = Math.Max(0, MachineClaims(room) - room.RewardsTaken);
        return (left, !room.RewardOpen ? PropStateEnum.Locked : left > 0 ? PropStateEnum.Open : PropStateEnum.Closed);
    }

    // Opens the machine once the last enemy of its room is down.
    private async ValueTask UnlockRewardMachine(RogueInstance inst, RogueRoomData room)
    {
        if (room.RewardOpen || MachineClaims(room) == 0 || MachineRewards(inst) == null ||
            Player.SceneInstance?.Entities.Values.OfType<EntityMonster>().Any(monster => monster.IsAlive) == true) return;
        room.RewardOpen = true;
        SaveRun();
        await RefreshRewardMachine();
    }

    private async ValueTask RefreshRewardMachine()
    {
        if (GetRewardMachineState() is not { } machine || Player.SceneInstance is not { } scene) return;
        foreach (var prop in scene.Entities.Values.OfType<EntityProp>()
                     .Where(prop => prop.Excel.ID == RewardMachinePropId).ToList())
        {
            prop.RogueRewardLeft = machine.Left;
            prop.State = machine.State;
            await Player.SendPacket(new PacketSceneGroupRefreshScNotify(Player, prop));
        }
    }

    /// <summary>Pays for and claims one reward of the machine; the claims left are sent before the caller's response.</summary>
    public async ValueTask<(Retcode Ret, List<ItemData> Items)> ClaimRewardMachine(int entityId, bool useStamina)
    {
        if (RogueInstance is not { Status: RogueStatus.Doing } inst || inst.GetCurrentRoom() is not { } room ||
            Player.SceneInstance?.Entities.GetValueOrDefault(entityId) is not EntityProp
            {
                Excel.ID: RewardMachinePropId
            } || GetRewardMachineState() is not { State: PropStateEnum.Open } || MachineRewards(inst) is not { } rewards)
            return (Retcode.RetFail, []);

        var relics = RollMachineRelics(rewards);
        var inventory = Player.InventoryManager!;
        if (inventory.Data.RelicItems.Count + relics.Count > GameConstants.INVENTORY_MAX_RELIC)
            return (Retcode.RetRelicExceedLimit, []);
        if (useStamina)
        {
            if (Player.Data.Stamina < MachineStaminaCost) return (Retcode.RetItemNotEnough, []);
            await Player.SpendStamina(MachineStaminaCost);
        }
        else if (RogueData.RewardKeys < MachineKeyCost ||
                 await inventory.RemoveItem((int)VirtualItemEnum.RogueRewardKey, MachineKeyCost) == null)
        {
            return (Retcode.RetItemNotEnough, []);
        }

        room.RewardsTaken++;
        SaveRun();

        List<ItemData> items = [];
        foreach (var id in relics)
            if (await inventory.AddItem(id, 1, false, level: 0) is { } relic)
                items.Add(relic);
        foreach (var (id, count) in new[]
                 {
                     ((int)VirtualItemEnum.Scoin, Random.Shared.Next(rewards.Credits[0], rewards.Credits[1] + 1)),
                     ((int)VirtualItemEnum.PlayerExp, rewards.Exp)
                 })
        {
            await inventory.AddItem(id, count, false);
            items.Add(new ItemData { ItemId = id, Count = count });
        }

        await RefreshRewardMachine();
        return (Retcode.RetSucc, items);
    }

    // The pieces one claim gives, by the area's amounts; the drop rate of the server's farming applies to them too.
    private static List<int> RollMachineRelics(RogueRewardMachineConfig rewards)
    {
        List<int> relics = [];
        for (var roll = ConfigManager.Config.ServerOption.ValidFarmingDropRate(); roll > 0; roll--)
            foreach (var (rarity, amount) in rewards.Counts.OrderByDescending(row => row.Key))
            {
                var count = amount[0];
                for (var extra = amount[0]; extra < amount[1]; extra++)
                    if (Random.Shared.Next(100) < amount[2])
                        count++;
                while (count-- > 0) relics.Add(rewards.Relics[rarity].RandomElement());
            }

        return relics;
    }

    /// <summary>Turns Trailblaze Power into Immersifiers, 40 each, up to the 12 a player can hold.</summary>
    public async ValueTask<Retcode> ExchangeRewardKeys(int count)
    {
        if (count <= 0 || count > MaxRewardKeys - RogueData.RewardKeys) return Retcode.RetFail;
        if (Player.Data.Stamina < count * MachineStaminaCost) return Retcode.RetItemNotEnough;
        await Player.SpendStamina(count * MachineStaminaCost);
        await Player.InventoryManager!.AddItem((int)VirtualItemEnum.RogueRewardKey, count, false);
        return Retcode.RetSucc;
    }

    /// <summary>Sends the Simulated Universe currencies: the run's fragments, talent points and Immersifiers.</summary>
    public async ValueTask SyncVirtualItems()
    {
        await Player.SendPacket(new PacketSyncRogueVirtualItemInfoScNotify(Player, RogueInstance?.Coin ?? 0));
    }
}
