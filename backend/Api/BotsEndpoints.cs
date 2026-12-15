using Microsoft.Data.Sqlite;
using SupportBot.Auth;
using SupportBot.Bots;
using SupportBot.Data;
using SupportBot.Web;

namespace SupportBot.Api;

/// <summary>Botlar API: CRUD va ishga tushirish/to'xtatish (faqat admin).</summary>
public static class BotsEndpoints
{
    private const string AdminOnly = "Faqat adminlar uchun ruxsat etilgan";
    private const string BotNotFound = "Bot topilmadi";

    public sealed record BotCreate(
        string Name, string Token, long GroupId,
        string Username = "", string Description = "", string Color = "#0088cc");

    public sealed record BotUpdate(
        string Name, string Token, long GroupId, long IsActive,
        string Username = "", string Description = "", string Color = "#0088cc");

    public static void MapBotsEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/bots").WithTags("Bots");

        group.MapGet("", ListAsync);
        group.MapPost("", CreateAsync).AcceptsJson<BotCreate>();
        group.MapPut("/{bot_id}", UpdateAsync).AcceptsJson<BotUpdate>();
        group.MapDelete("/{bot_id}", DeleteAsync);
        group.MapPost("/{bot_id}/start", StartAsync);
        group.MapPost("/{bot_id}/stop", StopAsync);
    }

    /// <summary>Barcha botlar; operatorlar faqat o'ziga biriktirilganlarini ko'radi.</summary>
    private static async Task<IResult> ListAsync(
        HttpContext context, AuthService auth, Database db, BotManager botManager)
    {
        var user = await auth.GetCurrentUserAsync(context);
        var bots = (await db.GetAllBotsAsync())
            .Where(bot => user.IsAdmin || user.AccessibleBotIds.Contains(bot.Id))
            .Select(bot => bot with { IsRunning = botManager.IsRunning(bot.Id) });
        return Results.Ok(new { bots });
    }

    private static async Task<IResult> CreateAsync(
        HttpContext context, AuthService auth, Database db, ILogger<BotManager> logger)
    {
        await auth.RequireAdminAsync(context, AdminOnly);

        var request = new RequestValidator();
        await request.ReadBodyAsync(context.Request);
        var bot = new BotCreate(
            request.Text("name"), request.Text("token"), request.Int("group_id"),
            request.Text("username", ""), request.Text("description", ""), request.Text("color", "#0088cc"));
        request.ThrowIfInvalid();

        try
        {
            var botId = await db.CreateBotAsync(
                bot.Name, bot.Token, bot.GroupId, bot.Username, bot.Description, bot.Color);
            return Results.Ok(new { success = true, bot_id = botId });
        }
        catch (SqliteException e)
        {
            // "SQLite Error 19: 'UNIQUE constraint failed: bots.token'." -> qo'shtirnoq ichidagi matn
            var parts = e.Message.Split('\'');
            var detail = parts.Length > 1 ? parts[1] : e.Message;
            logger.LogError("Failed to create bot: {Error}", detail);
            throw new ApiException(StatusCodes.Status400BadRequest, detail);
        }
    }

    private static async Task<IResult> UpdateAsync(
        string bot_id, HttpContext context, AuthService auth, Database db)
    {
        await auth.RequireAdminAsync(context, AdminOnly);

        var request = new RequestValidator();
        var botId = request.Path("bot_id", bot_id);
        await request.ReadBodyAsync(context.Request);
        var bot = new BotUpdate(
            request.Text("name"), request.Text("token"), request.Int("group_id"),
            Username: request.Text("username", ""),
            Description: request.Text("description", ""),
            Color: request.Text("color", "#0088cc"),
            IsActive: request.Int("is_active"));
        request.ThrowIfInvalid();

        var updated = await db.UpdateBotAsync(
            botId, bot.Name, bot.Token, bot.GroupId, bot.Username, bot.Description, bot.Color, bot.IsActive);
        return updated ? Results.Ok(new { success = true }) : throw NotFound();
    }

    private static async Task<IResult> DeleteAsync(
        string bot_id, HttpContext context, AuthService auth, Database db, BotManager botManager)
    {
        await auth.RequireAdminAsync(context, AdminOnly);
        var botId = ReadBotId(bot_id);

        await botManager.StopBotAsync(botId);
        return await db.DeleteBotAsync(botId) ? Results.Ok(new { success = true }) : throw NotFound();
    }

    /// <summary>Botni qo'lda ishga tushirish.</summary>
    private static async Task<IResult> StartAsync(
        string bot_id, HttpContext context, AuthService auth, Database db, BotManager botManager)
    {
        await auth.RequireAdminAsync(context, AdminOnly);
        var botId = ReadBotId(bot_id);

        var bot = await db.GetBotAsync(botId) ?? throw NotFound();
        if (bot.IsActive is null or 0)
            throw new ApiException(
                StatusCodes.Status400BadRequest, "Bot faolsizlantirilgan (is_active=0)");

        await botManager.StartBotAsync(bot.Id, bot.Token, bot.GroupId);
        return Results.Ok(new { success = true, is_running = botManager.IsRunning(botId) });
    }

    private static async Task<IResult> StopAsync(
        string bot_id, HttpContext context, AuthService auth, BotManager botManager)
    {
        await auth.RequireAdminAsync(context, AdminOnly);
        await botManager.StopBotAsync(ReadBotId(bot_id));
        return Results.Ok(new { success = true, is_running = false });
    }

    private static long ReadBotId(string raw)
    {
        var request = new RequestValidator();
        var botId = request.Path("bot_id", raw);
        request.ThrowIfInvalid();
        return botId;
    }

    private static ApiException NotFound() => new(StatusCodes.Status404NotFound, BotNotFound);
}
