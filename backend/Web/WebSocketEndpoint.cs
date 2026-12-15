using System.Net.WebSockets;
using SupportBot.Auth;
using SupportBot.Data;

namespace SupportBot.Web;

public static class WebSocketEndpoint
{
    /// <summary>/ws - real-time xabar olish.</summary>
    public static void MapWebSocket(this WebApplication app) =>
        app.Map("/ws", async (
            HttpContext context, Database db, ConnectionManager manager, IHostApplicationLifetime lifetime) =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            // Cookie'dan autentifikatsiya (lokal JWT); ruxsat bo'lmasa handshake rad etiladi
            var username = await AuthenticateAsync(context, db);
            if (username is null)
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }

            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            manager.Connect(socket, username);
            try
            {
                await ReceiveUntilClosedAsync(socket, lifetime.ApplicationStopping);
            }
            finally
            {
                manager.Disconnect(username);
            }
        }).ExcludeFromDescription();

    private static async Task<string?> AuthenticateAsync(HttpContext context, Database db)
    {
        if (context.Request.Cookies[Config.JwtCookieName] is not { Length: > 0 } token) return null;
        if (JwtTokens.Validate(token, out var username) != TokenStatus.Valid || username.Length == 0) return null;

        var user = await db.GetOperatorByUsernameAsync(username);
        return user is { IsActive: not (null or 0) } ? username : null;
    }

    /// <summary>Client xabarlari e'tiborga olinmaydi - faqat ulanish uzilishini kutamiz.</summary>
    private static async Task ReceiveUntilClosedAsync(WebSocket socket, CancellationToken stopping)
    {
        var buffer = new byte[1024];
        try
        {
            while (true)
            {
                var result = await socket.ReceiveAsync(buffer, stopping);
                if (result.MessageType != WebSocketMessageType.Close) continue;

                await socket.CloseOutputAsync(
                    WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
                return;
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException)
        {
            // Ulanish uzildi yoki server to'xtayapti
        }
    }
}
