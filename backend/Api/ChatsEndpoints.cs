using SupportBot.Auth;
using SupportBot.Bots;
using SupportBot.Data;
using SupportBot.Web;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace SupportBot.Api;

/// <summary>Chatlar API: mijozlar bilan yozishmalarni boshqarish.</summary>
public static class ChatsEndpoints
{
    private const string UserNotFound = "Foydalanuvchi topilmadi";

    public sealed record SendMessageRequest(string Text);

    public static void MapChatsEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/chats").WithTags("chats");

        group.MapGet("", ListAsync);
        group.MapGet("/{user_id}", GetInfoAsync);
        group.MapGet("/{user_id}/messages", GetMessagesAsync);
        group.MapPost("/{user_id}/messages", SendMessageAsync).AcceptsJson<SendMessageRequest>();
        group.MapPost("/{user_id}/close", CloseAsync);
    }

    private static async Task<IResult> ListAsync(
        string? bot_id, HttpContext context, AuthService auth, Database db)
    {
        await auth.GetCurrentUserAsync(context);

        var request = new RequestValidator();
        var botId = request.Query("bot_id", bot_id, 1);
        request.ThrowIfInvalid();

        return Results.Ok(new { chats = await db.GetChatsListAsync(botId) });
    }

    /// <summary>Mijoz profili.</summary>
    private static async Task<IResult> GetInfoAsync(
        string user_id, string? bot_id, HttpContext context, AuthService auth, Database db)
    {
        await auth.GetCurrentUserAsync(context);
        var (userId, botId) = ReadIds(user_id, bot_id);

        return await db.GetUserAsync(userId, botId) is { } user
            ? Results.Ok(user)
            : throw new ApiException(StatusCodes.Status404NotFound, UserNotFound);
    }

    /// <summary>Mijoz bilan yozishmalar tarixi.</summary>
    private static async Task<IResult> GetMessagesAsync(
        string user_id, string? bot_id, string? limit, string? offset,
        HttpContext context, AuthService auth, Database db)
    {
        await auth.GetCurrentUserAsync(context);

        var request = new RequestValidator();
        var userId = request.Path("user_id", user_id);
        var botId = request.Query("bot_id", bot_id, 1);
        var take = request.Query("limit", limit, 100);
        var skip = request.Query("offset", offset, 0);
        request.ThrowIfInvalid();

        return Results.Ok(new
        {
            messages = await db.GetMessagesAsync(userId, take, skip, botId),
            user_id = userId,
        });
    }

    /// <summary>Web paneldan mijozga xabar yuborish: bot orqali Telegram'ga boradi va bazaga saqlanadi.</summary>
    private static async Task<IResult> SendMessageAsync(
        string user_id, string? bot_id, HttpContext context, AuthService auth, Database db,
        BotManager botManager, ConnectionManager connections, ILogger<BotManager> logger)
    {
        var currentUser = await auth.GetCurrentUserAsync(context);

        var request = new RequestValidator();
        var userId = request.Path("user_id", user_id);
        var botId = request.Query("bot_id", bot_id, 1);
        await request.ReadBodyAsync(context.Request);
        var body = new SendMessageRequest(request.Text("text"));
        request.ThrowIfInvalid();

        var bot = botManager.Get(botId)
                  ?? throw new ApiException(
                      StatusCodes.Status503ServiceUnavailable, "Bot is not initialized");

        var text = body.Text.Trim();
        if (text.Length == 0)
            throw new ApiException(StatusCodes.Status400BadRequest, "Message cannot be empty");

        try
        {
            await bot.Client.SendMessage(userId, text);

            // Guruhdagi topic'ga ham nusxasi (Web UI dan yozilganini bildirish uchun)
            var user = await db.GetUserAsync(userId, botId);
            if (user?.TopicId is { } topicId and not 0 && bot.GroupId != 0)
            {
                await bot.Client.SendMessage(
                    bot.GroupId,
                    $"💻 <b>[{currentUser.Username}]</b>:\n{text}",
                    ParseMode.Html,
                    messageThreadId: (int)topicId);
            }
        }
        catch (Exception e)
        {
            var error = TelegramErrors.Describe(e);
            logger.LogError("Failed to send message: {Error}", error);
            throw new ApiException(
                StatusCodes.Status500InternalServerError, $"Failed to send message: {error}");
        }

        var messageId = await db.SaveMessageAsync(userId, "outgoing", "text", text, botId: botId);

        await connections.BroadcastNewMessageAsync(new
        {
            id = messageId,
            user_id = userId,
            direction = "outgoing",
            content_type = "text",
            content = text,
            operator_username = currentUser.Username,
            bot_id = botId,
        }, botId);

        return Results.Ok(new { success = true, message_id = messageId });
    }

    /// <summary>Murojaatni yopish.</summary>
    private static async Task<IResult> CloseAsync(
        string user_id, string? bot_id, HttpContext context, AuthService auth, Database db,
        BotManager botManager, ConnectionManager connections, ILogger<BotManager> logger)
    {
        await auth.GetCurrentUserAsync(context);
        var (userId, botId) = ReadIds(user_id, bot_id);

        var bot = botManager.Get(botId)
                  ?? throw new ApiException(
                      StatusCodes.Status503ServiceUnavailable, "Bot hali ishga tushmagan");
        var user = await db.GetUserAsync(userId, botId)
                   ?? throw new ApiException(StatusCodes.Status404NotFound, UserNotFound);

        if (user.TopicId is { } topicId and not 0)
        {
            await db.CloseUserTopicAsync(topicId);

            // Topic'ni Telegramda ham yopish va guruhga xabar yuborish
            if (bot.GroupId != 0)
            {
                try
                {
                    await bot.Client.SendMessage(
                        bot.GroupId, "🔒 <b>Request closed by Web Admin.</b>", ParseMode.Html,
                        messageThreadId: (int)topicId);
                    await bot.Client.CloseForumTopic(bot.GroupId, (int)topicId);
                }
                catch (Exception e)
                {
                    logger.LogWarning("Failed to close forum topic {TopicId}: {Error}",
                        topicId, TelegramErrors.Describe(e));
                }
            }
        }

        try
        {
            await bot.Client.SendMessage(userId, Config.MsgSessionClosed);
        }
        catch (Exception e)
        {
            logger.LogWarning("Could not notify user {UserId}: {Error}", userId, TelegramErrors.Describe(e));
        }

        await connections.BroadcastChatUpdateAsync(userId, "closed", botId);
        return Results.Ok(new { success = true });
    }

    private static (long UserId, long BotId) ReadIds(string userIdRaw, string? botIdRaw)
    {
        var request = new RequestValidator();
        var ids = (request.Path("user_id", userIdRaw), request.Query("bot_id", botIdRaw, 1));
        request.ThrowIfInvalid();
        return ids;
    }
}
