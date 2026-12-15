using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace SupportBot.Bots;

/// <summary>Handlerlar uchun qisqartmalar: javob yozish, klaviaturalar, ismni formatlash.</summary>
public static class BotExtensions
{
    /// <summary>
    /// Xabarga javob yozish. Guruhda javob asl xabarga "reply" bo'lib, o'sha topic ichida chiqadi.
    /// </summary>
    public static Task<Message> ReplyAsync(
        this BotApplication bot, Message message, string text,
        ParseMode parseMode = ParseMode.None, InlineKeyboardMarkup? keyboard = null)
    {
        var isPrivate = message.Chat.Type == ChatType.Private;
        var threadId = isPrivate && !message.IsTopicMessage ? null : message.MessageThreadId;
        return bot.Client.SendMessage(
            message.Chat.Id, text, parseMode,
            replyParameters: isPrivate ? null : new ReplyParameters { MessageId = message.Id },
            replyMarkup: keyboard,
            messageThreadId: threadId);
    }

    public static string FullName(this User user) =>
        string.IsNullOrEmpty(user.LastName) ? user.FirstName : $"{user.FirstName} {user.LastName}";

    /// <summary>Ko'rsatiladigan ism, masalan: "Ali Valiyev (@ali_v)".</summary>
    public static string DisplayName(this User user)
    {
        var name = user.FullName() is { Length: > 0 } fullName ? fullName : "Unknown";
        return string.IsNullOrEmpty(user.Username) ? name : $"{name} (@{user.Username})";
    }

    /// <summary>Bosh menyu tugmalari (FAQ va Operatorga ulanish).</summary>
    public static InlineKeyboardMarkup MainMenuKeyboard() => new(
    [
        [InlineKeyboardButton.WithCallbackData("📋 Frequently Asked Questions", Config.CbFaq)],
        [InlineKeyboardButton.WithCallbackData("💬 Connect to an Operator", Config.CbConnect)],
    ]);

    /// <summary>FAQ sahifasi tugmalari (Operatorga ulanish va Bosh menyu).</summary>
    public static InlineKeyboardMarkup FaqKeyboard() => new(
    [
        [InlineKeyboardButton.WithCallbackData("💬 Connect to an Operator", Config.CbConnect)],
        [InlineKeyboardButton.WithCallbackData("⬅️ Main Menu", Config.CbBack)],
    ]);
}
