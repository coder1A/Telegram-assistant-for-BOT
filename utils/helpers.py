"""
Yordamchi funksiyalar.

Foydalanuvchi ismini formatlash, klaviatura yaratish va boshqa utilita funksiyalar.
"""

from telegram import User, InlineKeyboardButton, InlineKeyboardMarkup
from config import CB_FAQ, CB_CONNECT, CB_BACK


def get_user_display_name(user: User) -> str:
    """
    Foydalanuvchining chiroyli ko'rsatiladigan ismini yaratish.
    
    Masalan: "Ali Valiyev (@ali_v)"
    """
    name = user.full_name or "Unknown"
    if user.username:
        name += f" (@{user.username})"
    return name


def get_main_menu_keyboard() -> InlineKeyboardMarkup:
    """Bosh menyu tugmalarini yaratish (FAQ va Operatorga ulanish)."""
    return InlineKeyboardMarkup([
        [InlineKeyboardButton(
            "📋 Frequently Asked Questions", callback_data=CB_FAQ
        )],
        [InlineKeyboardButton(
            "💬 Connect to an Operator", callback_data=CB_CONNECT
        )],
    ])


def get_faq_keyboard() -> InlineKeyboardMarkup:
    """FAQ sahifasi tugmalarini yaratish (Operatorga ulanish va Bosh menyu)."""
    return InlineKeyboardMarkup([
        [InlineKeyboardButton(
            "💬 Connect to an Operator", callback_data=CB_CONNECT
        )],
        [InlineKeyboardButton(
            "⬅️ Main Menu", callback_data=CB_BACK
        )],
    ])


def truncate_text(text: str, max_length: int = 128) -> str:
    """Matnni belgilangan uzunlikka qisqartirish (topic nomi uchun)."""
    if len(text) <= max_length:
        return text
    return text[:max_length - 3] + "..."
