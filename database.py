"""
Telegram Support Bot - Ma'lumotlar bazasi moduli.

SQLite yordamida foydalanuvchilar, sozlamalar va bayram kunlarini boshqaradi.
Barcha operatsiyalar asinxron (async) rejimda ishlaydi.
"""

import aiosqlite
import logging
from config import DATABASE_PATH, MSG_FAQ_DEFAULT, STATE_IDLE

logger = logging.getLogger(__name__)


# ============================================================
# BAZANI YARATISH / BOSHLASH
# ============================================================

async def init_db():
    """Ma'lumotlar bazasini yaratish va dastlabki malumotlarni kiritish."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        # Foydalanuvchilar jadvali
        await db.execute("""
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
        """)

        # Sozlamalar jadvali (FAQ matni va boshqalar)
        await db.execute("""
            CREATE TABLE IF NOT EXISTS settings (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            )
        """)

        # Bayram kunlari jadvali
        await db.execute("""
            CREATE TABLE IF NOT EXISTS holidays (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                date TEXT NOT NULL UNIQUE,
                name TEXT NOT NULL,
                bot_id INTEGER DEFAULT NULL
            )
        """)

        # Standart FAQ matnini kiritish (agar hali yoq bo'lsa)
        await db.execute(
            "INSERT OR IGNORE INTO settings (key, value) VALUES (?, ?)",
            ("faq_text", MSG_FAQ_DEFAULT)
        )

        # O'zbekiston bayram kunlarini kiritish (2026 yil)
        default_holidays = [
            ("2026-01-01", "New Year"),
            ("2026-03-08", "Women's Day"),
            ("2026-03-21", "Navruz Holiday"),
            ("2026-03-22", "Navruz Holiday (Day 2)"),
            ("2026-05-09", "Day of Memory and Honour"),
            ("2026-09-01", "Independence Day"),
            ("2026-10-01", "Teachers' Day"),
            ("2026-12-08", "Constitution Day"),
        ]
        for date_str, name in default_holidays:
            await db.execute(
                "INSERT OR IGNORE INTO holidays (date, name) VALUES (?, ?)",
                (date_str, name)
            )

        # ---- Phase 2 jadvallar ----

        # Xabarlar tarixi (web panel uchun)
        await db.execute("""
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
        """)

        # Operatorlar (lokal login orqali)
        await db.execute("""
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
        """)

        # Role-based mappings can be added here if needed in the future.

        # Tayyor javoblar
        await db.execute("""
            CREATE TABLE IF NOT EXISTS canned_responses (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                title TEXT NOT NULL,
                text TEXT NOT NULL,
                category TEXT DEFAULT '',
                created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
            )
        """)

        # Indekslar - tezkor qidiruv uchun
        await db.execute(
            "CREATE INDEX IF NOT EXISTS idx_messages_user_id ON messages(user_id)"
        )
        await db.execute(
            "CREATE INDEX IF NOT EXISTS idx_messages_created ON messages(created_at)"
        )

        # ---- Phase 3 jadvallar ----
        
        # Botlar ro'yxati
        await db.execute("""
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
        """)

        # Operator ↔ Bot bog'lanishi (manual biriktirish uchun)
        await db.execute("""
            CREATE TABLE IF NOT EXISTS operator_bots (
                operator_id INTEGER NOT NULL,
                bot_id INTEGER NOT NULL,
                PRIMARY KEY (operator_id, bot_id)
            )
        """)

        # ---- Xavfsiz migratsiyalar (agar oldingi baza bo'lsa) ----
        for table in ["users", "messages"]:
            try:
                await db.execute(f"ALTER TABLE {table} ADD COLUMN bot_id INTEGER DEFAULT 1")
            except Exception:
                pass  # Ustun allaqachon mavjud
        try:
            await db.execute("ALTER TABLE holidays ADD COLUMN bot_id INTEGER DEFAULT NULL")
        except Exception:
            pass

        # Operator migratsiyalari

        try:
            await db.execute("ALTER TABLE operators ADD COLUMN password_hash TEXT DEFAULT NULL")
        except Exception:
            pass
        try:
            await db.execute("ALTER TABLE operators ADD COLUMN totp_secret TEXT DEFAULT NULL")
        except Exception:
            pass

        # Boshlang'ich adminlarni qo'shish (faqat bir marta ishlaydi, IGNORE orqali)
        await db.execute(
            "INSERT OR IGNORE INTO operators (username, full_name, platform_role) VALUES (?, ?, ?)",
            ("admin1", "System Admin", "admin")
        )
        await db.execute(
            "INSERT OR IGNORE INTO operators (username, full_name, platform_role) VALUES (?, ?, ?)",
            ("admin2", "Manager", "admin")
        )

        await db.commit()
        logger.info("Database initialized successfully.")


# ============================================================
# FOYDALANUVCHILAR BILAN ISHLASH
# ============================================================

async def get_user(user_id: int, bot_id: int = 1) -> dict | None:
    """Foydalanuvchini ID va bot_id bo'yicha olish."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        db.row_factory = aiosqlite.Row
        async with db.execute(
            "SELECT * FROM users WHERE user_id = ? AND bot_id = ?", (user_id, bot_id)
        ) as cursor:
            row = await cursor.fetchone()
            return dict(row) if row else None


async def create_or_update_user(
    user_id: int, username: str, full_name: str, bot_id: int = 1
) -> dict:
    """
    Foydalanuvchini yaratish yoki mavjud bo'lsa username/full_name ni yangilash.
    State o'zgarmaydi (mavjud foydalanuvchi uchun).
    """
    async with aiosqlite.connect(DATABASE_PATH) as db:
        await db.execute(
            """INSERT INTO users (user_id, bot_id, username, full_name, state)
               VALUES (?, ?, ?, ?, ?)
               ON CONFLICT(user_id, bot_id) DO UPDATE SET
                   username = excluded.username,
                   full_name = excluded.full_name,
                   updated_at = CURRENT_TIMESTAMP
            """,
            (user_id, bot_id, username, full_name, STATE_IDLE)
        )
        await db.commit()

    return await get_user(user_id, bot_id)


async def update_user_state(user_id: int, state: str, bot_id: int = 1):
    """Foydalanuvchi holatini (state) yangilash."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        await db.execute(
            "UPDATE users SET state = ?, updated_at = CURRENT_TIMESTAMP WHERE user_id = ? AND bot_id = ?",
            (state, user_id, bot_id)
        )
        await db.commit()


async def update_user_topic(user_id: int, topic_id: int, bot_id: int = 1):
    """Foydalanuvchiga topic (mavzu) biriktirish va aktivlashtirish."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        await db.execute(
            """UPDATE users 
               SET topic_id = ?, is_active = 1, updated_at = CURRENT_TIMESTAMP 
               WHERE user_id = ? AND bot_id = ?""",
            (topic_id, user_id, bot_id)
        )
        await db.commit()


async def clear_user_topic(user_id: int, bot_id: int = 1):
    """Foydalanuvchining topic_id sini tozalash (topic o'chirilgan bo'lsa)."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        await db.execute(
            """UPDATE users 
               SET topic_id = NULL, updated_at = CURRENT_TIMESTAMP 
               WHERE user_id = ? AND bot_id = ?""",
            (user_id, bot_id)
        )
        await db.commit()


async def get_user_by_topic(topic_id: int, bot_id: int = 1) -> dict | None:
    """Topic ID bo'yicha foydalanuvchini topish (teskari qidiruv)."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        db.row_factory = aiosqlite.Row
        async with db.execute(
            "SELECT * FROM users WHERE topic_id = ? AND bot_id = ?", (topic_id, bot_id)
        ) as cursor:
            row = await cursor.fetchone()
            return dict(row) if row else None


async def close_user_topic(topic_id: int):
    """Topic yopilganda foydalanuvchini 'idle' va 'inactive' holatga o'tkazish."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        await db.execute(
            """UPDATE users 
               SET is_active = 0, state = 'idle', updated_at = CURRENT_TIMESTAMP 
               WHERE topic_id = ?""",
            (topic_id,)
        )
        await db.commit()


# ============================================================
# FAQ BILAN ISHLASH
# ============================================================

async def get_faq_text() -> str:
    """FAQ matnini bazadan olish."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        async with db.execute(
            "SELECT value FROM settings WHERE key = 'faq_text'"
        ) as cursor:
            row = await cursor.fetchone()
            return row[0] if row else MSG_FAQ_DEFAULT


async def set_faq_text(text: str):
    """FAQ matnini yangilash."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        await db.execute(
            "INSERT OR REPLACE INTO settings (key, value) VALUES ('faq_text', ?)",
            (text,)
        )
        await db.commit()


# ============================================================
# BAYRAM KUNLARI BILAN ISHLASH
# ============================================================

async def get_holidays() -> list[dict]:
    """Barcha bayram kunlari ro'yxatini olish (sanasi bo'yicha tartiblangan)."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        db.row_factory = aiosqlite.Row
        async with db.execute(
            "SELECT * FROM holidays ORDER BY date"
        ) as cursor:
            rows = await cursor.fetchall()
            return [dict(row) for row in rows]


async def get_holiday_dates() -> set[str]:
    """Faqat bayram sanalarini (set) olish - tezkor tekshirish uchun."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        async with db.execute("SELECT date FROM holidays") as cursor:
            rows = await cursor.fetchall()
            return {row[0] for row in rows}


async def add_holiday(date_str: str, name: str) -> bool:
    """Yangi bayram kuni qo'shish. Muvaffaqiyatli bo'lsa True qaytaradi."""
    try:
        async with aiosqlite.connect(DATABASE_PATH) as db:
            await db.execute(
                "INSERT INTO holidays (date, name) VALUES (?, ?)",
                (date_str, name)
            )
            await db.commit()
        return True
    except aiosqlite.IntegrityError:
        return False  # Bu sana allaqachon mavjud


async def remove_holiday(date_str: str) -> bool:
    """Bayram kunini o'chirish. Muvaffaqiyatli bo'lsa True qaytaradi."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        cursor = await db.execute(
            "DELETE FROM holidays WHERE date = ?", (date_str,)
        )
        await db.commit()
        return cursor.rowcount > 0


# ============================================================
# STATISTIKA
# ============================================================

async def get_stats() -> dict:
    """Bot statistikasini olish."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        # Jami foydalanuvchilar
        async with db.execute("SELECT COUNT(*) FROM users") as cursor:
            total_users = (await cursor.fetchone())[0]

        # Faol foydalanuvchilar (topic ochiq)
        async with db.execute(
            "SELECT COUNT(*) FROM users WHERE is_active = 1 AND topic_id IS NOT NULL"
        ) as cursor:
            active_users = (await cursor.fetchone())[0]

        # Hozir ulangan (connected) foydalanuvchilar
        async with db.execute(
            "SELECT COUNT(*) FROM users WHERE state = 'connected'"
        ) as cursor:
            connected_users = (await cursor.fetchone())[0]

        return {
            "total_users": total_users,
            "active_users": active_users,
            "connected_users": connected_users,
        }


# ============================================================
# XABARLAR BILAN ISHLASH (Phase 2)
# ============================================================

async def save_message(
    user_id: int,
    direction: str,
    content_type: str = "text",
    content: str = "",
    caption: str = "",
    operator_id: int | None = None,
    bot_id: int = 1,
) -> int:
    """Xabarni bazaga saqlash. Message ID qaytaradi."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        cursor = await db.execute(
            """INSERT INTO messages
               (user_id, direction, content_type, content, caption, operator_id, bot_id)
               VALUES (?, ?, ?, ?, ?, ?, ?)""",
            (user_id, direction, content_type, content, caption, operator_id, bot_id)
        )
        await db.commit()
        return cursor.lastrowid


async def get_messages(
    user_id: int, limit: int = 50, offset: int = 0, bot_id: int = 1
) -> list[dict]:
    """Mijoz bilan yozishmalar tarixini olish."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        db.row_factory = aiosqlite.Row
        async with db.execute(
            """SELECT * FROM messages 
               WHERE user_id = ? AND bot_id = ?
               ORDER BY created_at ASC
               LIMIT ? OFFSET ?""",
            (user_id, bot_id, limit, offset)
        ) as cursor:
            rows = await cursor.fetchall()
            return [dict(row) for row in rows]


async def get_chats_list(bot_id: int = 1) -> list[dict]:
    """
    Barcha chatlar ro'yxatini olish (oxirgi xabar bilan).
    """
    async with aiosqlite.connect(DATABASE_PATH) as db:
        db.row_factory = aiosqlite.Row
        async with db.execute("""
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
                 WHERE user_id = u.user_id AND bot_id = ?
                 AND direction = 'incoming'
                 AND created_at > COALESCE(
                     (SELECT MAX(created_at) FROM messages 
                      WHERE user_id = u.user_id AND bot_id = ? AND direction = 'outgoing'),
                     '1970-01-01'
                 )
                ) AS unread_count
            FROM users u
            LEFT JOIN messages m ON m.id = (
                SELECT id FROM messages 
                WHERE user_id = u.user_id AND bot_id = ?
                ORDER BY created_at DESC LIMIT 1
            )
            WHERE u.topic_id IS NOT NULL AND u.bot_id = ?
            ORDER BY 
                CASE WHEN u.state = 'connected' THEN 0 ELSE 1 END,
                m.created_at DESC
        """, (bot_id, bot_id, bot_id, bot_id)) as cursor:
            rows = await cursor.fetchall()
            return [dict(row) for row in rows]


# ============================================================
# OPERATORLAR BILAN ISHLASH (Lokal Auth)
# ============================================================

async def create_operator(
    username: str,
    full_name: str = "",
    platform_role: str = "operator"
) -> dict:
    """Yangi operator qo'shish."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        await db.execute(
            """INSERT INTO operators (username, full_name, platform_role)
               VALUES (?, ?, ?)
               ON CONFLICT(username) DO UPDATE SET
                   full_name = excluded.full_name,
                   platform_role = excluded.platform_role
            """,
            (username, full_name, platform_role)
        )
        await db.commit()

    return await get_operator_by_username(username)


async def get_operator_by_username(username: str) -> dict | None:
    """Username bo'yicha operatorni olish."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        db.row_factory = aiosqlite.Row
        async with db.execute(
            "SELECT * FROM operators WHERE username = ?",
            (username,)
        ) as cursor:
            row = await cursor.fetchone()
            return dict(row) if row else None


async def update_operator_password(operator_id: int, password_hash: str):
    """Operator parolini yangilash (birinchi marta kirish uchun)."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        await db.execute(
            "UPDATE operators SET password_hash = ? WHERE id = ?",
            (password_hash, operator_id)
        )
        await db.commit()


async def update_operator_totp_secret(operator_id: int, totp_secret: str | None):
    """Operator 2FA maxfiy kalitini o'rnatish yoki o'chirish."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        await db.execute(
            "UPDATE operators SET totp_secret = ? WHERE id = ?",
            (totp_secret, operator_id)
        )
        await db.commit()


async def update_operator_last_login(operator_id: int):
    """Operator oxirgi kirish vaqtini yangilash."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        await db.execute(
            "UPDATE operators SET last_login = CURRENT_TIMESTAMP WHERE id = ?",
            (operator_id,)
        )
        await db.commit()


async def get_all_operators() -> list[dict]:
    """Barcha operatorlar ro'yxatini olish."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        db.row_factory = aiosqlite.Row
        async with db.execute(
            "SELECT * FROM operators ORDER BY created_at DESC"
        ) as cursor:
            rows = await cursor.fetchall()
            return [dict(row) for row in rows]


# ============================================================
# ROL-BOT MAPPING (Phase 2/3)
# ============================================================

async def get_operator_bot_mappings() -> list[dict]:
    """Barcha operator-bot bog'lanishlarni olish."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        db.row_factory = aiosqlite.Row
        async with db.execute(
            """SELECT ob.operator_id, ob.bot_id, o.username, o.full_name, b.name as bot_name 
               FROM operator_bots ob
               JOIN operators o ON ob.operator_id = o.id
               JOIN bots b ON ob.bot_id = b.id
               ORDER BY o.username"""
        ) as cursor:
            rows = await cursor.fetchall()
            return [dict(row) for row in rows]


async def create_operator_bot_mapping(operator_id: int, bot_id: int) -> bool:
    """Yangi operator-bot mapping qo'shish."""
    try:
        async with aiosqlite.connect(DATABASE_PATH) as db:
            await db.execute(
                "INSERT INTO operator_bots (operator_id, bot_id) VALUES (?, ?)",
                (operator_id, bot_id)
            )
            await db.commit()
        return True
    except aiosqlite.IntegrityError:
        return False


async def delete_operator_bot_mapping(operator_id: int, bot_id: int) -> bool:
    """Operator-bot mapping o'chirish."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        cursor = await db.execute(
            "DELETE FROM operator_bots WHERE operator_id = ? AND bot_id = ?", 
            (operator_id, bot_id)
        )
        await db.commit()
        return cursor.rowcount > 0


async def get_bot_ids_for_operator(operator_id: int) -> list[int]:
    """Operator ruxsat berilgan bot ID larini olish."""
    if not operator_id:
        return []
    async with aiosqlite.connect(DATABASE_PATH) as db:
        async with db.execute(
            "SELECT bot_id FROM operator_bots WHERE operator_id = ?",
            (operator_id,)
        ) as cursor:
            rows = await cursor.fetchall()
            return [row[0] for row in rows]


# ============================================================
# TAYYOR JAVOBLAR (Phase 2)
# ============================================================

async def get_canned_responses() -> list[dict]:
    """Barcha tayyor javoblar ro'yxatini olish."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        db.row_factory = aiosqlite.Row
        async with db.execute(
            "SELECT * FROM canned_responses ORDER BY category, title"
        ) as cursor:
            rows = await cursor.fetchall()
            return [dict(row) for row in rows]


async def create_canned_response(
    title: str, text: str, category: str = ""
) -> int:
    """Yangi tayyor javob qo'shish. ID qaytaradi."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        cursor = await db.execute(
            "INSERT INTO canned_responses (title, text, category) VALUES (?, ?, ?)",
            (title, text, category)
        )
        await db.commit()
        return cursor.lastrowid


async def delete_canned_response(response_id: int) -> bool:
    """Tayyor javobni o'chirish."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        cursor = await db.execute(
            "DELETE FROM canned_responses WHERE id = ?", (response_id,)
        )
        await db.commit()
        return cursor.rowcount > 0


# ============================================================
# KENGAYTIRILGAN STATISTIKA (Phase 2)
# ============================================================

async def get_dashboard_stats(bot_id: int = None) -> dict:
    """Dashboard uchun kengaytirilgan statistika. bot_id berilsa filter qiladi."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        # bot_id filter parametrlari
        bot_filter_users = ""
        bot_filter_messages = ""
        params_users = ()
        params_messages = ()

        if bot_id is not None:
            bot_filter_users = " WHERE bot_id = ?"
            params_users = (bot_id,)
            bot_filter_messages = " AND u.bot_id = ?"
            params_messages = (bot_id,)

        # Jami foydalanuvchilar
        async with db.execute(
            f"SELECT COUNT(*) FROM users{bot_filter_users}", params_users
        ) as c:
            total_users = (await c.fetchone())[0]

        # Bugungi yangi foydalanuvchilar
        today_user_q = "SELECT COUNT(*) FROM users WHERE DATE(created_at) = DATE('now')"
        if bot_id is not None:
            today_user_q += " AND bot_id = ?"
        async with db.execute(today_user_q, params_users) as c:
            today_new_users = (await c.fetchone())[0]

        # Jami xabarlar
        if bot_id is not None:
            msg_q = """SELECT COUNT(*) FROM messages m
                       JOIN users u ON u.user_id = m.user_id AND u.bot_id = ?"""
            msg_params = (bot_id,)
        else:
            msg_q = "SELECT COUNT(*) FROM messages"
            msg_params = ()

        async with db.execute(msg_q, msg_params) as c:
            total_messages = (await c.fetchone())[0]

        # Bugungi xabarlar
        if bot_id is not None:
            tmsg_q = """SELECT COUNT(*) FROM messages m
                        JOIN users u ON u.user_id = m.user_id AND u.bot_id = ?
                        WHERE DATE(m.created_at) = DATE('now')"""
            tmsg_params = (bot_id,)
        else:
            tmsg_q = "SELECT COUNT(*) FROM messages WHERE DATE(created_at) = DATE('now')"
            tmsg_params = ()

        async with db.execute(tmsg_q, tmsg_params) as c:
            today_messages = (await c.fetchone())[0]

        # Javob berilmagan chatlar soni
        if bot_id is not None:
            unanswered_q = """
                SELECT COUNT(DISTINCT m.user_id) FROM messages m
                JOIN users u ON u.user_id = m.user_id AND u.bot_id = ?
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
            """
            unanswered_params = (bot_id,)
        else:
            unanswered_q = """
                SELECT COUNT(DISTINCT user_id) FROM messages m
                WHERE direction = 'incoming'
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
            """
            unanswered_params = ()

        async with db.execute(unanswered_q, unanswered_params) as c:
            unanswered = (await c.fetchone())[0]

        # Faol chatlar (connected)
        active_q = "SELECT COUNT(*) FROM users WHERE state = 'connected'"
        if bot_id is not None:
            active_q += " AND bot_id = ?"
            active_params = (bot_id,)
        else:
            active_params = ()

        async with db.execute(active_q, active_params) as c:
            active_chats = (await c.fetchone())[0]

        return {
            "total_users": total_users,
            "today_new_users": today_new_users,
            "total_messages": total_messages,
            "today_messages": today_messages,
            "unanswered_chats": unanswered,
            "active_chats": active_chats,
        }

# ============================================================
# KO'P BOTLI TIZIM (Phase 3)
# ============================================================

async def get_all_bots() -> list[dict]:
    """Barcha botlarni olish."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        db.row_factory = aiosqlite.Row
        async with db.execute("SELECT * FROM bots ORDER BY id ASC") as cursor:
            rows = await cursor.fetchall()
            return [dict(row) for row in rows]

async def get_bot(bot_id: int) -> dict | None:
    """ID bo'yicha botni olish."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        db.row_factory = aiosqlite.Row
        async with db.execute("SELECT * FROM bots WHERE id = ?", (bot_id,)) as cursor:
            row = await cursor.fetchone()
            return dict(row) if row else None

async def create_bot(
    name: str, token: str, group_id: int, 
    username: str = "", description: str = "", color: str = "#0088cc"
) -> int:
    """Yangi bot qo'shish."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        cursor = await db.execute(
            """INSERT INTO bots (name, token, username, group_id, description, color) 
               VALUES (?, ?, ?, ?, ?, ?)""",
            (name, token, username, group_id, description, color)
        )
        await db.commit()
        return cursor.lastrowid

async def update_bot(
    bot_id: int, name: str, token: str, group_id: int, 
    username: str, description: str, color: str, is_active: int
) -> bool:
    """Bot malumotlarini yangilash."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        cursor = await db.execute(
            """UPDATE bots SET name=?, token=?, group_id=?, username=?, 
               description=?, color=?, is_active=? WHERE id=?""",
            (name, token, group_id, username, description, color, is_active, bot_id)
        )
        await db.commit()
        return cursor.rowcount > 0

async def delete_bot(bot_id: int) -> bool:
    """Botni o'chirish."""
    async with aiosqlite.connect(DATABASE_PATH) as db:
        cursor = await db.execute("DELETE FROM bots WHERE id=?", (bot_id,))
        await db.commit()
        return cursor.rowcount > 0
