using Microsoft.Data.Sqlite;

namespace SupportBot.Data;

public sealed partial class Database
{
    // ============================================================
    // FOYDALANUVCHILAR
    // ============================================================

    private static UserRecord MapUser(Row r) => new(
        r.Int("user_id"), r.TextOrNull("username"), r.TextOrNull("full_name"), r.IntOrNull("topic_id"),
        r.TextOrNull("state"), r.IntOrNull("is_active"), r.IntOrNull("bot_id"),
        r.TextOrNull("created_at"), r.TextOrNull("updated_at"));

    public Task<UserRecord?> GetUserAsync(long userId, long botId) =>
        QueryFirstAsync("SELECT * FROM users WHERE user_id = $user AND bot_id = $bot", MapUser,
            ("$user", userId), ("$bot", botId));

    /// <summary>
    /// Foydalanuvchini yaratish yoki mavjud bo'lsa username/full_name ni yangilash.
    /// State o'zgarmaydi (mavjud foydalanuvchi uchun).
    /// </summary>
    public Task CreateOrUpdateUserAsync(long userId, string username, string fullName, long botId) =>
        ExecuteAsync("""
            INSERT INTO users (user_id, bot_id, username, full_name, state)
            VALUES ($user, $bot, $username, $fullName, $state)
            ON CONFLICT(user_id, bot_id) DO UPDATE SET
                username = excluded.username,
                full_name = excluded.full_name,
                updated_at = CURRENT_TIMESTAMP
            """,
            ("$user", userId), ("$bot", botId), ("$username", username), ("$fullName", fullName),
            ("$state", Config.StateIdle));

    public Task UpdateUserStateAsync(long userId, string state, long botId) =>
        ExecuteAsync("""
            UPDATE users SET state = $state, updated_at = CURRENT_TIMESTAMP
            WHERE user_id = $user AND bot_id = $bot
            """,
            ("$state", state), ("$user", userId), ("$bot", botId));

    /// <summary>Foydalanuvchiga topic (mavzu) biriktirish va aktivlashtirish.</summary>
    public Task UpdateUserTopicAsync(long userId, long topicId, long botId) =>
        ExecuteAsync("""
            UPDATE users SET topic_id = $topic, is_active = 1, updated_at = CURRENT_TIMESTAMP
            WHERE user_id = $user AND bot_id = $bot
            """,
            ("$topic", topicId), ("$user", userId), ("$bot", botId));

    /// <summary>Foydalanuvchining topic_id sini tozalash (topic o'chirilgan bo'lsa).</summary>
    public Task ClearUserTopicAsync(long userId, long botId) =>
        ExecuteAsync("""
            UPDATE users SET topic_id = NULL, updated_at = CURRENT_TIMESTAMP
            WHERE user_id = $user AND bot_id = $bot
            """,
            ("$user", userId), ("$bot", botId));

    /// <summary>Topic ID bo'yicha foydalanuvchini topish (teskari qidiruv).</summary>
    public Task<UserRecord?> GetUserByTopicAsync(long topicId, long botId) =>
        QueryFirstAsync("SELECT * FROM users WHERE topic_id = $topic AND bot_id = $bot", MapUser,
            ("$topic", topicId), ("$bot", botId));

    /// <summary>Topic yopilganda foydalanuvchini 'idle' va 'inactive' holatga o'tkazish.</summary>
    public Task CloseUserTopicAsync(long topicId) =>
        ExecuteAsync("""
            UPDATE users SET is_active = 0, state = 'idle', updated_at = CURRENT_TIMESTAMP
            WHERE topic_id = $topic
            """,
            ("$topic", topicId));

    // ============================================================
    // FAQ
    // ============================================================

    public async Task<string> GetFaqTextAsync() =>
        await QueryFirstAsync("SELECT value FROM settings WHERE key = 'faq_text'", r => r.Text("value"))
        ?? Config.MsgFaqDefault;

    public Task SetFaqTextAsync(string text) =>
        ExecuteAsync("INSERT OR REPLACE INTO settings (key, value) VALUES ('faq_text', $text)",
            ("$text", text));

    // ============================================================
    // BAYRAM KUNLARI
    // ============================================================

    public Task<List<HolidayRecord>> GetHolidaysAsync() =>
        QueryAsync("SELECT * FROM holidays ORDER BY date",
            r => new HolidayRecord(r.Int("id"), r.Text("date"), r.Text("name"), r.IntOrNull("bot_id")));

    public async Task<HashSet<string>> GetHolidayDatesAsync() =>
        (await QueryAsync("SELECT date FROM holidays", r => r.Text("date"))).ToHashSet();

    /// <summary>Yangi bayram kuni qo'shish. Bu sana allaqachon mavjud bo'lsa false qaytaradi.</summary>
    public Task<bool> AddHolidayAsync(string date, string name) =>
        TryInsertAsync("INSERT INTO holidays (date, name) VALUES ($date, $name)",
            ("$date", date), ("$name", name));

    public async Task<bool> RemoveHolidayAsync(string date) =>
        await ExecuteAsync("DELETE FROM holidays WHERE date = $date", ("$date", date)) > 0;

    // ============================================================
    // STATISTIKA
    // ============================================================

    public async Task<BotStats> GetStatsAsync() => new(
        await CountAsync("SELECT COUNT(*) FROM users"),
        await CountAsync("SELECT COUNT(*) FROM users WHERE is_active = 1 AND topic_id IS NOT NULL"),
        await CountAsync("SELECT COUNT(*) FROM users WHERE state = 'connected'"));

    /// <summary>Dashboard uchun kengaytirilgan statistika. botId berilsa filter qiladi.</summary>
    public async Task<DashboardStats> GetDashboardStatsAsync(long? botId)
    {
        // Bitta so'rov ikkala holatga ham xizmat qiladi: bot tanlangan bo'lsa userlar shu bot bilan cheklanadi
        var args = botId is null ? [] : new (string, object?)[] { ("$bot", botId) };
        var userFilter = botId is null ? "" : " AND bot_id = $bot";
        var messageJoin = botId is null
            ? ""
            : " JOIN users u ON u.user_id = m.user_id AND u.bot_id = $bot";

        return new DashboardStats(
            TotalUsers: await CountAsync(
                $"SELECT COUNT(*) FROM users WHERE 1 = 1{userFilter}", args),
            TodayNewUsers: await CountAsync(
                $"SELECT COUNT(*) FROM users WHERE DATE(created_at) = DATE('now'){userFilter}", args),
            TotalMessages: await CountAsync(
                $"SELECT COUNT(*) FROM messages m{messageJoin}", args),
            TodayMessages: await CountAsync(
                $"SELECT COUNT(*) FROM messages m{messageJoin} WHERE DATE(m.created_at) = DATE('now')", args),
            UnansweredChats: await CountAsync($"""
                SELECT COUNT(DISTINCT m.user_id) FROM messages m{messageJoin}
                WHERE m.direction = 'incoming'
                AND NOT EXISTS (
                    SELECT 1 FROM messages m2
                    WHERE m2.user_id = m.user_id
                    AND m2.direction = 'outgoing'
                    AND m2.created_at > m.created_at
                )
                AND m.created_at = (
                    SELECT MAX(created_at) FROM messages
                    WHERE user_id = m.user_id
                )
                """, args),
            ActiveChats: await CountAsync(
                $"SELECT COUNT(*) FROM users WHERE state = 'connected'{userFilter}", args));
    }

    // ============================================================
    // XABARLAR
    // ============================================================

    /// <summary>Xabarni bazaga saqlash. Message ID qaytaradi.</summary>
    public Task<long> SaveMessageAsync(
        long userId, string direction, string contentType, string content,
        string caption = "", long? operatorId = null, long botId = 1) =>
        InsertAsync("""
            INSERT INTO messages (user_id, direction, content_type, content, caption, operator_id, bot_id)
            VALUES ($user, $direction, $type, $content, $caption, $operator, $bot)
            """,
            ("$user", userId), ("$direction", direction), ("$type", contentType), ("$content", content),
            ("$caption", caption), ("$operator", operatorId), ("$bot", botId));

    /// <summary>Mijoz bilan yozishmalar tarixini olish.</summary>
    public Task<List<MessageRecord>> GetMessagesAsync(long userId, long limit, long offset, long botId) =>
        QueryAsync("""
            SELECT * FROM messages
            WHERE user_id = $user AND bot_id = $bot
            ORDER BY created_at ASC
            LIMIT $limit OFFSET $offset
            """,
            r => new MessageRecord(
                r.Int("id"), r.Int("user_id"), r.Text("direction"), r.TextOrNull("content_type"),
                r.TextOrNull("content"), r.TextOrNull("caption"), r.IntOrNull("operator_id"),
                r.TextOrNull("created_at"), r.IntOrNull("bot_id")),
            ("$user", userId), ("$bot", botId), ("$limit", limit), ("$offset", offset));

    /// <summary>Barcha chatlar ro'yxatini olish (oxirgi xabar bilan).</summary>
    public Task<List<ChatRecord>> GetChatsListAsync(long botId) =>
        QueryAsync("""
            SELECT
                u.user_id,
                u.username,
                u.full_name,
                u.is_active,
                u.state,
                m.content AS last_message,
                m.content_type AS last_message_type,
                m.created_at AS last_message_time,
                (SELECT COUNT(*) FROM messages
                 WHERE user_id = u.user_id AND bot_id = $bot
                 AND direction = 'incoming'
                 AND created_at > COALESCE(
                     (SELECT MAX(created_at) FROM messages
                      WHERE user_id = u.user_id AND bot_id = $bot AND direction = 'outgoing'),
                     '1970-01-01'
                 )
                ) AS unread_count
            FROM users u
            LEFT JOIN messages m ON m.id = (
                SELECT id FROM messages
                WHERE user_id = u.user_id AND bot_id = $bot
                ORDER BY created_at DESC LIMIT 1
            )
            WHERE u.topic_id IS NOT NULL AND u.bot_id = $bot
            ORDER BY
                CASE WHEN u.state = 'connected' THEN 0 ELSE 1 END,
                m.created_at DESC
            """,
            r => new ChatRecord(
                r.Int("user_id"), r.TextOrNull("username"), r.TextOrNull("full_name"),
                r.IntOrNull("is_active"), r.TextOrNull("state"), r.TextOrNull("last_message"),
                r.TextOrNull("last_message_type"), r.TextOrNull("last_message_time"), r.Int("unread_count")),
            ("$bot", botId));

    // ============================================================
    // OPERATORLAR (lokal auth)
    // ============================================================

    private static OperatorRecord MapOperator(Row r) => new(
        r.Int("id"), r.Text("username"), r.TextOrNull("full_name"), r.TextOrNull("password_hash"),
        r.TextOrNull("totp_secret"), r.TextOrNull("platform_role"), r.IntOrNull("is_active"),
        r.TextOrNull("last_login"), r.TextOrNull("created_at"));

    public async Task<OperatorRecord?> CreateOperatorAsync(
        string username, string fullName, string platformRole)
    {
        await ExecuteAsync("""
            INSERT INTO operators (username, full_name, platform_role)
            VALUES ($username, $fullName, $role)
            ON CONFLICT(username) DO UPDATE SET
                full_name = excluded.full_name,
                platform_role = excluded.platform_role
            """,
            ("$username", username), ("$fullName", fullName), ("$role", platformRole));
        return await GetOperatorByUsernameAsync(username);
    }

    public Task<OperatorRecord?> GetOperatorByUsernameAsync(string username) =>
        QueryFirstAsync("SELECT * FROM operators WHERE username = $username", MapOperator,
            ("$username", username));

    public Task UpdateOperatorPasswordAsync(long operatorId, string passwordHash) =>
        ExecuteAsync("UPDATE operators SET password_hash = $hash WHERE id = $id",
            ("$hash", passwordHash), ("$id", operatorId));

    /// <summary>Operator 2FA maxfiy kalitini o'rnatish yoki o'chirish (null).</summary>
    public Task UpdateOperatorTotpSecretAsync(long operatorId, string? totpSecret) =>
        ExecuteAsync("UPDATE operators SET totp_secret = $secret WHERE id = $id",
            ("$secret", totpSecret), ("$id", operatorId));

    public Task UpdateOperatorLastLoginAsync(long operatorId) =>
        ExecuteAsync("UPDATE operators SET last_login = CURRENT_TIMESTAMP WHERE id = $id",
            ("$id", operatorId));

    public Task<List<OperatorRecord>> GetAllOperatorsAsync() =>
        QueryAsync("SELECT * FROM operators ORDER BY created_at DESC", MapOperator);

    // ============================================================
    // OPERATOR-BOT MAPPING
    // ============================================================

    public Task<List<OperatorBotMapping>> GetOperatorBotMappingsAsync() =>
        QueryAsync("""
            SELECT ob.operator_id, ob.bot_id, o.username, o.full_name, b.name AS bot_name
            FROM operator_bots ob
            JOIN operators o ON ob.operator_id = o.id
            JOIN bots b ON ob.bot_id = b.id
            ORDER BY o.username
            """,
            r => new OperatorBotMapping(
                r.Int("operator_id"), r.Int("bot_id"), r.Text("username"), r.TextOrNull("full_name"),
                r.Text("bot_name")));

    /// <summary>Yangi bog'lanish qo'shish. Allaqachon mavjud bo'lsa false qaytaradi.</summary>
    public Task<bool> CreateOperatorBotMappingAsync(long operatorId, long botId) =>
        TryInsertAsync("INSERT INTO operator_bots (operator_id, bot_id) VALUES ($operator, $bot)",
            ("$operator", operatorId), ("$bot", botId));

    public async Task<bool> DeleteOperatorBotMappingAsync(long operatorId, long botId) =>
        await ExecuteAsync("DELETE FROM operator_bots WHERE operator_id = $operator AND bot_id = $bot",
            ("$operator", operatorId), ("$bot", botId)) > 0;

    /// <summary>Operatorga ruxsat berilgan bot ID larini olish.</summary>
    public async Task<long[]> GetBotIdsForOperatorAsync(long operatorId) =>
    [
        .. await QueryAsync("SELECT bot_id FROM operator_bots WHERE operator_id = $operator",
            r => r.Int("bot_id"), ("$operator", operatorId)),
    ];

    // ============================================================
    // TAYYOR JAVOBLAR
    // ============================================================

    public Task<List<CannedResponseRecord>> GetCannedResponsesAsync() =>
        QueryAsync("SELECT * FROM canned_responses ORDER BY category, title",
            r => new CannedResponseRecord(
                r.Int("id"), r.Text("title"), r.Text("text"), r.TextOrNull("category"),
                r.TextOrNull("created_at")));

    public Task<long> CreateCannedResponseAsync(string title, string text, string category) =>
        InsertAsync("INSERT INTO canned_responses (title, text, category) VALUES ($title, $text, $category)",
            ("$title", title), ("$text", text), ("$category", category));

    public async Task<bool> DeleteCannedResponseAsync(long id) =>
        await ExecuteAsync("DELETE FROM canned_responses WHERE id = $id", ("$id", id)) > 0;

    // ============================================================
    // KO'P BOTLI TIZIM
    // ============================================================

    private static BotRecord MapBot(Row r) => new(
        r.Int("id"), r.Text("name"), r.Text("token"), r.TextOrNull("username"), r.Int("group_id"),
        r.TextOrNull("description"), r.TextOrNull("color"), r.TextOrNull("faq_text"),
        r.IntOrNull("is_active"), r.TextOrNull("created_at"));

    public Task<List<BotRecord>> GetAllBotsAsync() =>
        QueryAsync("SELECT * FROM bots ORDER BY id ASC", MapBot);

    public Task<BotRecord?> GetBotAsync(long botId) =>
        QueryFirstAsync("SELECT * FROM bots WHERE id = $id", MapBot, ("$id", botId));

    public Task<long> CreateBotAsync(
        string name, string token, long groupId,
        string username = "", string description = "", string color = "#0088cc") =>
        InsertAsync("""
            INSERT INTO bots (name, token, username, group_id, description, color)
            VALUES ($name, $token, $username, $group, $description, $color)
            """,
            ("$name", name), ("$token", token), ("$username", username), ("$group", groupId),
            ("$description", description), ("$color", color));

    public async Task<bool> UpdateBotAsync(
        long botId, string name, string token, long groupId,
        string username, string description, string color, long isActive) =>
        await ExecuteAsync("""
            UPDATE bots SET name = $name, token = $token, group_id = $group, username = $username,
                description = $description, color = $color, is_active = $active
            WHERE id = $id
            """,
            ("$name", name), ("$token", token), ("$group", groupId), ("$username", username),
            ("$description", description), ("$color", color), ("$active", isActive), ("$id", botId)) > 0;

    public async Task<bool> DeleteBotAsync(long botId) =>
        await ExecuteAsync("DELETE FROM bots WHERE id = $id", ("$id", botId)) > 0;

    // ============================================================

    /// <summary>INSERT; UNIQUE/PRIMARY KEY buzilsa false qaytaradi.</summary>
    private async Task<bool> TryInsertAsync(string sql, params (string, object?)[] args)
    {
        try
        {
            await ExecuteAsync(sql, args);
            return true;
        }
        catch (SqliteException e) when (e.SqliteErrorCode == SqliteConstraint)
        {
            return false;
        }
    }
}
