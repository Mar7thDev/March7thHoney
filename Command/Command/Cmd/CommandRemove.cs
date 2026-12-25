using March7thHoney.Database;
using March7thHoney.Database.Avatar;
using March7thHoney.GameServer.Game.Avatar;
using March7thHoney.GameServer.Server.Packet.Send.PlayerSync;
using March7thHoney.Internationalization;

namespace March7thHoney.Command.Command.Cmd;

[CommandInfo("remove", "Game.Command.Remove.Desc", "Game.Command.Remove.Usage", ["rm"], permission: CommandPermissions.Remove)]
public class CommandRemove : ICommand
{
    [CommandMethod("0 avatar")]
    public async ValueTask RemoveAvatar(CommandArg arg)
    {
        await RemoveCharacter(arg);
    }

    [CommandMethod("0 character")]
    public ValueTask RemoveCharacter(CommandArg arg) => RemoveOwnedAvatar(arg);

    internal static async ValueTask RemoveOwnedAvatar(CommandArg arg)
    {
        if (!arg.Sender.HasPermission(CommandPermissions.Remove))
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Notice.NoPermission"));
            return;
        }
        var player = arg.Target?.Player;
        if (player?.AvatarManager == null)
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Notice.PlayerNotFound"));
            return;
        }

        if (arg.Args.Count < 2 || !int.TryParse(arg.Args[1], out var avatarId))
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Notice.InvalidArguments"));
            return;
        }

        var status = player.AvatarManager.CheckDeleteAvatar(avatarId);
        if (status == DeleteAvatarStatus.Success && !IsDryRun(arg) && HasConfirmation(arg))
            status = await player.AvatarManager.DeleteAvatar(avatarId);
        var word = I18NManager.Translate("Word.Avatar");
        await arg.SendMsg(status switch
        {
            DeleteAvatarStatus.NotFound => I18NManager.Translate("Game.Command.Remove.NotFound", word, avatarId.ToString()),
            DeleteAvatarStatus.ProtectedAvatar => I18NManager.Translate("Game.Command.Remove.ProtectedAvatar"),
            DeleteAvatarStatus.LastAvatar => I18NManager.Translate("Game.Command.Remove.LastAvatar"),
            DeleteAvatarStatus.Busy => I18NManager.Translate("Game.Command.Remove.Busy"),
            _ when IsDryRun(arg) => I18NManager.Translate("Game.Command.Remove.DryRun", "1", word),
            _ when !HasConfirmation(arg) => I18NManager.Translate("Game.Command.Remove.RequiresConfirm"),
            _ => I18NManager.Translate("Game.Command.Remove.Success", "1", word)
        });
    }

    [CommandMethod("0 equipment")]
    public async ValueTask RemoveEquipment(CommandArg arg)
    {
        await RemoveLightcone(arg);
    }

    [CommandMethod("0 lightcone")]
    public async ValueTask RemoveLightcone(CommandArg arg)
    {
        var player = arg.Target?.Player;
        if (player == null)
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Notice.PlayerNotFound"));
            return;
        }

        if (arg.Args.Count < 2 || !int.TryParse(arg.Args[1], out var id))
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Notice.InvalidArguments"));
            return;
        }

        var equipment = player.InventoryManager!.Data.EquipmentItems.Where(x => x.UniqueId == id).ToList();
        if (equipment.Count == 0)
            equipment = player.InventoryManager.Data.EquipmentItems.Where(x => x.ItemId == id).ToList();

        if (equipment.Count == 0)
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Remove.NotFound",
                I18NManager.Translate("Word.Equipment"), id.ToString()));
            return;
        }

        if (IsDryRun(arg))
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Remove.DryRun",
                equipment.Count.ToString(), I18NManager.Translate("Word.Equipment")));
            return;
        }

        if (!HasConfirmation(arg))
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Remove.RequiresConfirm"));
            return;
        }

        var changedAvatars = new List<BaseAvatarInfo>();
        foreach (var item in equipment)
        {
            foreach (var avatar in player.AvatarManager!.Data.FormalAvatars)
            foreach (var path in avatar.PathInfos.Values)
            {
                if (path.EquipId != item.UniqueId) continue;
                path.EquipId = 0;
                if (!changedAvatars.Contains(avatar)) changedAvatars.Add(avatar);
            }

            item.EquipAvatar = 0;
        }

        await player.InventoryManager.RemoveItems(equipment.Select(x => (x.ItemId, 1, x.UniqueId)).ToList());
        if (changedAvatars.Count > 0)
            await player.SendPacket(new PacketPlayerSyncScNotify(changedAvatars));

        DatabaseHelper.MarkDirty(player.Uid);
        await arg.SendMsg(I18NManager.Translate("Game.Command.Remove.Success",
            equipment.Count.ToString(), I18NManager.Translate("Word.Equipment")));
    }

    private static bool HasConfirmation(CommandArg arg)
    {
        return arg.Args.Any(x => x.Equals("confirm", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsDryRun(CommandArg arg)
    {
        return arg.Args.Any(x => x.Equals("--dry-run", StringComparison.OrdinalIgnoreCase) ||
                                 x.Equals("dry-run", StringComparison.OrdinalIgnoreCase));
    }
}
