using March7thHoney.GameServer.Game.LuaMod;
using March7thHoney.Internationalization;

namespace March7thHoney.Command.Command.Cmd;

/// <summary>Lists and reloads the Lua mods, and runs the commands they register.</summary>
[CommandInfo("mod", "Game.Command.Mod.Desc", "Game.Command.Mod.Usage", permission: CommandPermissions.Mod)]
public class CommandMod : ICommand
{
    [CommandDefault]
    public async ValueTask Mod(CommandArg arg)
    {
        var name = arg.Args.Count == 0 ? "list" : arg.Args[0].ToLowerInvariant();
        if (name == "list")
        {
            foreach (var mod in LuaModEngine.Mods) await arg.SendMsg($"{mod.Id}  {mod.Name}  {mod.Description}");
            await arg.SendMsg(I18NManager.Translate("Game.Command.Mod.Commands",
                string.Join(", ", LuaModEngine.Commands.Order(StringComparer.Ordinal))));
            return;
        }

        if (name == "reload")
        {
            // A reload replaces the scripts of the whole server, so /mod alone does not allow it.
            if (!arg.Sender.HasPermission(CommandPermissions.Reload))
            {
                await arg.SendMsg(I18NManager.Translate("Game.Command.Notice.NoPermission"));
                return;
            }

            var errors = await LuaModEngine.ReloadAsync();
            foreach (var error in errors) await arg.SendMsg(error);
            if (arg.Target?.Player is { } self) await LuaModEngine.SendClientModsAsync(self);
            await arg.SendMsg(I18NManager.Translate("Game.Command.Mod.Reloaded", LuaModEngine.Mods.Count.ToString()));
            return;
        }

        if (arg.Target?.Player is not { } player)
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Notice.PlayerNotFound"));
            return;
        }

        if (!await LuaModEngine.RunCommandAsync(name, player, arg.Args.Skip(1).ToList(), arg.SendMsg))
            await arg.SendMsg(I18NManager.Translate("Game.Command.Mod.Unknown", name));
    }
}
