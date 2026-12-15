using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;

namespace SupportBot.Bots;

/// <summary>Ishlab turgan bitta bot: Telegram klienti va yangilanishlarni (long polling) o'qish sikli.</summary>
public sealed class BotApplication
{
    private const int PollTimeoutSeconds = 10;
    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(30);

    private readonly UpdateRouter _router;
    private readonly ILogger _logger;
    private readonly CancellationTokenSource _stopping = new();
    private Task _polling = Task.CompletedTask;

    private BotApplication(
        long botId, string token, long groupId, UpdateRouter router, ILogger logger)
    {
        BotId = botId;
        GroupId = groupId;
        _router = router;
        _logger = logger;

        var http = new HttpClient(new SocketsHttpHandler
        {
            ConnectTimeout = TimeSpan.FromSeconds(5),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        });
        Client = new TelegramBotClient(
            new TelegramBotClientOptions(token, Config.TelegramApiUrl) { RetryCount = 0 }, http);
        FileBaseUrl = $"{Config.TelegramApiUrl ?? "https://api.telegram.org"}/file/bot{token}";
    }

    public long BotId { get; }
    public long GroupId { get; }
    public TelegramBotClient Client { get; }
    public string FileBaseUrl { get; }

    /// <summary>Botning o'zi haqida ma'lumot (getMe).</summary>
    public User Me { get; private set; } = null!;

    /// <summary>Tokenni tekshiradi (getMe) va fonda polling'ni boshlaydi.</summary>
    public static async Task<BotApplication> StartAsync(
        long botId, string token, long groupId, UpdateRouter router, ILogger logger)
    {
        var app = new BotApplication(botId, token, groupId, router, logger);
        app.Me = await app.Client.GetMe();
        app._polling = Task.Run(app.PollAsync);
        return app;
    }

    /// <summary>Polling'ni to'xtatadi; boshlangan yangilanish oxirigacha qayta ishlanadi.</summary>
    public async Task StopAsync()
    {
        await _stopping.CancelAsync();
        await _polling;
    }

    private async Task PollAsync()
    {
        // Webhook'ni o'chirish va bot o'chiq paytda to'plangan yangilanishlarni tashlab yuborish
        await RetryAsync("deleteWebhook", async () =>
        {
            await Client.DeleteWebhook(dropPendingUpdates: true, _stopping.Token);
            return false;
        });

        int? offset = null;
        await RetryAsync("getUpdates", async () =>
        {
            var updates = await Client.GetUpdates(
                offset, timeout: PollTimeoutSeconds, cancellationToken: _stopping.Token);
            foreach (var update in updates)
            {
                offset = update.Id + 1;
                await HandleAsync(update);
            }
            return true;
        });

        // Qayta ishlangan yangilanishlarni "o'qilgan" deb belgilash
        if (offset is null) return;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await Client.GetUpdates(offset, timeout: 0, cancellationToken: timeout.Token);
        }
        catch (Exception e)
        {
            _logger.LogWarning("Bot {BotId}: final getUpdates failed: {Error}", BotId, TelegramErrors.Describe(e));
        }
    }

    private async Task HandleAsync(Update update)
    {
        try
        {
            await _router.HandleAsync(this, update);
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Bot {BotId}: error while processing update {UpdateId}", BotId, update.Id);
        }
    }

    /// <summary>
    /// Amalni bot to'xtatilguncha yoki amal false qaytarguncha takrorlaydi; xatodan keyin kutish
    /// vaqti 1 soniyadan 30 soniyagacha oshib boradi.
    /// </summary>
    private async Task RetryAsync(string name, Func<Task<bool>> action)
    {
        var delay = TimeSpan.Zero;
        while (!_stopping.IsCancellationRequested)
        {
            try
            {
                if (!await action()) return;
                delay = TimeSpan.Zero;
            }
            catch (Exception) when (_stopping.IsCancellationRequested)
            {
                return;
            }
            catch (ApiRequestException e) when (e.ErrorCode is 401 or 404)
            {
                _logger.LogError("Bot {BotId}: invalid token, polling stopped: {Error}", BotId, e.Message);
                return;
            }
            catch (Exception e)
            {
                _logger.LogError("Bot {BotId}: {Action} failed: {Error}", BotId, name, TelegramErrors.Describe(e));
                delay = e is ApiRequestException { Parameters.RetryAfter: { } seconds }
                    ? TimeSpan.FromSeconds(seconds + 0.5)
                    : delay == TimeSpan.Zero
                        ? TimeSpan.FromSeconds(1)
                        : TimeSpan.FromSeconds(Math.Min(delay.TotalSeconds * 1.5, MaxRetryDelay.TotalSeconds));
                try
                {
                    await Task.Delay(delay, _stopping.Token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }
}
