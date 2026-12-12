using March7thHoney.Data;
using March7thHoney.Enums.Item;
using March7thHoney.Internationalization;

namespace March7thHoney.Command.Command.Cmd;

[CommandInfo("clear", "Game.Command.Clear.Desc", "Game.Command.Clear.Usage", permission: CommandPermissions.Clear)]
public class CommandClear : ICommand
{
    [CommandDefault]
    public async ValueTask ClearItem(CommandArg arg)
    {
        var player = arg.Target?.Player;
        if (player?.InventoryManager == null)
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Notice.PlayerNotFound"));
            return;
        }

        var positional = arg.Args.Where(token => !token.StartsWith('@')).ToList();
        if (positional.Count != 1 || !int.TryParse(positional[0], out var itemId) || itemId <= 0)
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Clear.Usage"));
            return;
        }

        // Check every protected catalog, not just the item table's type.
        if (GameData.AvatarConfigData.ContainsKey(itemId) || GameData.EquipmentConfigData.ContainsKey(itemId) ||
            GameData.RelicConfigData.ContainsKey(itemId) ||
            GameData.ItemConfigData.GetValueOrDefault(itemId)?.ItemMainType is
                ItemMainTypeEnum.AvatarCard or ItemMainTypeEnum.Equipment or ItemMainTypeEnum.Relic)
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Clear.ProtectedItem"));
            return;
        }

        if (!GameData.ItemConfigData.TryGetValue(itemId, out var config))
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Give.ItemNotFound"));
            return;
        }

        var result = await player.InventoryManager.ClearItemById(itemId);
        await arg.SendMsg(result.Supported
            ? I18NManager.Translate("Game.Command.Clear.ClearItem", config.Name ?? itemId.ToString(),
                itemId.ToString(), result.Count.ToString())
            : I18NManager.Translate("Game.Command.Clear.UnsupportedItem", itemId.ToString()));
    }

    [CommandMethod("equipment")]
    public async ValueTask ClearEquipment(CommandArg arg)
    {
        if (arg.Target == null)
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Notice.PlayerNotFound"));
            return;
        }

        var removeList = arg.Target.Player!.InventoryManager!.Data.EquipmentItems.Where(x => x.EquipAvatar == 0)
            .ToList();

        await arg.Target.Player!.InventoryManager!.RemoveItems(removeList.Select(x => (x.ItemId, x.Count, x.UniqueId))
            .ToList());

        await arg.SendMsg(I18NManager.Translate("Game.Command.Clear.ClearEquipment", removeList.Count.ToString()));
    }

    [CommandMethod("relic")]
    public async ValueTask ClearRelic(CommandArg arg)
    {
        if (arg.Target == null)
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Notice.PlayerNotFound"));
            return;
        }

        var removeList = arg.Target.Player!.InventoryManager!.Data.RelicItems.Where(x => x.EquipAvatar == 0).ToList();

        await arg.Target.Player!.InventoryManager!.RemoveItems(removeList.Select(x => (x.ItemId, x.Count, x.UniqueId))
            .ToList());

        await arg.SendMsg(I18NManager.Translate("Game.Command.Clear.ClearRelic", removeList.Count.ToString()));
    }
}
