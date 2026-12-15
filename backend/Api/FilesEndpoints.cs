using SupportBot.Bots;
using SupportBot.Web;
using Telegram.Bot;

namespace SupportBot.Api;

/// <summary>Telegram fayllari: file_id bo'yicha haqiqiy fayl manziliga yo'naltiradi.</summary>
public static class FilesEndpoints
{
    public static void MapFilesEndpoints(this IEndpointRouteBuilder routes) =>
        routes.MapGet("/api/files/{bot_id}/{file_id}", async (
            string bot_id, string file_id, BotManager botManager) =>
        {
            var request = new RequestValidator();
            var botId = request.Path("bot_id", bot_id);
            request.ThrowIfInvalid();

            var bot = botManager.Get(botId)
                      ?? throw new ApiException(StatusCodes.Status404NotFound, "Bot topilmadi");
            try
            {
                var file = await bot.Client.GetFile(file_id);
                if (string.IsNullOrEmpty(file.FilePath)) throw new Exception("404: Fayl URL topilmadi");

                return Results.Redirect(
                    $"{bot.FileBaseUrl}/{file.FilePath}", permanent: false, preserveMethod: true);
            }
            catch (Exception e)
            {
                throw new ApiException(
                    StatusCodes.Status500InternalServerError, TelegramErrors.Describe(e));
            }
        }).WithTags("files");
}
