using Microsoft.Data.Sqlite;

namespace SupportBot.Data;

/// <summary>
/// Ma'lumotlar bazasi (SQLite): foydalanuvchilar, xabarlar, operatorlar, botlar va sozlamalar.
/// Jadval tuzilishi oldingi versiyalar bilan mos - mavjud bot_database.db o'zgarishsiz ishlaydi.
/// </summary>
public sealed partial class Database(ILogger<Database> logger)
{
    private const int SqliteConstraint = 19;

    private readonly string _connectionString =
        new SqliteConnectionStringBuilder { DataSource = Config.DatabasePath }.ToString();

    // ============================================================
    // BAZANI YARATISH / BOSHLASH
    // ============================================================

    /// <summary>Ma'lumotlar bazasini yaratish va dastlabki ma'lumotlarni kiritish.</summary>
    public async Task InitAsync()
    {
        await using var db = await OpenAsync();
        await using var transaction = (SqliteTransaction)await db.BeginTransactionAsync();

        async Task Run(string sql, params (string, object?)[] args)
        {
            await using var command = CreateCommand(db, sql, args);
            command.Transaction = transaction;
            await command.ExecuteNonQueryAsync();
        }

        async Task AddColumnIfMissing(string table, string definition)
        {
            try
            {
                await Run($"ALTER TABLE {table} ADD COLUMN {definition}");
            }
            catch (SqliteException)
            {
                // Ustun allaqachon mavjud
            }
        }

        await Run("""
            CREATE TABLE IF NOT EXISTS users (
                user_id INTEGER NOT NULL,
                username TEXT DEFAULT '',
                full_name TEXT DEFAULT '',
                topic_id INTEGER DEFAULT NULL,
                state TEXT DEFAULT 'idle',
                is_active INTEGER DEFAULT 1,
                bot_id INTEGER DEFAULT 1,
                created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
                updated_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
                PRIMARY KEY (user_id, bot_id)
            )
            """);

        // Sozlamalar jadvali (FAQ matni va boshqalar)
        await Run("""
            CREATE TABLE IF NOT EXISTS settings (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            )
            """);

        await Run("""
            CREATE TABLE IF NOT EXISTS holidays (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                date TEXT NOT NULL UNIQUE,
                name TEXT NOT NULL,
                bot_id INTEGER DEFAULT NULL
            )
            """);

        // Standart FAQ matnini kiritish (agar hali yo'q bo'lsa)
        await Run("INSERT OR IGNORE INTO settings (key, value) VALUES ('faq_text', $value)",
            ("$value", Config.MsgFaqDefault));

        // O'zbekiston bayram kunlari (2026 yil)
        (string Date, string Name)[] defaultHolidays =
        [
            ("2026-01-01", "New Year"),
            ("2026-03-08", "Women's Day"),
            ("2026-03-21", "Navruz Holiday"),
            ("2026-03-22", "Navruz Holiday (Day 2)"),
            ("2026-05-09", "Day of Memory and Honour"),
            ("2026-09-01", "Independence Day"),
            ("2026-10-01", "Teachers' Day"),
            ("2026-12-08", "Constitution Day"),
        ];
        foreach (var (date, name) in defaultHolidays)
        {
            await Run("INSERT OR IGNORE INTO holidays (date, name) VALUES ($date, $name)",
                ("$date", date), ("$name", name));
        }

        // Xabarlar tarixi (web panel uchun)
        await Run("""
            CREATE TABLE IF NOT EXISTS messages (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                user_id INTEGER NOT NULL,
                direction TEXT NOT NULL CHECK(direction IN ('incoming', 'outgoing')),
                content_type TEXT DEFAULT 'text',
                content TEXT DEFAULT '',
                caption TEXT DEFAULT '',
                operator_id INTEGER DEFAULT NULL,
                created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
            )
            """);

        // Operatorlar (lokal login orqali)
        await Run("""
            CREATE TABLE IF NOT EXISTS operators (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                username TEXT UNIQUE NOT NULL,
                full_name TEXT DEFAULT '',
                password_hash TEXT DEFAULT NULL,
                totp_secret TEXT DEFAULT NULL,
                platform_role TEXT DEFAULT 'operator',
                is_active INTEGER DEFAULT 1,
                last_login TIMESTAMP DEFAULT NULL,
                created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
            )
            """);

        // Tayyor javoblar
        await Run("""
            CREATE TABLE IF NOT EXISTS canned_responses (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                title TEXT NOT NULL,
                text TEXT NOT NULL,
                category TEXT DEFAULT '',
                created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
            )
            """);

        await Run("CREATE INDEX IF NOT EXISTS idx_messages_user_id ON messages(user_id)");
        await Run("CREATE INDEX IF NOT EXISTS idx_messages_created ON messages(created_at)");

        // Botlar ro'yxati
        await Run("""
            CREATE TABLE IF NOT EXISTS bots (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                name TEXT NOT NULL,
                token TEXT UNIQUE NOT NULL,
                username TEXT DEFAULT '',
                group_id INTEGER NOT NULL,
                description TEXT DEFAULT '',
                color TEXT DEFAULT '#0088cc',
                faq_text TEXT DEFAULT '',
                is_active INTEGER DEFAULT 1,
                created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
            )
            """);

        // Operator ↔ Bot bog'lanishi
        await Run("""
            CREATE TABLE IF NOT EXISTS operator_bots (
                operator_id INTEGER NOT NULL,
                bot_id INTEGER NOT NULL,
                PRIMARY KEY (operator_id, bot_id)
            )
            """);

        // Xavfsiz migratsiyalar (oldingi baza bo'lsa)
        await AddColumnIfMissing("users", "bot_id INTEGER DEFAULT 1");
        await AddColumnIfMissing("messages", "bot_id INTEGER DEFAULT 1");
        await AddColumnIfMissing("holidays", "bot_id INTEGER DEFAULT NULL");
        await AddColumnIfMissing("operators", "password_hash TEXT DEFAULT NULL");
        await AddColumnIfMissing("operators", "totp_secret TEXT DEFAULT NULL");

        // Boshlang'ich adminlar (faqat bir marta qo'shiladi)
        await Run("INSERT OR IGNORE INTO operators (username, full_name, platform_role) " +
                  "VALUES ('admin1', 'System Admin', 'admin')");
        await Run("INSERT OR IGNORE INTO operators (username, full_name, platform_role) " +
                  "VALUES ('admin2', 'Manager', 'admin')");

        await transaction.CommitAsync();
        logger.LogInformation("Database initialized successfully.");
    }

    // ============================================================
    // YORDAMCHI METODLAR
    // ============================================================

    private async Task<SqliteConnection> OpenAsync()
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        return connection;
    }

    private static SqliteCommand CreateCommand(
        SqliteConnection db, string sql, (string Name, object? Value)[] args)
    {
        var command = db.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in args)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }

    /// <summary>Buyruqni bajaradi va o'zgargan qatorlar sonini qaytaradi.</summary>
    private async Task<int> ExecuteAsync(string sql, params (string, object?)[] args)
    {
        await using var db = await OpenAsync();
        await using var command = CreateCommand(db, sql, args);
        return await command.ExecuteNonQueryAsync();
    }

    /// <summary>INSERT bajaradi va yangi qator ID sini qaytaradi.</summary>
    private async Task<long> InsertAsync(string sql, params (string, object?)[] args)
    {
        await using var db = await OpenAsync();
        await using var command = CreateCommand(db, sql + "; SELECT last_insert_rowid();", args);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private async Task<long> CountAsync(string sql, params (string, object?)[] args)
    {
        await using var db = await OpenAsync();
        await using var command = CreateCommand(db, sql, args);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private async Task<List<T>> QueryAsync<T>(
        string sql, Func<Row, T> map, params (string, object?)[] args)
    {
        await using var db = await OpenAsync();
        await using var command = CreateCommand(db, sql, args);
        await using var reader = await command.ExecuteReaderAsync();

        var result = new List<T>();
        var row = new Row(reader);
        while (await reader.ReadAsync()) result.Add(map(row));
        return result;
    }

    private async Task<T?> QueryFirstAsync<T>(
        string sql, Func<Row, T> map, params (string, object?)[] args) where T : class =>
        (await QueryAsync(sql, map, args)).FirstOrDefault();

    /// <summary>Ustunlarni nomi bo'yicha o'qish (NULL larni hisobga olib).</summary>
    private sealed class Row(SqliteDataReader reader)
    {
        public long Int(string column) => reader.GetInt64(reader.GetOrdinal(column));

        public long? IntOrNull(string column)
        {
            var ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? null : reader.GetInt64(ordinal);
        }

        public string Text(string column) => reader.GetString(reader.GetOrdinal(column));

        public string? TextOrNull(string column)
        {
            var ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
        }
    }
}
