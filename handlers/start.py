"""
/start buyrug'i va asosiy tugmalar (Connect, Back) handlerlari.
"""

import logging
from telegram import Update
from telegram.ext import ContextTypes

from config import (
    get_welcome_msg, MSG_CONNECTED, MSG_OUTSIDE_HOURS,
    STATE_CONNECTED, GROUP_ID
)
from database import (
    create_or_update_user, update_user_state,
    get_user, update_user_topic, clear_user_topic
)
from utils.working_hours import is_working_hours
from utils.helpers import get_main_menu_keyboard

logger = logging.getLogger(__name__)


async def start_command(update: Update, context: ContextTypes.DEFAULT_TYPE):
    """
    /start buyrug'ini qayta ishlash.
    
    Foydalanuvchiga salom xabari va 2 ta tugma (FAQ, Operatorga ulanish) ko'rsatadi.
    """
    user = update.effective_user
    bot_id = context.bot_data.get("bot_id", 1)
    await create_or_update_user(
        user.id, user.username or "", user.full_name or "", bot_id
    )

    await update.message.reply_text(
        get_welcome_msg(context.bot.first_name),
        reply_markup=get_main_menu_keyboard(),
        parse_mode="HTML"
    )


async def connect_callback(update: Update, context: ContextTypes.DEFAULT_TYPE):
    """
    'Operatorga ulanish' tugmasi bosilganda:
    
    1. Foydalanuvchini 'connected' holatga o'tkazadi.
    2. Agar oldingi topic yopilgan bo'lsa, uni qaytadan ochishga harakat qiladi.
    3. Ish vaqtiga qarab tegishli xabarni ko'rsatadi.
    """
    query = update.callback_query
    await query.answer()

    user = update.effective_user
    bot_id = context.bot_data.get("bot_id", 1)
    await create_or_update_user(
        user.id, user.username or "", user.full_name or "", bot_id
    )
    await update_user_state(user.id, STATE_CONNECTED, bot_id)

    # Agar foydalanuvchining oldingi topic'i yopilgan bo'lsa, qayta ochishga harakat
    db_user = await get_user(user.id, bot_id=bot_id)
    if db_user and db_user.get("topic_id") and not db_user.get("is_active"):
        group_id = context.bot_data.get("group_id")
        if group_id:
            try:
                await context.bot.reopen_forum_topic(
                    chat_id=group_id,
                    message_thread_id=db_user["topic_id"]
                )
                await update_user_topic(user.id, db_user["topic_id"], bot_id)
                logger.info(
                    f"Reopened topic {db_user['topic_id']} for user {user.id} in bot {bot_id}"
                )
            except Exception as e:
                logger.warning(f"Could not reopen topic {db_user['topic_id']} for user {user.id} in bot {bot_id}: {e}")
                # Topic o'chirilgan bo'lishi mumkin - tozalaymiz
                await clear_user_topic(user.id, bot_id)

    # Ish vaqtiga qarab xabar ko'rsatish
    if await is_working_hours():
        text = MSG_CONNECTED
    else:
        text = MSG_OUTSIDE_HOURS

    await query.edit_message_text(text, parse_mode="HTML")


async def back_callback(update: Update, context: ContextTypes.DEFAULT_TYPE):
    """'Bosh menyu' tugmasi - asosiy menyuga qaytish."""
    query = update.callback_query
    await query.answer()

    await query.edit_message_text(
        get_welcome_msg(context.bot.name),
        reply_markup=get_main_menu_keyboard(),
        parse_mode="HTML"
    )
