using March7thHoney.Data;
using March7thHoney.GameServer.Game.Challenge;
using March7thHoney.GameServer.Server.Packet.Send.Challenge;
using March7thHoney.GameServer.Server.Packet.Send.ChallengePeak;
using March7thHoney.Internationalization;

namespace March7thHoney.Command.Command.Cmd;

[CommandInfo("re", "Game.Command.Re.Desc", "Game.Command.Re.Usage", permission: CommandPermissions.Clear)]
public class CommandRe : ICommand
{
    [CommandDefault]
    public async ValueTask Default(CommandArg arg) =>
        await arg.SendMsg(I18NManager.Translate("Game.Command.Re.Usage"));

    [CommandMethod("0 hdhy")]
    public ValueTask ResetMemory(CommandArg arg) => ExecuteReset(arg, ChallengeResetMode.Memory);

    [CommandMethod("0 mrhy")]
    public ValueTask ResetBoss(CommandArg arg) => ExecuteReset(arg, ChallengeResetMode.Boss);

    [CommandMethod("0 xgxs")]
    public ValueTask ResetStory(CommandArg arg) => ExecuteReset(arg, ChallengeResetMode.Story);

    [CommandMethod("0 yxzc")]
    public ValueTask ResetPeak(CommandArg arg) => ExecuteReset(arg, ChallengeResetMode.Peak);

    [CommandMethod("0 all")]
    public ValueTask ResetAll(CommandArg arg) => ExecuteReset(arg, ChallengeResetMode.All);

    private static async ValueTask ExecuteReset(CommandArg arg, ChallengeResetMode mode)
    {
        // @UID is a command-system target selector, not a reset parameter.
        var parameters = arg.Args.Where(token => !token.StartsWith('@')).ToList();
        int? peakGroupId = null;
        if (parameters.Count != 1)
        {
            if (mode != ChallengeResetMode.Peak || parameters.Count != 2 ||
                !int.TryParse(parameters[1], out var groupId) || groupId <= 0 ||
                !GameData.ChallengePeakGroupConfigData.ContainsKey(groupId))
            {
                await arg.SendMsg(I18NManager.Translate("Game.Command.Re.InvalidPeriod"));
                return;
            }
            peakGroupId = groupId;
        }
        var player = arg.Target?.Player;
        if (player?.ChallengeManager == null)
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Notice.PlayerNotFound"));
            return;
        }
        var count = player.ChallengeManager.ResetProgress(mode, peakGroupId);
        if (count < 0)
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Re.ActiveChallenge"));
            return;
        }
        if (mode != ChallengeResetMode.Peak)
        {
            await player.SendPacket(new PacketGetChallengeScRsp(player));
            await player.SendPacket(new PacketGetChallengeTierceDataScRsp(player));
        }
        if (mode is ChallengeResetMode.Peak or ChallengeResetMode.All)
            await player.SendPacket(new PacketGetChallengePeakDataScRsp(player));

        await arg.SendMsg(I18NManager.Translate("Game.Command.Re.Success", count.ToString()));
    }
}
