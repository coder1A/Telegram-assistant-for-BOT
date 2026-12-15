using SupportBot.Data;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace SupportBot.Bots.Handlers;

/// <summary>/start buyrug'i va asosiy tugmalar (Connect, Back).</summary>
public sealed class StartHandlers(Database db, WorkingHours workingHours, ILogger<StartHandlers> logger)
{
    /// <summary>Salom xabari va 2 ta tugma (FAQ, Operatorga ulanish).</summary>
    public async Task StartAsync(BotApplication bot, Message message)
    {
        var user = message.From!;
        await db.CreateOrUpdateUserAsync(user.Id, user.Username ?? "", user.FullName(), bot.BotId);

        await bot.ReplyAsync(
            message, Config.GetWelcomeMsg(bot.Me.FirstName), ParseMode.Html, BotExtensions.MainMenuKeyboard());
    }

    /// <summary>
    /// 'Operatorga ulanish' tugmasi: foydalanuvchini 'connected' holatga o'tkazadi, yopilgan topic'ni
    /// qayta ochishga harakat qiladi va ish vaqtiga qarab xabar ko'rsatadi.
    /// </summary>
    public async Task ConnectAsync(BotApplication bot, CallbackQuery query)
    {
        await bot.Client.AnswerCallbackQuery(query.Id);

        var user = query.From;
        await db.CreateOrUpdateUserAsync(user.Id, user.Username ?? "", user.FullName(), bot.BotId);
        await db.UpdateUserStateAsync(user.Id, Config.StateConnected, bot.BotId);

        var dbUser = await db.GetUserAsync(user.Id, bot.BotId);
        if (dbUser is { TopicId: { } topicId and not 0, IsActive: null or 0 } && bot.GroupId != 0)
        {
            try
            {
                await bot.Client.ReopenForumTopic(bot.GroupId, (int)topicId);
                await db.UpdateUserTopicAsync(user.Id, topicId, bot.BotId);
                logger.LogInformation("Reopened topic {TopicId} for user {UserId} in bot {BotId}",
                    topicId, user.Id, bot.BotId);
            }
            catch (Exception e)
            {
                logger.LogWarning("Could not reopen topic {TopicId} for user {UserId} in bot {BotId}: {Error}",
                    topicId, user.Id, bot.BotId, TelegramErrors.Describe(e));
                // Topic o'chirilgan bo'lishi mumkin - tozalaymiz
                await db.ClearUserTopicAsync(user.Id, bot.BotId);
            }
        }

        var text = await workingHours.IsOpenAsync() ? Config.MsgConnected : Config.MsgOutsideHours;
        await bot.Client.EditMessageText(query.Message!.Chat.Id, query.Message.Id, text, ParseMode.Html);
    }

    /// <summary>'Bosh menyu' tugmasi - asosiy menyuga qaytish.</summary>
    public async Task BackAsync(BotApplication bot, CallbackQuery query)
    {
        await bot.Client.AnswerCallbackQuery(query.Id);

        await bot.Client.EditMessageText(
            query.Message!.Chat.Id, query.Message.Id, Config.GetWelcomeMsg($"@{bot.Me.Username}"),
            ParseMode.Html, replyMarkup: BotExtensions.MainMenuKeyboard());
    }
}
