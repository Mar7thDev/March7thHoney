using March7thHoney.Internationalization;

namespace March7thHoney.Command.Command.Cmd;

[CommandInfo("energy", "Game.Command.Energy.Desc", "Game.Command.Energy.Usage", ["ene"], permission: CommandPermissions.Give)]
public class CommandEnergy : ICommand
{
    [CommandDefault]
    public ValueTask Default(CommandArg arg) => arg.SendMsg(I18NManager.Translate("Game.Command.Energy.Usage"));

    [CommandMethod("0 plus")]
    public ValueTask Plus(CommandArg arg) => SetEnergy(arg, 6000);
    [CommandMethod("0 pro")]
    public ValueTask Pro(CommandArg arg) => SetEnergy(arg, 7500);
    [CommandMethod("0 max")]
    public ValueTask Max(CommandArg arg) => SetEnergy(arg, 10000);

    internal static async ValueTask SetEnergy(CommandArg arg, int energy, bool compact = false)
    {
        if (arg.Args.Count(x => !x.StartsWith('@')) != (compact ? 0 : 1))
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Energy.Usage"));
            return;
        }
        var player = arg.Target?.Player;
        if (player?.ChallengeManager == null || arg.Target?.IsOnline != true)
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Notice.PlayerNotFound"));
            return;
        }
        player.ChallengeManager.NextPreparationEnergy.Arm(energy);
        await arg.SendMsg(I18NManager.Translate("Game.Command.Energy.Success", (energy / 100).ToString()));
    }
}

[CommandInfo("ene+", "Game.Command.Energy.Desc", "Game.Command.Energy.Usage", permission: CommandPermissions.Give)]
public class CommandEnergyPlus : ICommand
{
    [CommandDefault]
    public ValueTask Default(CommandArg arg) => CommandEnergy.SetEnergy(arg, 6000, compact: true);
}
