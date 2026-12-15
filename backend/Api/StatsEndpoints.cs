using SupportBot.Auth;
using SupportBot.Data;
using SupportBot.Web;

namespace SupportBot.Api;

/// <summary>Dashboard statistikasi. bot_id berilsa - faqat o'sha bot uchun.</summary>
public static class StatsEndpoints
{
    public static void MapStatsEndpoints(this IEndpointRouteBuilder routes) =>
        routes.MapGet("/api/stats", async (
            string? bot_id, HttpContext context, AuthService auth, Database db) =>
        {
            await auth.GetCurrentUserAsync(context);

            var request = new RequestValidator();
            var botId = request.QueryOrNull("bot_id", bot_id);
            request.ThrowIfInvalid();

            return Results.Ok(await db.GetDashboardStatsAsync(botId));
        }).WithTags("stats");
}
