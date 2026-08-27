"""
Mijozdan kelgan xabarlarni guruhga (Forum Topic'ga) yonaltirish.

Qo'llab-quvvatlanadigan xabar turlari:
- Matn, rasm, video, fayl, ovozli xabar, sticker, joylashuv, kontakt
"""

import logging
from datetime import datetime
import pytz

from telegram import Update
from telegram.ext import ContextTypes
from database import save_message
from api.websocket import ws_manager

from config import (
    get_welcome_msg, MSG_CONNECTED, MSG_ERROR,
    STATE_CONNECTED, TIMEZONE, MSG_OUTSIDE_HOURS_TAG
)
from database import (
    get_user, create_or_update_user,
    update_user_topic, clear_user_topic
)
from utils.working_hours import is_working_hours
from utils.helpers import get_user_display_name, get_main_menu_keyboard, truncate_text

logger = logging.getLogger(__name__)


async def handle_user_message(update: Update, context: ContextTypes.DEFAULT_TYPE):
    """
    Shaxsiy chatdagi foydalanuvchi xabarlarini qayta ishlash.
    
    Agar foydalanuvchi 'connected' bo'lsa - xabarni guruhga yonaltiradi.
    Agar 'idle' bo'lsa - bosh menyuni ko'rsatadi.
    """
    message = update.message
    user = update.effective_user

    if not message or not user:
        return

    # Foydalanuvchini bazadan olish
    bot_id = context.bot_data.get("bot_id", 1)
    db_user = await get_user(user.id, bot_id=bot_id)

    if not db_user:
        # Yangi foydalanuvchi - bazaga kiritamiz
        await create_or_update_user(
            user.id, user.username or "", user.full_name or "", bot_id=bot_id
        )
        db_user = await get_user(user.id, bot_id=bot_id)

    # Agar foydalanuvchi hali operatorga ulanmagan bo'lsa - menyu ko'rsatamiz
    if not db_user or db_user.get("state") != STATE_CONNECTED:
        await message.reply_text(
            get_welcome_msg(context.bot.first_name),
            reply_markup=get_main_menu_keyboard(),
            parse_mode="HTML"
        )
        return

    # Topic mavjudligini tekshirish yoki yangi topic ochish
    topic_id = db_user.get("topic_id")

    if not topic_id:
        topic_id = await _create_topic_for_user(user, context, bot_id)
        if not topic_id:
            await message.reply_text(MSG_ERROR)
            return

    # Xabarni guruhga (topic'ga) ko'chirish
    group_id = context.bot_data.get("group_id")
    try:
        await message.copy(chat_id=group_id, message_thread_id=topic_id)
    except Exception as e:
        logger.warning(
            f"Failed to copy message to topic {topic_id} "
            f"for user {user.id}: {e}. Trying to reopen topic."
        )
        # Topic yopilgan bo'lishi mumkin - qayta ochishga harakat qilamiz
        try:
            await context.bot.reopen_forum_topic(chat_id=group_id, message_thread_id=topic_id)
            await context.bot.send_message(
                chat_id=group_id,
                message_thread_id=topic_id,
                text="🔓 <b>Yangi murojaat! Mijoz yana yozdi.</b>",
                parse_mode="HTML"
            )
            await message.copy(chat_id=group_id, message_thread_id=topic_id)
        except Exception as reopen_e:
            logger.warning(f"Failed to reopen topic {topic_id}: {reopen_e}. Creating a new topic.")
            # Topic butunlay o'chirilgan bo'lishi mumkin - yangisini ochamiz
            topic_id = await _create_topic_for_user(user, context, bot_id)
            if not topic_id:
                await message.reply_text(MSG_ERROR)
                return

        # Qaytadan ko'chirishga harakat qilamiz
        try:
            await message.copy(chat_id=group_id, message_thread_id=topic_id)
        except Exception as e2:
            logger.error(
                f"Failed to copy message even after recreating topic: {e2}"
            )
            await message.reply_text(MSG_ERROR)
            return

    # Phase 2: Xabarni bazaga saqlash va WebSocket orqali web panelga yuborish
    content_type, content, caption = _extract_message_content(message)
    try:
        msg_id = await save_message(
            user_id=user.id,
            direction="incoming",
            content_type=content_type,
            content=content,
            caption=caption,
            bot_id=bot_id,
        )
        await ws_manager.broadcast_new_message({
            "id": msg_id,
            "user_id": user.id,
            "direction": "incoming",
            "content_type": content_type,
            "content": content,
            "caption": caption,
            "full_name": user.full_name or "",
            "username": user.username or "",
            "bot_id": bot_id,
        })
    except Exception as e:
        logger.warning(f"Failed to save/broadcast message: {e}")

    # Ish vaqtidan tashqari bo'lsa, guruhga belgi qo'yamiz (faqat birinchi xabar uchun)
    if not await is_working_hours():
        await _send_outside_hours_tag(context, topic_id)


async def _create_topic_for_user(user, context, bot_id: int) -> int | None:
    """
    Foydalanuvchi uchun guruhda yangi Forum Topic ochish.
    
    Topic nomi: "👤 Ism Familiya (@username)"
    Birinchi xabar sifatida foydalanuvchi malumotlari yuboriladi.
    
    Returns:
        Topic ID (message_thread_id) yoki xatolikda None
    """
    try:
        display_name = get_user_display_name(user)
        topic_name = truncate_text(f"👤 {display_name}", max_length=128)

        group_id = context.bot_data.get("group_id")

        # Yangi topic ochish
        topic = await context.bot.create_forum_topic(
            chat_id=group_id,
            name=topic_name
        )
        topic_id = topic.message_thread_id

        # Bazada saqlash
        await update_user_topic(user.id, topic_id, bot_id)

        # Topic'ga foydalanuvchi haqida malumot yuborish
        tz = pytz.timezone(TIMEZONE)
        now = datetime.now(tz)
        info_text = (
            f"👤 <b>Yangi mijoz ulandi</b>\n\n"
            f"👱 <b>Ism:</b> {user.full_name or 'Noma`lum'}\n"
            f"📧 <b>Username:</b> "
            f"{'@' + user.username if user.username else 'yo`q'}\n"
            f"🆔 <b>ID:</b> <code>{user.id}</code>\n"
            f"📅 <b>Sana:</b> {now.strftime('%Y-%m-%d %H:%M')}"
        )
        await context.bot.send_message(
            chat_id=group_id,
            message_thread_id=topic_id,
            text=info_text,
            parse_mode="HTML"
        )

        logger.info(
            f"Created topic {topic_id} for user {user.id} ({display_name})"
        )
        return topic_id

    except Exception as e:
        logger.error(f"Failed to create topic for user {user.id}: {e}")
        return None


async def _send_outside_hours_tag(context, topic_id: int):
    """Guruhga 'ish vaqtidan tashqari' belgisini yuborish."""
    try:
        await context.bot.send_message(
            chat_id=context.bot_data.get("group_id"),
            message_thread_id=topic_id,
            text=MSG_OUTSIDE_HOURS_TAG,
            parse_mode="HTML"
        )
    except Exception as e:
        # Kritik xatolik emas - log qilib o'tamiz
        logger.warning(f"Failed to send outside hours tag: {e}")


def _extract_message_content(message) -> tuple[str, str, str]:
    """
    Xabar turini va kontentini aniqlash.
    
    Returns:
        (content_type, content, caption)
    """
    if message.text:
        return "text", message.text, ""
    elif message.photo:
        return "photo", message.photo[-1].file_id, message.caption or ""
    elif message.video:
        return "video", message.video.file_id, message.caption or ""
    elif message.document:
        return "document", message.document.file_id, message.caption or ""
    elif message.voice:
        return "voice", message.voice.file_id, ""
    elif message.audio:
        return "audio", message.audio.file_id, message.caption or ""
    elif message.sticker:
        return "sticker", message.sticker.file_id, ""
    elif message.location:
        return "location", f"{message.location.latitude},{message.location.longitude}", ""
    elif message.contact:
        return "contact", message.contact.phone_number, message.contact.first_name or ""
    else:
        return "other", "", ""
