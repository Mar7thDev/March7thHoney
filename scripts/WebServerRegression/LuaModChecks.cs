using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using March7thHoney.Command;
using March7thHoney.Configuration;
using March7thHoney.GameServer.Game.LuaMod;
using March7thHoney.GameServer.Server;
using March7thHoney.Internationalization;
using March7thHoney.Util;

/// <summary>The permissions of /mod, the public base URL and the route the client scripts report to.</summary>
internal static class LuaModChecks
{
    public static async Task Run(HttpClient admin, Connection connection, Func<string, Task<string>> console,
        Action<string, bool> check)
    {
        var http = new HttpServerConfig { PublicAddress = "192.0.2.10", Port = 21051 };
        var direct = http.GetDisplayAddress();
        http.PublicBaseUrl = " https://sr.example.test:12351/ ";
        check("the display address is built from the fields unless a public base URL is set",
            direct == "http://192.0.2.10:21051" && http.GetDisplayAddress() == "https://sr.example.test:12351");

        var config = ConfigManager.Config;
        async Task<JsonElement> Save(string value)
        {
            using var response = await admin.PutAsJsonAsync("/admin/api/settings",
                new { values = new Dictionary<string, string> { ["HttpServer.PublicBaseUrl"] = value } });
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.Clone();
        }
        await Save("sr.example.test");
        var rejected = config.HttpServer.PublicBaseUrl == "";
        await Save("https://sr.example.test:12351");
        check("the admin settings take an absolute public base URL only",
            rejected && config.HttpServer.PublicBaseUrl == "https://sr.example.test:12351");
        config.HttpServer.PublicBaseUrl = "";

        var denied = I18NManager.Translate("Game.Command.Notice.NoPermission");
        var user = config.ServerOption.PermissionRoles[CommandRoles.User];
        check("the bundled Lua mods load without an error", (await LuaModEngine.ReloadAsync()).Count == 0);
        check("the default User role has no /mod", (await console("/mod")).Contains(denied));
        user.Add(CommandPermissions.Mod);
        var loaded = LuaModEngine.Mods;
        check("command.mod opens the commands of the mods", (await console("/mod")).Contains("arena"));
        check("command.mod alone cannot reload the scripts of the server",
            (await console("/mod reload")).Contains(denied) && ReferenceEquals(loaded, LuaModEngine.Mods));
        check("a mod fight without an overworld scene is refused in the player's language",
            (await console("/mod boss 1004010 vs 1001")).Contains(I18NManager.Translate("Game.Command.Mod.FightOverworldOnly")));
        user.Add(CommandPermissions.Reload);
        var player = connection.Player ?? throw new InvalidOperationException("Missing player.");
        player.Connection = connection; // The scripts go to the player's own connection; the fixture has no transport.
        check("command.reload allows /mod reload",
            (await console("/mod reload")).Contains(I18NManager.Translate("Game.Command.Mod.Reloaded", loaded.Count.ToString())) &&
            !ReferenceEquals(loaded, LuaModEngine.Mods));
        user.Remove(CommandPermissions.Mod);
        user.Remove(CommandPermissions.Reload);

        // The reload has sent the scripts to the player; the last one answers here with the token of the setup script.
        var token = ((ConcurrentDictionary<string, int>)typeof(LuaModEngine)
                .GetField("ReportTokens", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!)
            .Single(entry => entry.Value == player.Uid).Key;
        async Task<HttpStatusCode> Report(string secret)
        {
            using var response = await admin.PostAsync("/lua/report", new StringContent($"{secret}\nready\n"));
            return response.StatusCode;
        }
        check("a script report with an unknown token is refused",
            await Report("forged") == HttpStatusCode.Forbidden && !connection.ClientLua.HasModForms);
        check("a script report confirms the scripts of the player",
            await Report(token) == HttpStatusCode.OK && connection.ClientLua.HasModForms);
        player.Connection = null;
    }
}
