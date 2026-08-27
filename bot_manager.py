"""
Multi-Bot Manager for Telegram Support Platform.
Handles dynamic creation, starting, and stopping of multiple Telegram bots.
"""

import logging
from telegram.ext import (
    Application, CommandHandler, CallbackQueryHandler,
    MessageHandler, filters
)

from database import get_all_bots
from handlers.start import start_command, connect_callback, back_callback
from handlers.faq import faq_callback
from handlers.user_message import handle_user_message
from handlers.admin_reply import (
    handle_admin_reply, set_faq_command, add_holiday_command,
    remove_holiday_command, holidays_command, stats_command, close_command,
)
from config import CB_FAQ, CB_CONNECT, CB_BACK

logger = logging.getLogger(__name__)

class BotManager:
    def __init__(self):
        self.apps = {}  # bot_id -> Application

    def register_handlers(self, app: Application, group_id: int):
        # Shaxsiy chat
        app.add_handler(CommandHandler("start", start_command, filters=filters.ChatType.PRIVATE))
        app.add_handler(CallbackQueryHandler(faq_callback, pattern=f"^{CB_FAQ}$"))
        app.add_handler(CallbackQueryHandler(connect_callback, pattern=f"^{CB_CONNECT}$"))
        app.add_handler(CallbackQueryHandler(back_callback, pattern=f"^{CB_BACK}$"))
        app.add_handler(MessageHandler(filters.ChatType.PRIVATE & ~filters.COMMAND, handle_user_message))

        # Guruh
        group_filter = filters.Chat(group_id)
        app.add_handler(CommandHandler("set_faq", set_faq_command, filters=group_filter))
        app.add_handler(CommandHandler("add_holiday", add_holiday_command, filters=group_filter))
        app.add_handler(CommandHandler("remove_holiday", remove_holiday_command, filters=group_filter))
        app.add_handler(CommandHandler("holidays", holidays_command, filters=group_filter))
        app.add_handler(CommandHandler("stats", stats_command, filters=group_filter))
        app.add_handler(CommandHandler("close", close_command, filters=group_filter))
        app.add_handler(MessageHandler(group_filter & ~filters.COMMAND & ~filters.StatusUpdate.ALL, handle_admin_reply))

    async def start_bot(self, bot_id: int, token: str, group_id: int):
        if bot_id in self.apps:
            logger.warning(f"Bot {bot_id} is already running.")
            return

        try:
            app = Application.builder().token(token).build()
            self.register_handlers(app, group_id)
            
            # bot_id va group_id ni handlerlarda ishlatish uchun context.bot_data da saqlaymiz
            app.bot_data["bot_id"] = bot_id
            app.bot_data["group_id"] = group_id
            
            await app.initialize()
            await app.start()
            await app.updater.start_polling(drop_pending_updates=True)
            
            self.apps[bot_id] = app
            
            bot_info = await app.bot.get_me()
            logger.info(f"Bot {bot_id} (@{bot_info.username}) started successfully in group {group_id}.")
            
        except Exception as e:
            logger.error(f"Failed to start bot {bot_id}: {e}")

    async def stop_bot(self, bot_id: int):
        app = self.apps.get(bot_id)
        if app:
            logger.info(f"Stopping bot {bot_id}...")
            await app.updater.stop()
            await app.stop()
            await app.shutdown()
            del self.apps[bot_id]
            logger.info(f"Bot {bot_id} stopped.")

    async def start_all(self):
        bots = await get_all_bots()
        for b in bots:
            if b.get("is_active"):
                await self.start_bot(b["id"], b["token"], b["group_id"])

    async def stop_all(self):
        bot_ids = list(self.apps.keys())
        for bot_id in bot_ids:
            await self.stop_bot(bot_id)
            
    def get_bot(self, bot_id: int):
        """API yuborish uchun ma'lum bir bot instanceni olish"""
        app = self.apps.get(bot_id)
        return app.bot if app else None

bot_manager = BotManager()
