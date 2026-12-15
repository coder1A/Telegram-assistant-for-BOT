using SupportBot.Data;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace SupportBot.Bots.Handlers;

/// <summary>'Frequently Asked Questions' tugmasi: bazadagi FAQ matnini ko'rsatadi.</summary>
public sealed class FaqHandler(Database db)
{
    public async Task HandleAsync(BotApplication bot, CallbackQuery query)
    {
        await bot.Client.AnswerCallbackQuery(query.Id);

        await bot.Client.EditMessageText(
            query.Message!.Chat.Id, query.Message.Id, await db.GetFaqTextAsync(),
            ParseMode.Html, replyMarkup: BotExtensions.FaqKeyboard());
    }
}
