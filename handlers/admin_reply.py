"""
Operatorlar tomonidan javob berish va admin buyruqlarini qayta ishlash.

Operator guruhda topic ichiga yozganda - javob mijozga bot orqali yuboriladi.

Admin buyruqlari:
    /set_faq <matn>              - FAQ matnini o'zgartirish
    /add_holiday <sana> <nom>    - Bayram kuni qo'shish
    /remove_holiday <sana>       - Bayram kunini o'chirish
    /holidays                    - Bayram kunlari ro'yxati
    /stats                       - Bot statistikasi
    /close                       - Joriy topic'ni yopish
"""

import logging
from datetime import datetime

from telegram import Update
from telegram.ext import ContextTypes

from config import GROUP_ID, MSG_SESSION_CLOSED
from database import (
    get_user_by_topic, close_user_topic,
    set_faq_text, get_faq_text,
    add_holiday, remove_holiday, get_holidays,
    get_stats, save_message
)
from handlers.user_message import _extract_message_content
from api.websocket import ws_manager

logger = logging.getLogger(__name__)


# ============================================================
# OPERATORNING JAVOBI → MIJOZGA YUBORISH
# ============================================================

async def handle_admin_reply(update: Update, context: ContextTypes.DEFAULT_TYPE):
    """
    Operatorning guruh topic'idagi xabarini mijozga bot orqali yuborish.
    
    Ishlash tartibi:
    1. Xabar guruhdan va topic ichidan kelganligini tekshirish
    2. Botning o'z xabarlarini filtrlab tashlash
    3. Topic'ga tegishli mijozni topish
    4. Xabarni mijozga ko'chirish (matn, rasm, video - har qanday tur)
    """
    message = update.message

    if not message:
        return

    # Botning o'z xabarlari - o'tkazib yuboramiz
    if update.effective_user and update.effective_user.is_bot:
        return

    # Topic'siz xabarlar (General topic yoki boshqa) - o'tkazib yuboramiz
    topic_id = message.message_thread_id
    if not topic_id:
        return

    # Bu topic'ga tegishli mijozni bazadan topamiz
    bot_id = context.bot_data.get("bot_id", 1)
    db_user = await get_user_by_topic(topic_id, bot_id)
    if not db_user:
        # Bu topic biz ochgan emas (admin o'zi ochgan bo'lishi mumkin)
        return

    user_id = db_user["user_id"]

    # Xabarni mijozga ko'chirish
    try:
        await message.copy(chat_id=user_id)
        logger.info(
            f"Forwarded message from operator to user {user_id} "
            f"(topic {topic_id})"
        )
        
        # Bazaga saqlash
        content_type, content, caption = _extract_message_content(message)
        
        msg_id = await save_message(
            user_id=user_id,
            direction="outgoing",
            content_type=content_type,
            content=content,
            operator_id=update.effective_user.id if update.effective_user else None,
        )

        # Web panelga yuborish
        await ws_manager.broadcast_new_message({
            "id": msg_id,
            "user_id": user_id,
            "direction": "outgoing",
            "content_type": content_type,
            "content": content,
            "created_at": datetime.utcnow().isoformat(),
            "operator_id": update.effective_user.id if update.effective_user else None
        })
        
    except Exception as e:
        logger.error(f"Failed to forward message to user {user_id}: {e}")
        await message.reply_text(
            f"⚠️ <b>Failed to deliver the message to the user.</b>\n"
            f"Error: <code>{e}</code>",
            parse_mode="HTML",
            message_thread_id=topic_id
        )


# ============================================================
# ADMIN BUYRUQLARI
# ============================================================

async def set_faq_command(update: Update, context: ContextTypes.DEFAULT_TYPE):
    """
    /set_faq - FAQ matnini o'zgartirish.
    
    Foydalanish: /set_faq Yangi FAQ matni shu yerga yoziladi
    Ko'p qatorli matn ham qo'llab-quvvatlanadi.
    """
    message = update.message

    # Buyruqdan keyingi matnni olish
    text = message.text or ""
    parts = text.split(maxsplit=1)

    if len(parts) < 2 or not parts[1].strip():
        await message.reply_text(
            "❌ <b>Foydalanish:</b>\n"
            "<code>/set_faq Yangi FAQ matni shu yerga yoziladi</code>\n\n"
            "💡 HTML formatda yozishingiz mumkin: "
            "<code>&lt;b&gt;qalin&lt;/b&gt;</code>, "
            "<code>&lt;i&gt;kursiv&lt;/i&gt;</code>",
            parse_mode="HTML",
            message_thread_id=message.message_thread_id
        )
        return

    new_faq = parts[1].strip()
    await set_faq_text(new_faq)

    await message.reply_text(
        "✅ <b>FAQ matni muvaffaqiyatli yangilandi!</b>\n\n"
        f"📝 Yangi matn:\n{new_faq}",
        parse_mode="HTML",
        message_thread_id=message.message_thread_id
    )
    logger.info(f"FAQ text updated by {update.effective_user.id}")


async def add_holiday_command(update: Update, context: ContextTypes.DEFAULT_TYPE):
    """
    /add_holiday - Bayram kuni qo'shish.
    
    Foydalanish: /add_holiday 2026-03-21 Navro'z bayrami
    """
    message = update.message
    text = message.text or ""
    parts = text.split(maxsplit=2)

    if len(parts) < 3:
        await message.reply_text(
            "❌ <b>Foydalanish:</b>\n"
            "<code>/add_holiday 2026-03-21 Navro'z bayrami</code>\n\n"
            "📅 Sana formati: <b>YYYY-MM-DD</b>",
            parse_mode="HTML",
            message_thread_id=message.message_thread_id
        )
        return

    date_str = parts[1].strip()
    holiday_name = parts[2].strip()

    # Sana formatini tekshirish
    try:
        datetime.strptime(date_str, "%Y-%m-%d")
    except ValueError:
        await message.reply_text(
            "❌ <b>Noto'g'ri sana formati!</b>\n"
            "To'g'ri format: <b>YYYY-MM-DD</b>\n"
            "Masalan: <code>2026-03-21</code>",
            parse_mode="HTML",
            message_thread_id=message.message_thread_id
        )
        return

    success = await add_holiday(date_str, holiday_name)

    if success:
        await message.reply_text(
            f"✅ Bayram kuni qo'shildi:\n"
            f"📅 <b>{date_str}</b> - {holiday_name}",
            parse_mode="HTML",
            message_thread_id=message.message_thread_id
        )
        logger.info(f"Holiday added: {date_str} - {holiday_name}")
    else:
        await message.reply_text(
            f"⚠️ Bu sana (<b>{date_str}</b>) allaqachon mavjud!",
            parse_mode="HTML",
            message_thread_id=message.message_thread_id
        )


async def remove_holiday_command(
    update: Update, context: ContextTypes.DEFAULT_TYPE
):
    """
    /remove_holiday - Bayram kunini o'chirish.
    
    Foydalanish: /remove_holiday 2026-03-21
    """
    message = update.message
    text = message.text or ""
    parts = text.split(maxsplit=1)

    if len(parts) < 2:
        await message.reply_text(
            "❌ <b>Foydalanish:</b>\n"
            "<code>/remove_holiday 2026-03-21</code>",
            parse_mode="HTML",
            message_thread_id=message.message_thread_id
        )
        return

    date_str = parts[1].strip()
    success = await remove_holiday(date_str)

    if success:
        await message.reply_text(
            f"✅ Bayram kuni o'chirildi: <b>{date_str}</b>",
            parse_mode="HTML",
            message_thread_id=message.message_thread_id
        )
        logger.info(f"Holiday removed: {date_str}")
    else:
        await message.reply_text(
            f"⚠️ Bu sana (<b>{date_str}</b>) topilmadi!",
            parse_mode="HTML",
            message_thread_id=message.message_thread_id
        )


async def holidays_command(
    update: Update, context: ContextTypes.DEFAULT_TYPE
):
    """
    /holidays - Barcha bayram kunlari ro'yxatini ko'rsatish.
    """
    message = update.message
    holidays = await get_holidays()

    if not holidays:
        text = "📅 Bayram kunlari ro'yxati bo'sh."
    else:
        lines = ["📅 <b>Bayram kunlari ro'yxati:</b>\n"]
        for h in holidays:
            lines.append(f"  • <b>{h['date']}</b> - {h['name']}")
        text = "\n".join(lines)

    await message.reply_text(
        text,
        parse_mode="HTML",
        message_thread_id=message.message_thread_id
    )


async def stats_command(update: Update, context: ContextTypes.DEFAULT_TYPE):
    """
    /stats - Bot statistikasini ko'rsatish.
    """
    message = update.message
    stats = await get_stats()

    text = (
        "📊 <b>Bot statistikasi:</b>\n\n"
        f"👥 Jami foydalanuvchilar: <b>{stats['total_users']}</b>\n"
        f"🟢 Faol murojaatlar: <b>{stats['active_users']}</b>\n"
        f"💬 Hozir ulangan: <b>{stats['connected_users']}</b>"
    )
    await message.reply_text(
        text,
        parse_mode="HTML",
        message_thread_id=message.message_thread_id
    )


async def close_command(update: Update, context: ContextTypes.DEFAULT_TYPE):
    """
    /close - Joriy topic'ni yopish (murojaat hal bo'ldi).
    
    Bu buyruq faqat topic ichida ishlaydi.
    Topic yopiladi, foydalanuvchi 'idle' holatga qaytadi.
    Foydalanuvchiga murojaat yopilganligi haqida xabar yuboriladi.
    """
    message = update.message
    topic_id = message.message_thread_id

    if not topic_id:
        await message.reply_text(
            "❌ Bu buyruqni faqat topic (mavzu) ichida ishlatish mumkin.",
            parse_mode="HTML"
        )
        return

    # Topic'ga tegishli mijozni topish
    bot_id = context.bot_data.get("bot_id", 1)
    db_user = await get_user_by_topic(topic_id, bot_id)
    if not db_user:
        await message.reply_text(
            "❌ Bu topic hech qaysi mijozga bog'lanmagan.",
            parse_mode="HTML",
            message_thread_id=topic_id
        )
        return

    user_id = db_user["user_id"]
    user_name = db_user.get("full_name", "Noma'lum")

    # Bazada holatni yangilash
    await close_user_topic(topic_id)

    # Telegram topic'ni yopish
    try:
        await context.bot.close_forum_topic(
            chat_id=GROUP_ID,
            message_thread_id=topic_id
        )
    except Exception as e:
        logger.warning(f"Could not close forum topic {topic_id}: {e}")

    # Mijozga xabar yuborish
    try:
        await context.bot.send_message(
            chat_id=user_id,
            text=MSG_SESSION_CLOSED,
            parse_mode="HTML"
        )
    except Exception as e:
        logger.warning(f"Could not notify user {user_id} about close: {e}")

    await message.reply_text(
        f"✅ <b>Request closed.</b>\n"
        f"👤 User: {user_name}\n"
        f"🆔 ID: <code>{user_id}</code>",
        parse_mode="HTML",
        message_thread_id=topic_id
    )
    logger.info(
        f"Topic {topic_id} closed for user {user_id} ({user_name}) "
        f"by operator {update.effective_user.id}"
    )
