"""
FAQ tugmasi handleri.
"""

from telegram import Update
from telegram.ext import ContextTypes

from database import get_faq_text
from utils.helpers import get_faq_keyboard


async def faq_callback(update: Update, context: ContextTypes.DEFAULT_TYPE):
    """
    'Ko'p beriladigan savol' tugmasi bosilganda:
    
    Bazadan FAQ matnini olib, foydalanuvchiga ko'rsatadi.
    Ostida 'Operatorga ulanish' va 'Bosh menyu' tugmalari bo'ladi.
    """
    query = update.callback_query
    await query.answer()

    faq_text = await get_faq_text()

    await query.edit_message_text(
        faq_text,
        reply_markup=get_faq_keyboard(),
        parse_mode="HTML"
    )
