"""
Telegram Support Bot - Asosiy entry point.

Botni ishga tushirish uchun:
    python bot.py

Avval .env faylini yarating va BOT_TOKEN hamda GROUP_ID ni kiriting.
"""

import logging
from telegram.ext import (
    Application,
    CommandHandler,
    CallbackQueryHandler,
    MessageHandler,
    filters,
)

from config import BOT_TOKEN, GROUP_ID, CB_FAQ, CB_CONNECT, CB_BACK
from database import init_db
from handlers.start import start_command, connect_callback, back_callback
from handlers.faq import faq_callback
from handlers.user_message import handle_user_message
from handlers.admin_reply import (
    handle_admin_reply,
    set_faq_command,
    add_holiday_command,
    remove_holiday_command,
    holidays_command,
    stats_command,
    close_command,
)

# Logging sozlamasi
logging.basicConfig(
    format="%(asctime)s - %(name)s - %(levelname)s - %(message)s",
    level=logging.INFO,
)
# Uchinchi tomon kutubxonalarning ortiqcha loglarini pasaytirish
logging.getLogger("httpx").setLevel(logging.WARNING)
logging.getLogger("httpcore").setLevel(logging.WARNING)

logger = logging.getLogger(__name__)


async def post_init(application: Application):
    """Bot ishga tushgandan keyin - bazani yaratish va bot malumotlarini chiqarish."""
    await init_db()

    bot_info = await application.bot.get_me()
    logger.info(
        f"✅ Bot ishga tushdi: @{bot_info.username} ({bot_info.full_name})"
    )
    logger.info(f"📂 Guruh ID: {GROUP_ID}")


def main():
    """Botni ishga tushirish."""
    # ---- Tekshiruvlar ----
    if not BOT_TOKEN:
        logger.error(
            "❌ BOT_TOKEN topilmadi! "
            ".env fayliga BOT_TOKEN ni kiriting."
        )
        return

    if not GROUP_ID:
        logger.error(
            "❌ GROUP_ID topilmadi! "
            ".env fayliga GROUP_ID ni kiriting."
        )
        return

    # ---- Application yaratish ----
    app = (
        Application.builder()
        .token(BOT_TOKEN)
        .post_init(post_init)
        .build()
    )

    # ============================================================
    # SHAXSIY CHAT HANDLERLARI (Mijoz tomoni)
    # ============================================================

    # /start buyrug'i (faqat shaxsiy chatda)
    app.add_handler(
        CommandHandler("start", start_command, filters=filters.ChatType.PRIVATE)
    )

    # Tugmalar (Callback Query)
    app.add_handler(
        CallbackQueryHandler(faq_callback, pattern=f"^{CB_FAQ}$")
    )
    app.add_handler(
        CallbackQueryHandler(connect_callback, pattern=f"^{CB_CONNECT}$")
    )
    app.add_handler(
        CallbackQueryHandler(back_callback, pattern=f"^{CB_BACK}$")
    )

    # Foydalanuvchi xabarlari (barcha turlar: matn, rasm, video, fayl, ...)
    app.add_handler(
        MessageHandler(
            filters.ChatType.PRIVATE & ~filters.COMMAND,
            handle_user_message,
        )
    )

    # ============================================================
    # GURUH HANDLERLARI (Operator tomoni)
    # ============================================================

    group_filter = filters.Chat(GROUP_ID)

    # Admin buyruqlari
    app.add_handler(
        CommandHandler("set_faq", set_faq_command, filters=group_filter)
    )
    app.add_handler(
        CommandHandler("add_holiday", add_holiday_command, filters=group_filter)
    )
    app.add_handler(
        CommandHandler(
            "remove_holiday", remove_holiday_command, filters=group_filter
        )
    )
    app.add_handler(
        CommandHandler("holidays", holidays_command, filters=group_filter)
    )
    app.add_handler(
        CommandHandler("stats", stats_command, filters=group_filter)
    )
    app.add_handler(
        CommandHandler("close", close_command, filters=group_filter)
    )

    # Operatorlarning javoblari (topic ichidagi barcha xabarlar)
    app.add_handler(
        MessageHandler(
            group_filter
            & ~filters.COMMAND
            & ~filters.StatusUpdate.ALL,
            handle_admin_reply,
        )
    )

    # ---- Botni ishga tushirish ----
    logger.info("🚀 Bot ishga tushmoqda...")
    app.run_polling(drop_pending_updates=True)


if __name__ == "__main__":
    main()
