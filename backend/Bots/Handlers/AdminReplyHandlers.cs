using System.Globalization;
using SupportBot.Data;
using SupportBot.Web;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace SupportBot.Bots.Handlers;

/// <summary>
/// Operatorlar guruhi: topic ichiga yozilgan javob mijozga yuboriladi, shuningdek admin buyruqlari:
/// /set_faq, /add_holiday, /remove_holiday, /holidays, /stats, /close.
/// </summary>
public sealed class AdminReplyHandlers(
    Database db, ConnectionManager connections, ILogger<AdminReplyHandlers> logger)
{
    private static readonly string[] DateFormats = ["yyyy-M-d"];

    /// <summary>Operatorning topic'dagi xabarini (har qanday turdagi) mijozga yuborish.</summary>
    public async Task ReplyToUserAsync(BotApplication bot, Message message)
    {
        // Botning o'z xabarlari va topic'siz xabarlar o'tkazib yuboriladi
        if (message.From is { IsBot: true }) return;
        if (message.MessageThreadId is not { } topicId || topicId == 0) return;

        // Mijoz topilmasa, bu topic'ni admin o'zi ochgan
        if (await db.GetUserByTopicAsync(topicId, bot.BotId) is not { } user) return;

        try
        {
            await bot.Client.CopyMessage(user.UserId, message.Chat.Id, message.Id);
            logger.LogInformation("Forwarded message from operator to user {UserId} (topic {TopicId})",
                user.UserId, topicId);

            var (contentType, content, _) = UserMessageHandler.ExtractContent(message);
            var operatorId = message.From?.Id;
            var messageId = await db.SaveMessageAsync(
                user.UserId, "outgoing", contentType, content, operatorId: operatorId);

            await connections.BroadcastNewMessageAsync(new
            {
                id = messageId,
                user_id = user.UserId,
                direction = "outgoing",
                content_type = contentType,
                content,
                created_at = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff", CultureInfo.InvariantCulture),
                operator_id = operatorId,
            });
        }
        catch (Exception e)
        {
            var error = TelegramErrors.Describe(e);
            logger.LogError("Failed to forward message to user {UserId}: {Error}", user.UserId, error);
            await ReplyAsync(bot, message,
                "⚠️ <b>Failed to deliver the message to the user.</b>\n" +
                $"Error: <code>{error}</code>");
        }
    }

    /// <summary>/set_faq &lt;matn&gt; - FAQ matnini o'zgartirish (ko'p qatorli matn ham mumkin).</summary>
    public async Task SetFaqAsync(BotApplication bot, Message message)
    {
        var parts = TextUtils.SplitWords(message.Text ?? "", 2);
        if (parts.Count < 2)
        {
            await ReplyAsync(bot, message,
                "❌ <b>Foydalanish:</b>\n" +
                "<code>/set_faq Yangi FAQ matni shu yerga yoziladi</code>\n\n" +
                "💡 HTML formatda yozishingiz mumkin: " +
                "<code>&lt;b&gt;qalin&lt;/b&gt;</code>, " +
                "<code>&lt;i&gt;kursiv&lt;/i&gt;</code>");
            return;
        }

        var faq = parts[1].Trim();
        await db.SetFaqTextAsync(faq);
        await ReplyAsync(bot, message,
            $"✅ <b>FAQ matni muvaffaqiyatli yangilandi!</b>\n\n📝 Yangi matn:\n{faq}");
        logger.LogInformation("FAQ text updated by {OperatorId}", message.From?.Id);
    }

    /// <summary>/add_holiday &lt;sana&gt; &lt;nom&gt; - bayram kuni qo'shish.</summary>
    public async Task AddHolidayAsync(BotApplication bot, Message message)
    {
        var parts = TextUtils.SplitWords(message.Text ?? "", 3);
        if (parts.Count < 3)
        {
            await ReplyAsync(bot, message,
                "❌ <b>Foydalanish:</b>\n" +
                "<code>/add_holiday 2026-03-21 Navro'z bayrami</code>\n\n" +
                "📅 Sana formati: <b>YYYY-MM-DD</b>");
            return;
        }

        var date = parts[1];
        var name = parts[2].Trim();

        if (!DateTime.TryParseExact(
                date, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            await ReplyAsync(bot, message,
                "❌ <b>Noto'g'ri sana formati!</b>\n" +
                "To'g'ri format: <b>YYYY-MM-DD</b>\n" +
                "Masalan: <code>2026-03-21</code>");
            return;
        }

        if (await db.AddHolidayAsync(date, name))
        {
            await ReplyAsync(bot, message, $"✅ Bayram kuni qo'shildi:\n📅 <b>{date}</b> - {name}");
            logger.LogInformation("Holiday added: {Date} - {Name}", date, name);
        }
        else
        {
            await ReplyAsync(bot, message, $"⚠️ Bu sana (<b>{date}</b>) allaqachon mavjud!");
        }
    }

    /// <summary>/remove_holiday &lt;sana&gt; - bayram kunini o'chirish.</summary>
    public async Task RemoveHolidayAsync(BotApplication bot, Message message)
    {
        var parts = TextUtils.SplitWords(message.Text ?? "", 2);
        if (parts.Count < 2)
        {
            await ReplyAsync(bot, message,
                "❌ <b>Foydalanish:</b>\n<code>/remove_holiday 2026-03-21</code>");
            return;
        }

        var date = parts[1].Trim();
        if (await db.RemoveHolidayAsync(date))
        {
            await ReplyAsync(bot, message, $"✅ Bayram kuni o'chirildi: <b>{date}</b>");
            logger.LogInformation("Holiday removed: {Date}", date);
        }
        else
        {
            await ReplyAsync(bot, message, $"⚠️ Bu sana (<b>{date}</b>) topilmadi!");
        }
    }

    /// <summary>/holidays - barcha bayram kunlari ro'yxati.</summary>
    public async Task ListHolidaysAsync(BotApplication bot, Message message)
    {
        var holidays = await db.GetHolidaysAsync();
        var text = holidays.Count == 0
            ? "📅 Bayram kunlari ro'yxati bo'sh."
            : "📅 <b>Bayram kunlari ro'yxati:</b>\n\n" +
              string.Join("\n", holidays.Select(h => $"  • <b>{h.Date}</b> - {h.Name}"));
        await ReplyAsync(bot, message, text);
    }

    /// <summary>/stats - bot statistikasi.</summary>
    public async Task StatsAsync(BotApplication bot, Message message)
    {
        var stats = await db.GetStatsAsync();
        await ReplyAsync(bot, message,
            "📊 <b>Bot statistikasi:</b>\n\n" +
            $"👥 Jami foydalanuvchilar: <b>{stats.TotalUsers}</b>\n" +
            $"🟢 Faol murojaatlar: <b>{stats.ActiveUsers}</b>\n" +
            $"💬 Hozir ulangan: <b>{stats.ConnectedUsers}</b>");
    }

    /// <summary>
    /// /close - joriy topic'ni yopish (faqat topic ichida). Foydalanuvchi 'idle' holatga qaytadi va
    /// murojaat yopilgani haqida xabar oladi.
    /// </summary>
    public async Task CloseAsync(BotApplication bot, Message message)
    {
        if (message.MessageThreadId is not { } topicId || topicId == 0)
        {
            await ReplyAsync(bot, message, "❌ Bu buyruqni faqat topic (mavzu) ichida ishlatish mumkin.");
            return;
        }

        if (await db.GetUserByTopicAsync(topicId, bot.BotId) is not { } user)
        {
            await ReplyAsync(bot, message, "❌ Bu topic hech qaysi mijozga bog'lanmagan.");
            return;
        }

        await db.CloseUserTopicAsync(topicId);

        try
        {
            await bot.Client.CloseForumTopic(Config.GroupId, topicId);
        }
        catch (Exception e)
        {
            logger.LogWarning("Could not close forum topic {TopicId}: {Error}",
                topicId, TelegramErrors.Describe(e));
        }

        try
        {
            await bot.Client.SendMessage(user.UserId, Config.MsgSessionClosed, ParseMode.Html);
        }
        catch (Exception e)
        {
            logger.LogWarning("Could not notify user {UserId} about close: {Error}",
                user.UserId, TelegramErrors.Describe(e));
        }

        await ReplyAsync(bot, message,
            "✅ <b>Request closed.</b>\n" +
            $"👤 User: {user.FullName}\n" +
            $"🆔 ID: <code>{user.UserId}</code>");
        logger.LogInformation("Topic {TopicId} closed for user {UserId} ({Name}) by operator {OperatorId}",
            topicId, user.UserId, user.FullName, message.From?.Id);
    }

    private static Task ReplyAsync(BotApplication bot, Message message, string text) =>
        bot.ReplyAsync(message, text, ParseMode.Html);
}
