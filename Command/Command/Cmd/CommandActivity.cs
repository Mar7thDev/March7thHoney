using March7thHoney.Data;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.PlayerReturn;
using March7thHoney.Internationalization;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.Command.Command.Cmd;

/// <summary>Read-only directions for the current account, including the non-panel entrances.</summary>
[CommandInfo("activity", "Game.Command.Activity.Desc", "Game.Command.Activity.Usage", permission: CommandPermissions.Public)]
public sealed class CommandActivity : ICommand
{
    private sealed record Entry(string Key, int Module = 0, int Level = 0, int Mission = 0, int Content = 0,
        int WorldLevel = 0);

    private static readonly Entry[] Entries =
    [
        new("galaxy", 5017101, 21),
        new("saucer", Mission: 1054804),
        new("journey", 5016402, 21, 4020103, 150138),
        new("ember", WorldLevel: 5),
        new("return", 1020201, 10, 1010403),
        new("version", 5014801),
        new("boost", 5017001, Mission: 1000510),
        new("hall", Level: 21, Mission: 4010134),
        new("planar", WorldLevel: 1),
        new("peak", 2101301, WorldLevel: 6),
        new("grid", 7110201, 21, Content: 171002),
        new("fightclub", 5000002, 21, 1011001),
        new("exhibition", 4000301, 21, 1011503),
        new("treasure", 5000408, 21, 1011503),
        new("aether", 5000501, 21, 2010203),
        new("zoo", 3000801, 21, 2001001),
        new("clock", 5001202, 21, 1033101),
        new("sword", 5001501, 21, Content: 150015),
        new("photo", 5001701, 21, Content: 150017),
        new("music", 5002202, 21, Content: 130013),
        new("starlight", 5003301, 21),
        new("news"),
        new("book")
    ];

    private static string Text(string key, params string[] args) =>
        I18NManager.Translate("Game.Command.Activity." + key, args);

    [CommandDefault]
    public async ValueTask Show(CommandArg arg)
    {
        if (arg.Target?.Player is not { ActivityManager: { } activities, MissionManager: { } missions } player)
        {
            await arg.SendMsg(I18NManager.Translate("Game.Command.Notice.PlayerNotFound"));
            return;
        }
        var now = ServerTimeProvider.GetServerUnixSec(player.Data);
        bool Scheduled(int module) => GameData.ActivityConfig.ScheduleData
            .Any(row => row.ActivityId == module && row.BeginTime <= now && now <= row.EndTime);
        string Gate(Entry entry)
        {
            if (entry.Module > 0 && !Scheduled(entry.Module) && !(entry.Key == "galaxy" && Scheduled(5017102)))
                return Text("Closed");
            if (entry.Level > player.Data.Level) return Text("Level", entry.Level.ToString());
            if (entry.WorldLevel > player.Data.WorldLevel) return Text("World", entry.WorldLevel.ToString());
            if (entry.Mission > 0 && missions.GetMainMissionStatus(entry.Mission) != MissionPhaseEnum.Finish)
                return Text("Mission", entry.Mission.ToString());
            if (entry.Key == "return" && player.GetComponentOrDefault<PlayerReturnManager>()?.HasActiveWindow != true)
                return Text("ReturnGate");
            if (entry.Key == "planar" && player.RogueTournManager?.Data.Archives.Count is not > 0)
                return Text("NeedArchive");
            if (entry.Content > 0)
                return activities.GetPackageStatus(entry.Content) switch
                {
                    ContentPackageStatus.None => Text("Locked"),
                    ContentPackageStatus.Init => Text("Early"),
                    ContentPackageStatus.Doing => Text("Continue"),
                    _ => Text("Route")
                };
            return Text("Route");
        }

        var key = string.Join(" ", arg.Args).Trim();
        if (key.Length == 0)
        {
            await arg.SendMsg(Text("Menu") + "\n" + string.Join("\n", Entries.Select(entry =>
                $"{entry.Key} · {Text(entry.Key)}  [{Gate(entry)}]")));
            return;
        }

        var selected = Entries.FirstOrDefault(entry => entry.Key.Equals(key, StringComparison.OrdinalIgnoreCase)
            || Text(entry.Key).Equals(key, StringComparison.OrdinalIgnoreCase));
        if (selected == null)
        {
            await arg.SendMsg(Text("Usage"));
            return;
        }

        await arg.SendMsg($"{Text(selected.Key)}  [{Gate(selected)}]\n{Text(selected.Key + ".Path")}");
    }
}
