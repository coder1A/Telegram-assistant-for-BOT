namespace SupportBot;

/// <summary>
/// Telegram Support Bot - Konfiguratsiya.
/// Barcha asosiy sozlamalar shu yerda saqlanadi; maxfiy qiymatlar .env faylidan o'qiladi.
/// </summary>
public static class Config
{
    /// <summary>.env, bot_database.db va frontend/ joylashgan loyiha papkasi.</summary>
    public static readonly string RootDir = FindRootDir();

    static Config()
    {
        DotEnv.Load(Path.Combine(RootDir, ".env"));

        BotToken = Env("BOT_TOKEN", "");
        GroupId = long.TryParse(Env("GROUP_ID", "0"), out var groupId) ? groupId : 0;
        WebHost = Env("WEB_HOST", "0.0.0.0");
        WebPort = int.Parse(Env("WEB_PORT", "8000"));
        CorsOrigins = Env("CORS_ORIGINS", "https://example.com,http://localhost:8000")
            .Split(',')
            .Select(origin => origin.Trim())
            .ToArray();
        JwtSecret = Env("JWT_SECRET", "super-secret-local-jwt-key");
        TelegramApiUrl = Environment.GetEnvironmentVariable("TELEGRAM_API_URL");
    }

    // ---- Asosiy sozlamalar (albatta to'ldirish kerak!) ----

    /// <summary>@BotFather dan olingan bot tokeni.</summary>
    public static string BotToken { get; }

    /// <summary>Operatorlar guruhi ID si (Topics/Forum yoqilgan supergroup).</summary>
    public static long GroupId { get; }

    // ---- Vaqt sozlamalari ----

    public const string TimeZoneId = "Asia/Tashkent";
    public const int WorkStartHour = 9; // 09:00
    public const int WorkEndHour = 18; // 18:00

    public static readonly DayOfWeek[] WorkDays =
    [
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday,
    ];

    // ---- Ma'lumotlar bazasi ----

    public static string DatabasePath => Path.Combine(RootDir, "bot_database.db");

    // ---- Foydalanuvchi holatlari ----

    public const string StateIdle = "idle"; // Hali operatorga ulanmagan
    public const string StateConnected = "connected"; // Operator bilan chatda

    // ---- Callback data (tugmalar identifikatorlari) ----

    public const string CbFaq = "faq";
    public const string CbConnect = "connect_operator";
    public const string CbBack = "back_to_menu";

    // ---- Xabarlar matni ----

    public static string GetWelcomeMsg(string botName) =>
        $"🤖 Welcome to <b>{botName}</b>!\n\n" +
        "Please choose one of the options below:";

    public const string MsgConnected =
        "✅ <b>You have started a chat with an operator.</b>\n\n" +
        "Send your message, and you will receive a reply shortly.";

    public const string MsgOutsideHours =
        "⏰ <b>It is currently outside of working hours.</b>\n\n" +
        "📅 Working hours: <b>Monday–Friday, 09:00–18:00</b>\n\n" +
        "📝 You can leave a message.\n" +
        "A reply will be provided on the next working day.";

    public const string MsgFaqDefault =
        "📋 <b>Frequently Asked Questions:</b>\n\n" +
        "Here are frequently asked questions and their answers.\n\n" +
        "❓ <b>Question:</b> How can I get information about your services?\n" +
        "✅ <b>Answer:</b> To get detailed information about all our services, you can connect with an operator.\n\n" +
        "If you cannot find the answer to your question, click the 💬 <b>Connect to an Operator</b> button.";

    public const string MsgOutsideHoursTag = "⏰ <i>Message received outside working hours</i>";

    public const string MsgError = "❌ An error occurred. Please try again later.";

    public const string MsgSessionClosed =
        "📝 Your request has been closed.\n" +
        "If you have a new question, send the /start command.";

    // ---- Web server ----

    public static string WebHost { get; }
    public static int WebPort { get; }

    /// <summary>CORS - ruxsat berilgan originlar.</summary>
    public static string[] CorsOrigins { get; }

    /// <summary>Lokal Bot API server manzili (ixtiyoriy). Bo'sh bo'lsa api.telegram.org ishlatiladi.</summary>
    public static string? TelegramApiUrl { get; }

    // ---- Lokal auth ----

    public static string JwtSecret { get; }
    public const int JwtExpirationHours = 24;
    public const string JwtCookieName = "access_token";

    private static string Env(string name, string fallback) =>
        Environment.GetEnvironmentVariable(name) ?? fallback;

    /// <summary>
    /// Dastur papkasidan yuqoriga qarab loyiha papkasini qidiradi: `dotnet run` da bu repo ildizi,
    /// publish qilinganda esa .env yonidagi papka.
    /// </summary>
    private static string FindRootDir()
    {
        string[] markers = [".env", ".env.example", "bot_database.db"];
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (markers.Any(marker => File.Exists(Path.Combine(dir.FullName, marker))))
                return dir.FullName;
        }
        return AppContext.BaseDirectory;
    }
}

/// <summary>.env faylini o'qish. Mavjud muhit o'zgaruvchilari ustidan yozilmaydi.</summary>
internal static class DotEnv
{
    public static void Load(string path)
    {
        if (!File.Exists(path)) return;

        foreach (var rawLine in File.ReadAllLines(path))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            if (line.StartsWith("export ", StringComparison.Ordinal)) line = line[7..].TrimStart();

            var eq = line.IndexOf('=');
            if (eq <= 0) continue;

            var key = line[..eq].TrimEnd();
            if (Environment.GetEnvironmentVariable(key) is null)
                Environment.SetEnvironmentVariable(key, ParseValue(line[(eq + 1)..].TrimStart()));
        }
    }

    private static string ParseValue(string value)
    {
        if (value.Length > 0 && value[0] is '"' or '\'')
        {
            var end = value.IndexOf(value[0], 1);
            if (end > 0) return value[1..end];
        }

        // Qo'shtirnoqsiz qiymatda bo'shliqdan keyingi # - izoh
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] == '#' && (i == 0 || char.IsWhiteSpace(value[i - 1])))
                return value[..i].TrimEnd();
        }
        return value.TrimEnd();
    }
}
