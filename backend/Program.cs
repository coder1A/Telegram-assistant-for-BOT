// Telegram Support Platform - asosiy server.
// Web panel API, WebSocket, React panel fayllari va Telegram botlar birgalikda ishlaydi.
//
// Ishga tushirish:  dotnet run --project backend

using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.FileProviders;
using Microsoft.OpenApi.Models;
using SupportBot;
using SupportBot.Api;
using SupportBot.Auth;
using SupportBot.Bots;
using SupportBot.Bots.Handlers;
using SupportBot.Data;
using SupportBot.Web;

Console.OutputEncoding = Encoding.UTF8;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls($"http://{Config.WebHost}:{Config.WebPort}");

builder.Logging.AddSimpleConsole(options =>
{
    options.SingleLine = true;
    options.TimestampFormat = "yyyy-MM-dd HH:mm:ss ";
});
builder.Logging.AddFilter("Microsoft", LogLevel.Warning);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
    options.SerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
});

builder.Services.AddSingleton<Database>();
builder.Services.AddSingleton<AuthService>();
builder.Services.AddSingleton<ConnectionManager>();
builder.Services.AddSingleton<WorkingHours>();
builder.Services.AddSingleton<StartHandlers>();
builder.Services.AddSingleton<FaqHandler>();
builder.Services.AddSingleton<UserMessageHandler>();
builder.Services.AddSingleton<AdminReplyHandlers>();
builder.Services.AddSingleton<UpdateRouter>();
builder.Services.AddSingleton<BotManager>();

builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
{
    document.Info = new OpenApiInfo { Title = "Telegram Support Platform", Version = "2.0" };
    return Task.CompletedTask;
}));

var localOrigins = new Regex(
    @"^https?://(.*\.)?(example\.com|localhost|127\.0\.0\.1|192\.168\.\d+\.\d+|10\.\d+\.\d+\.\d+)(:\d+)?$");
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .SetIsOriginAllowed(origin =>
        Config.CorsOrigins.Contains("*") ||
        Config.CorsOrigins.Contains(origin) ||
        localOrigins.IsMatch(origin))
    .AllowAnyMethod()
    .AllowAnyHeader()
    .AllowCredentials()));

var app = builder.Build();

app.UseCors();
app.UseApiErrors();
app.UseWebSockets(new WebSocketOptions
{
    KeepAliveInterval = TimeSpan.FromSeconds(20),
    KeepAliveTimeout = TimeSpan.FromSeconds(20),
});

app.MapOpenApi("/openapi.json");
app.UseSwaggerUI(options =>
{
    options.RoutePrefix = "swagger";
    options.SwaggerEndpoint("/openapi.json", "Telegram Support Platform");
});

app.MapAuthEndpoints();
app.MapChatsEndpoints();
app.MapOperatorBotsEndpoints();
app.MapStatsEndpoints();
app.MapSettingsEndpoints();
app.MapBotsEndpoints();
app.MapFilesEndpoints();
app.MapWebSocket();
MapWebPanel(app);

app.Logger.LogInformation("Server ishga tushmoqda...");
var db = app.Services.GetRequiredService<Database>();
var botManager = app.Services.GetRequiredService<BotManager>();
await db.InitAsync();

// Bazada bot bo'lmasa, .env dagi BOT_TOKEN birinchi bot sifatida qo'shiladi
if (Config.BotToken.Length > 0 && Config.GroupId != 0 && (await db.GetAllBotsAsync()).Count == 0)
{
    app.Logger.LogInformation("Yangi tizim: .env dagi botni bazaga avtomatik qo'shmoqdamiz...");
    await db.CreateBotAsync(
        "Default Bot", Config.BotToken, Config.GroupId, description: "Initial bot from .env");
}

await botManager.StartAllAsync();
app.Logger.LogInformation("Server tayyor: http://{Host}:{Port}", Config.WebHost, Config.WebPort);
try
{
    await app.RunAsync();
}
finally
{
    app.Logger.LogInformation("Botlar to'xtatilmoqda...");
    await botManager.StopAllAsync();
    app.Logger.LogInformation("Server to'xtatildi.");
}

// React panel (frontend build). Docker/publish da dastur yonidagi wwwroot, repo ichida frontend/dist.
static void MapWebPanel(WebApplication app)
{
    string[] candidates =
    [
        Path.Combine(AppContext.BaseDirectory, "wwwroot"),
        Path.Combine(Config.RootDir, "frontend", "dist"),
    ];
    var webDir = candidates.FirstOrDefault(dir => File.Exists(Path.Combine(dir, "index.html")));
    if (webDir is null)
    {
        app.Logger.LogWarning(
            "Web panel topilmadi. Avval frontend papkasida `npm install` va `npm run build` ni bajaring.");
        return;
    }

    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(Path.Combine(webDir, "assets")),
        RequestPath = "/assets",
    });
    foreach (var page in new[] { "/", "/dashboard", "/chats", "/settings" })
    {
        app.MapGet(page, () => Results.File(Path.Combine(webDir, "index.html"), "text/html; charset=utf-8"))
            .ExcludeFromDescription();
    }
}
