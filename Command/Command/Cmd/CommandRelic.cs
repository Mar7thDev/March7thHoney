using March7thHoney.Internationalization;

namespace March7thHoney.Command.Command.Cmd;

[CommandInfo("relic", "Game.Command.Relic.Desc", "Game.Command.Relic.Usage", permission: CommandPermissions.Relic)]
public class CommandRelic : ICommand
{
    // Each unit allocates and persists a separate relic, so the count is bounded per command.
    public const int MaxAmount = 100;

    [CommandDefault]
    public async ValueTask GiveRelic(CommandArg arg)
    {
        var player = arg.Target?.Player;
        if (player == null)
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Notice.PlayerNotFound"));
            return;
        }

        var basicArgs = arg.BasicArgs.Where(a => !a.Equals("-max", StringComparison.OrdinalIgnoreCase)).ToList();
        var maxSubAffixes = basicArgs.Count != arg.BasicArgs.Count;
        if (basicArgs.Count < 2)
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Notice.InvalidArguments"));
            return;
        }

        // Parse character
        arg.CharacterArgs.TryGetValue("x", out var str);
        arg.CharacterArgs.TryGetValue("l", out var levelStr);
        str ??= "1";
        levelStr ??= "0";
        if (!int.TryParse(basicArgs[0], out var relicId) || !int.TryParse(str, out var amount) ||
            !int.TryParse(levelStr, out var level) || amount is < 1 or > MaxAmount)
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Notice.InvalidArguments"));
            return;
        }

        // Parse main affix
        var startIndex = 1;
        var mainAffixId = 0;
        if (!basicArgs[1].Contains(':'))
        {
            if (!int.TryParse(basicArgs[1], out mainAffixId))
            {
                await arg.SendMsg(I18NManager.Translate("Game.Command.Notice.InvalidArguments"));
                return;
            }

            startIndex++;
        }

        // Parse sub affixes
        var subAffixes = new List<(int, int)>();
        for (var ii = startIndex; ii < basicArgs.Count; ii++)
        {
            var subAffix = basicArgs[ii].Split(':');
            if (subAffix.Length != 2 || !int.TryParse(subAffix[0], out var subId) ||
                !int.TryParse(subAffix[1], out var subLevel))
            {
                await arg.SendMsg(I18NManager.Translate("Game.Command.Notice.InvalidArguments"));
                return;
            }

            subAffixes.Add((subId, subLevel));
        }

        for (var i = 0; i < amount; i++)
        {
            var (ret, _) = await player.InventoryManager!.HandleRelic(
                relicId, ++player.InventoryManager!.Data.NextUniqueId,
                level, mainAffixId, subAffixes, maxSubAffixes: maxSubAffixes);

            switch (ret)
            {
                case 1:
                    await arg.SendMsg(I18NManager.Translate("Game.Command.Relic.RelicNotFound"));
                    return;
                case 2:
                    await arg.SendMsg(I18NManager.Translate("Game.Command.Relic.InvalidMainAffixId"));
                    return;
                case 3:
                    await arg.SendMsg(I18NManager.Translate("Game.Command.Relic.InvalidSubAffixId"));
                    return;
            }
        }

        await arg.SendMsg(I18NManager.Translate("Game.Command.Relic.RelicGiven", player.Uid.ToString(),
            amount.ToString(), basicArgs[0], mainAffixId.ToString()));
    }
}
