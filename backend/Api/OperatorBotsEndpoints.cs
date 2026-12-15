using SupportBot.Auth;
using SupportBot.Data;
using SupportBot.Web;

namespace SupportBot.Api;

/// <summary>Operatorlarga botlarni biriktirish (faqat admin).</summary>
public static class OperatorBotsEndpoints
{
    public sealed record OperatorBotMappingRequest(long OperatorId, long BotId = 1);

    public static void MapOperatorBotsEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/operator-bots").WithTags("operator-bots");

        group.MapGet("", async (HttpContext context, AuthService auth, Database db) =>
        {
            await auth.RequireAdminAsync(context);
            return Results.Ok(new { mappings = await db.GetOperatorBotMappingsAsync() });
        });

        group.MapPost("", CreateAsync).AcceptsJson<OperatorBotMappingRequest>();
        group.MapDelete("/{operator_id}/{bot_id}", DeleteAsync);
    }

    private static async Task<IResult> CreateAsync(
        HttpContext context, AuthService auth, Database db, ILogger<OperatorBotMapping> logger)
    {
        var admin = await auth.RequireAdminAsync(context);

        var request = new RequestValidator();
        await request.ReadBodyAsync(context.Request);
        var body = new OperatorBotMappingRequest(request.Int("operator_id"), request.Int("bot_id", 1));
        request.ThrowIfInvalid();

        if (body.OperatorId <= 0)
            throw new ApiException(StatusCodes.Status400BadRequest, "Noto'g'ri operator ID");

        if (!await db.CreateOperatorBotMappingAsync(body.OperatorId, body.BotId))
            throw new ApiException(StatusCodes.Status409Conflict,
                $"Operator {body.OperatorId} allaqachon bot {body.BotId} ga bog'langan");

        logger.LogInformation("Operator mapping created: operator {OperatorId} -> bot {BotId} by {Admin}",
            body.OperatorId, body.BotId, admin.Username);
        return Results.Ok(new { success = true });
    }

    private static async Task<IResult> DeleteAsync(
        string operator_id, string bot_id, HttpContext context, AuthService auth, Database db,
        ILogger<OperatorBotMapping> logger)
    {
        var admin = await auth.RequireAdminAsync(context);

        var request = new RequestValidator();
        var operatorId = request.Path("operator_id", operator_id);
        var botId = request.Path("bot_id", bot_id);
        request.ThrowIfInvalid();

        if (!await db.DeleteOperatorBotMappingAsync(operatorId, botId))
            throw new ApiException(StatusCodes.Status404NotFound, "Mapping topilmadi");

        logger.LogInformation("Operator mapping {OperatorId}->{BotId} deleted by {Admin}",
            operatorId, botId, admin.Username);
        return Results.Ok(new { success = true });
    }
}
