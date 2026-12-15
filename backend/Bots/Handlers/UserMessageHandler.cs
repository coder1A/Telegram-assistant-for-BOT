using System.Globalization;
using SupportBot.Data;
using SupportBot.Web;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace SupportBot.Bots.Handlers;

/// <summary>
/// Mijozdan kelgan xabarlarni guruhga (Forum Topic'ga) yo'naltirish: matn, rasm, video, fayl,
/// ovozli xabar, sticker, joylashuv, kontakt.
/// </summary>
public sealed class UserMessageHandler(
    Database db, WorkingHours workingHours, ConnectionManager connections, ILogger<UserMessageHandler> logger)
{
    /// <summary>
    /// Foydalanuvchi 'connected' bo'lsa xabarni guruhga yo'naltiradi, aks holda bosh menyuni ko'rsatadi.
    /// </summary>
    public async Task HandleAsync(BotApplication bot, Message message)
    {
        if (message.From is not { } user) return;

        var dbUser = await db.GetUserAsync(user.Id, bot.BotId);
        if (dbUser is null)
        {
            await db.CreateOrUpdateUserAsync(user.Id, user.Username ?? "", user.FullName(), bot.BotId);
            dbUser = await db.GetUserAsync(user.Id, bot.BotId);
        }

        if (dbUser?.State != Config.StateConnected)
        {
            await bot.ReplyAsync(
                message, Config.GetWelcomeMsg(bot.Me.FirstName), ParseMode.Html,
                BotExtensions.MainMenuKeyboard());
            return;
        }

        var topicId = (int)(dbUser.TopicId ?? 0);
        if (topicId == 0)
        {
            if (await CreateTopicAsync(bot, user) is not { } newTopicId)
            {
                await bot.ReplyAsync(message, Config.MsgError);
                return;
            }
            topicId = newTopicId;
        }

        Task CopyToTopicAsync() =>
            bot.Client.CopyMessage(bot.GroupId, message.Chat.Id, message.Id, messageThreadId: topicId);

        try
        {
            await CopyToTopicAsync();
        }
        catch (Exception e)
        {
            logger.LogWarning(
                "Failed to copy message to topic {TopicId} for user {UserId}: {Error}. Trying to reopen topic.",
                topicId, user.Id, TelegramErrors.Describe(e));
            try
            {
                // Topic yopilgan bo'lishi mumkin - qayta ochishga harakat qilamiz
                await bot.Client.ReopenForumTopic(bot.GroupId, topicId);
                await bot.Client.SendMessage(
                    bot.GroupId, "🔓 <b>Yangi murojaat! Mijoz yana yozdi.</b>", ParseMode.Html,
                    messageThreadId: topicId);
                await CopyToTopicAsync();
            }
            catch (Exception reopenError)
            {
                logger.LogWarning("Failed to reopen topic {TopicId}: {Error}. Creating a new topic.",
                    topicId, TelegramErrors.Describe(reopenError));
                // Topic butunlay o'chirilgan bo'lishi mumkin - yangisini ochamiz
                if (await CreateTopicAsync(bot, user) is not { } newTopicId)
                {
                    await bot.ReplyAsync(message, Config.MsgError);
                    return;
                }
                topicId = newTopicId;
            }

            try
            {
                await CopyToTopicAsync();
            }
            catch (Exception copyError)
            {
                logger.LogError("Failed to copy message even after recreating topic: {Error}",
                    TelegramErrors.Describe(copyError));
                await bot.ReplyAsync(message, Config.MsgError);
                return;
            }
        }

        await SaveAndBroadcastAsync(bot, message, user);

        // Ish vaqtidan tashqari bo'lsa, guruhga belgi qo'yamiz
        if (!await workingHours.IsOpenAsync()) await SendOutsideHoursTagAsync(bot, topicId);
    }

    /// <summary>Xabar turi va kontentini aniqlash.</summary>
    public static (string ContentType, string Content, string Caption) ExtractContent(Message message) =>
        message switch
        {
            { Text: { Length: > 0 } text } => ("text", text, ""),
            { Photo: { Length: > 0 } photo } => ("photo", photo[^1].FileId, message.Caption ?? ""),
            { Video: { } video } => ("video", video.FileId, message.Caption ?? ""),
            { Document: { } document } => ("document", document.FileId, message.Caption ?? ""),
            { Voice: { } voice } => ("voice", voice.FileId, ""),
            { Audio: { } audio } => ("audio", audio.FileId, message.Caption ?? ""),
            { Sticker: { } sticker } => ("sticker", sticker.FileId, ""),
            { Location: { } location } => ("location", FormatLocation(location), ""),
            { Contact: { } contact } => ("contact", contact.PhoneNumber, contact.FirstName ?? ""),
            _ => ("other", "", ""),
        };

    private static string FormatLocation(Location location) =>
        string.Create(CultureInfo.InvariantCulture, $"{location.Latitude},{location.Longitude}");

    private async Task SaveAndBroadcastAsync(BotApplication bot, Message message, User user)
    {
        var (contentType, content, caption) = ExtractContent(message);
        try
        {
            var messageId = await db.SaveMessageAsync(
                user.Id, "incoming", contentType, content, caption, botId: bot.BotId);

            await connections.BroadcastNewMessageAsync(new
            {
                id = messageId,
                user_id = user.Id,
                direction = "incoming",
                content_type = contentType,
                content,
                caption,
                full_name = user.FullName(),
                username = user.Username ?? "",
                bot_id = bot.BotId,
            }, bot.BotId);
        }
        catch (Exception e)
        {
            logger.LogWarning("Failed to save/broadcast message: {Error}", e.Message);
        }
    }

    /// <summary>
    /// Guruhda foydalanuvchi uchun yangi topic ochadi ("👤 Ism Familiya (@username)") va unga
    /// foydalanuvchi ma'lumotlarini yozadi. Xatolikda null qaytaradi.
    /// </summary>
    private async Task<int?> CreateTopicAsync(BotApplication bot, User user)
    {
        try
        {
            var displayName = user.DisplayName();
            var topic = await bot.Client.CreateForumTopic(
                bot.GroupId, TextUtils.Truncate($"👤 {displayName}", 128));
            var topicId = topic.MessageThreadId;

            await db.UpdateUserTopicAsync(user.Id, topicId, bot.BotId);

            var fullName = user.FullName() is { Length: > 0 } name ? name : "Noma`lum";
            var username = string.IsNullOrEmpty(user.Username) ? "yo`q" : $"@{user.Username}";
            await bot.Client.SendMessage(
                bot.GroupId,
                "👤 <b>Yangi mijoz ulandi</b>\n\n" +
                $"👱 <b>Ism:</b> {fullName}\n" +
                $"📧 <b>Username:</b> {username}\n" +
                $"🆔 <b>ID:</b> <code>{user.Id}</code>\n" +
                $"📅 <b>Sana:</b> {WorkingHours.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}",
                ParseMode.Html,
                messageThreadId: topicId);

            logger.LogInformation("Created topic {TopicId} for user {UserId} ({Name})",
                topicId, user.Id, displayName);
            return topicId;
        }
        catch (Exception e)
        {
            logger.LogError("Failed to create topic for user {UserId}: {Error}",
                user.Id, TelegramErrors.Describe(e));
            return null;
        }
    }

    /// <summary>Guruhga 'ish vaqtidan tashqari' belgisini yuborish.</summary>
    private async Task SendOutsideHoursTagAsync(BotApplication bot, int topicId)
    {
        try
        {
            await bot.Client.SendMessage(
                bot.GroupId, Config.MsgOutsideHoursTag, ParseMode.Html, messageThreadId: topicId);
        }
        catch (Exception e)
        {
            logger.LogWarning("Failed to send outside hours tag: {Error}", TelegramErrors.Describe(e));
        }
    }
}
