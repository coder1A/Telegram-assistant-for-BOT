using SupportBot.Bots.Handlers;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace SupportBot.Bots;

/// <summary>Telegram yangilanishini tegishli handlerga yo'naltirish.</summary>
public sealed class UpdateRouter(
    StartHandlers start,
    FaqHandler faq,
    UserMessageHandler userMessages,
    AdminReplyHandlers admin)
{
    /// <summary>Guruhdagi xizmat xabarlari - mijozga yuborilmaydi.</summary>
    private static readonly HashSet<MessageType> ServiceMessages =
    [
        MessageType.NewChatMembers, MessageType.LeftChatMember, MessageType.NewChatTitle,
        MessageType.NewChatPhoto, MessageType.DeleteChatPhoto, MessageType.GroupChatCreated,
        MessageType.SupergroupChatCreated, MessageType.ChannelChatCreated,
        MessageType.MessageAutoDeleteTimerChanged, MessageType.MigrateToChatId,
        MessageType.MigrateFromChatId, MessageType.PinnedMessage, MessageType.RefundedPayment,
        MessageType.UsersShared, MessageType.ChatShared, MessageType.ConnectedWebsite,
        MessageType.WriteAccessAllowed, MessageType.ProximityAlertTriggered, MessageType.ChatBackgroundSet,
        MessageType.ForumTopicCreated, MessageType.ForumTopicEdited, MessageType.ForumTopicClosed,
        MessageType.ForumTopicReopened, MessageType.GeneralForumTopicHidden,
        MessageType.GeneralForumTopicUnhidden, MessageType.GiveawayCreated, MessageType.GiveawayCompleted,
        MessageType.VideoChatScheduled, MessageType.VideoChatStarted, MessageType.VideoChatEnded,
        MessageType.VideoChatParticipantsInvited, MessageType.WebAppData,
    ];

    public Task HandleAsync(BotApplication bot, Update update) => update switch
    {
        { CallbackQuery: { } query } => HandleCallbackAsync(bot, query),
        { Message: { } message } => HandleMessageAsync(bot, message),
        _ => Task.CompletedTask,
    };

    private Task HandleCallbackAsync(BotApplication bot, CallbackQuery query) => query.Data switch
    {
        Config.CbFaq => faq.HandleAsync(bot, query),
        Config.CbConnect => start.ConnectAsync(bot, query),
        Config.CbBack => start.BackAsync(bot, query),
        _ => Task.CompletedTask,
    };

    private Task HandleMessageAsync(BotApplication bot, Message message)
    {
        var isCommand = message.Entities is [{ Type: MessageEntityType.BotCommand, Offset: 0 }, ..];
        var command = isCommand ? GetCommandForBot(message, bot.Me.Username) : null;

        // Shaxsiy chat (mijoz tomoni)
        if (message.Chat.Type == ChatType.Private)
        {
            if (command == "start") return start.StartAsync(bot, message);
            if (!isCommand) return userMessages.HandleAsync(bot, message);
        }

        // Operatorlar guruhi
        if (message.Chat.Id != bot.GroupId) return Task.CompletedTask;
        if (isCommand)
        {
            return command switch
            {
                "set_faq" => admin.SetFaqAsync(bot, message),
                "add_holiday" => admin.AddHolidayAsync(bot, message),
                "remove_holiday" => admin.RemoveHolidayAsync(bot, message),
                "holidays" => admin.ListHolidaysAsync(bot, message),
                "stats" => admin.StatsAsync(bot, message),
                "close" => admin.CloseAsync(bot, message),
                _ => Task.CompletedTask,
            };
        }
        return ServiceMessages.Contains(message.Type)
            ? Task.CompletedTask
            : admin.ReplyToUserAsync(bot, message);
    }

    /// <summary>Buyruq nomi; "/stats@boshqa_bot" ko'rinishidagi begona buyruqlar uchun null.</summary>
    private static string? GetCommandForBot(Message message, string? botUsername)
    {
        if (message.Text is not { Length: > 0 } text) return null;

        var parts = text[1..message.Entities![0].Length].Split('@');
        var isForThisBot = parts.Length == 1 ||
                           string.Equals(parts[1], botUsername, StringComparison.OrdinalIgnoreCase);
        return isForThisBot ? parts[0].ToLowerInvariant() : null;
    }
}
