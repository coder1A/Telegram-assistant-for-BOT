using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text.Json;

namespace SupportBot.Web;

/// <summary>
/// WebSocket ulanishlarni boshqarish. Yangi xabar kelganda barcha ulangan operatorlarga darhol bildiradi.
/// Har bir operator uchun oxirgi ochilgan ulanish saqlanadi.
/// </summary>
public sealed class ConnectionManager(ILogger<ConnectionManager> logger)
{
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(10);

    // operator username -> ulanish
    private readonly ConcurrentDictionary<string, WebSocket> _connections = new();

    // WebSocket bir vaqtda faqat bitta yuborishga ruxsat beradi
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    public void Connect(WebSocket socket, string username)
    {
        _connections[username] = socket;
        logger.LogInformation("WebSocket connected: {Username} (total: {Count})", username, _connections.Count);
    }

    public void Disconnect(string username)
    {
        _connections.TryRemove(username, out _);
        logger.LogInformation("WebSocket disconnected: {Username} (total: {Count})", username, _connections.Count);
    }

    /// <summary>Yangi xabar haqida barcha operatorlarga xabar berish.</summary>
    public Task BroadcastNewMessageAsync(object message, long botId = 1) =>
        BroadcastAsync(new { type = "new_message", bot_id = botId, data = message });

    /// <summary>Chat holati o'zgarganda (yopilgan, yangi chat) xabar berish.</summary>
    public Task BroadcastChatUpdateAsync(long userId, string updateType, long botId) =>
        BroadcastAsync(new
        {
            type = "chat_update",
            bot_id = botId,
            data = new { user_id = userId, update_type = updateType },
        });

    private async Task BroadcastAsync(object payload)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload);

        await _sendLock.WaitAsync();
        try
        {
            foreach (var (username, socket) in _connections)
            {
                try
                {
                    using var timeout = new CancellationTokenSource(SendTimeout);
                    await socket.SendAsync(bytes, WebSocketMessageType.Text, true, timeout.Token);
                }
                catch (Exception)
                {
                    Disconnect(username);
                }
            }
        }
        finally
        {
            _sendLock.Release();
        }
    }
}
