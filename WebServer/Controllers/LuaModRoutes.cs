using March7thHoney.GameServer.Game.LuaMod;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace March7thHoney.WebServer.Controllers;

/// <summary>Receives what client mod scripts report: the client protocol does not acknowledge a script.</summary>
public static class LuaModRoutes
{
    private const int MaxReportLength = 8 * 1024;

    public static void MapLuaModRoutes(this IEndpointRouteBuilder app)
    {
        app.MapPost("/lua/report", async (HttpContext context) =>
        {
            if (context.Request.ContentLength is null or > MaxReportLength) return Results.StatusCode(413);
            using var reader = new StreamReader(context.Request.Body);
            var parts = (await reader.ReadToEndAsync()).Split('\n', 3);
            return parts.Length == 3 && await LuaModEngine.AcceptReportAsync(parts[0], parts[1], parts[2])
                ? Results.Ok()
                : Results.StatusCode(403);
        });
    }
}
