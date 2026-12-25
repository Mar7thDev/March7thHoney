using March7thHoney.Internationalization;
using March7thHoney.Proto;

namespace March7thHoney.Command.Command.Cmd;

[CommandInfo("set", "Game.Command.Set.Desc", "Game.Command.Set.Usage", permission: CommandPermissions.Avatar)]
public class CommandSet : ICommand
{
    [CommandDefault]
    public async ValueTask Set(CommandArg arg)
    {
        var args = arg.Args.Where(a => !a.StartsWith('@')).ToList();
        var all = args.Count > 0 && args[0].Equals("all", StringComparison.OrdinalIgnoreCase);
        var avatarId = 0;
        if (args.Count is < 2 or > 3 ||
            (!all && (!int.TryParse(args[0], out avatarId) || avatarId <= 0)) ||
            !args[1].Equals("plus", StringComparison.OrdinalIgnoreCase) ||
            (args.Count == 3 && !args[2].Equals("on", StringComparison.OrdinalIgnoreCase) &&
             !args[2].Equals("off", StringComparison.OrdinalIgnoreCase)))
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Set.Usage"));
            return;
        }

        var player = arg.Target?.Player;
        if (player?.AvatarManager == null)
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Notice.PlayerNotFound"));
            return;
        }

        var enabled = args.Count == 2 || args[2].Equals("on", StringComparison.OrdinalIgnoreCase);
        var (retcode, count) = await player.AvatarManager.SetExRankEnabled(all ? null : avatarId, enabled);
        if (all)
        {
            await arg.SendMsg(retcode != Retcode.RetSucc
                ? I18NManager.Translate("Game.Command.Set.Failed")
                : count == 0
                    ? I18NManager.Translate("Game.Command.Set.NoOwnedExRank")
                    : I18NManager.Translate(enabled ? "Game.Command.Set.AllPlusOn" : "Game.Command.Set.AllPlusOff", count.ToString()));
            return;
        }
        var message = retcode switch
        {
            Retcode.RetSucc => I18NManager.Translate(enabled ? "Game.Command.Set.PlusOn" : "Game.Command.Set.PlusOff", avatarId.ToString()),
            Retcode.RetAvatarRankNotMatch => I18NManager.Translate("Game.Command.Set.NoExRank", avatarId.ToString()),
            Retcode.RetAvatarNotExist => I18NManager.Translate("Game.Command.Avatar.AvatarNotFound"),
            _ => I18NManager.Translate("Game.Command.Set.Failed")
        };
        await arg.SendMsg(message);
    }
}
