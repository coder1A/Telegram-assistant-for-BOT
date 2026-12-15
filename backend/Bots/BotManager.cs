using System.Collections.Concurrent;
using SupportBot.Data;

namespace SupportBot.Bots;

/// <summary>Bir nechta Telegram botni ishga tushirish va to'xtatish.</summary>
public sealed class BotManager(Database db, UpdateRouter router, ILoggerFactory loggerFactory)
{
    private readonly ILogger _logger = loggerFactory.CreateLogger<BotManager>();
    private readonly ConcurrentDictionary<long, BotApplication> _apps = new();
    private readonly SemaphoreSlim _lifecycleLock = new(1, 1);

    public BotApplication? Get(long botId) => _apps.GetValueOrDefault(botId);

    public bool IsRunning(long botId) => _apps.ContainsKey(botId);

    public async Task StartBotAsync(long botId, string token, long groupId)
    {
        await _lifecycleLock.WaitAsync();
        try
        {
            if (_apps.ContainsKey(botId))
            {
                _logger.LogWarning("Bot {BotId} is already running.", botId);
                return;
            }

            var app = await BotApplication.StartAsync(
                botId, token, groupId, router, loggerFactory.CreateLogger<BotApplication>());
            _apps[botId] = app;
            _logger.LogInformation("Bot {BotId} (@{Username}) started successfully in group {GroupId}.",
                botId, app.Me.Username, groupId);
        }
        catch (Exception e)
        {
            _logger.LogError("Failed to start bot {BotId}: {Error}", botId, TelegramErrors.Describe(e));
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    public async Task StopBotAsync(long botId)
    {
        await _lifecycleLock.WaitAsync();
        try
        {
            if (!_apps.TryGetValue(botId, out var app)) return;

            _logger.LogInformation("Stopping bot {BotId}...", botId);
            await app.StopAsync();
            _apps.TryRemove(botId, out _);
            _logger.LogInformation("Bot {BotId} stopped.", botId);
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    /// <summary>Bazadagi barcha faol botlarni ishga tushirish.</summary>
    public async Task StartAllAsync()
    {
        foreach (var bot in await db.GetAllBotsAsync())
        {
            if (bot.IsActive is not (null or 0))
                await StartBotAsync(bot.Id, bot.Token, bot.GroupId);
        }
    }

    public async Task StopAllAsync()
    {
        foreach (var botId in _apps.Keys) await StopBotAsync(botId);
    }
}
