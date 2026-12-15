using Telegram.Bot.Exceptions;

namespace SupportBot.Bots;

/// <summary>Telegram xatolarini operatorga va API javobiga chiqadigan matnga aylantirish.</summary>
public static class TelegramErrors
{
    private const string BadRequestPrefix = "Bad Request: ";

    public static string Describe(Exception error) => error switch
    {
        ApiRequestException e => DescribeApiError(e),
        RequestException { InnerException: TaskCanceledException or TimeoutException } => "Timed out",
        TaskCanceledException or TimeoutException => "Timed out",
        _ => error.Message,
    };

    private static string DescribeApiError(ApiRequestException e)
    {
        if (e.Parameters?.MigrateToChatId is { } newChatId)
            return $"Group migrated to supergroup. New chat id: {newChatId}";
        if (e.Parameters?.RetryAfter is { } seconds)
            return $"Flood control exceeded. Retry in {seconds} seconds";

        if (e.Message.StartsWith(BadRequestPrefix, StringComparison.Ordinal))
        {
            var text = e.Message[BadRequestPrefix.Length..].ToLowerInvariant();
            return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
        }

        return e.ErrorCode is 400 or 401 or 403 or 404 or 409 or 502
            ? e.Message
            : $"{e.Message} ({e.ErrorCode})";
    }
}
