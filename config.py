"""
Telegram Support Bot - Konfiguratsiya fayli.

Barcha asosiy sozlamalar shu yerda saqlanadi.
.env faylidan o'qiladi yoki to'g'ridan-to'g'ri shu yerda o'zgartiriladi.
"""

import os
from dotenv import load_dotenv

# .env faylidan o'zgaruvchilarni yuklash
load_dotenv()

# ============================================================
# ASOSIY SOZLAMALAR (Albatta to'ldirish kerak!)
# ============================================================

# @BotFather dan olingan bot tokeni
BOT_TOKEN = os.getenv("BOT_TOKEN", "")

# Operatorlar guruhi ID si (Topics/Forum yoqilgan supergroup)
# Masalan: -1001234567890
try:
    GROUP_ID = int(os.getenv("GROUP_ID", "0"))
except ValueError:
    GROUP_ID = 0

# ============================================================
# VAQT SOZLAMALARI
# ============================================================

# Vaqt zonasi
TIMEZONE = "Asia/Tashkent"

# Ish boshlanish va tugash soatlari
WORK_START_HOUR = 9   # 09:00
WORK_END_HOUR = 18    # 18:00

# Ish kunlari (0=Dushanba, 1=Seshanba, ..., 4=Juma, 5=Shanba, 6=Yakshanba)
WORK_DAYS = [0, 1, 2, 3, 4]  # Dushanba - Juma

# ============================================================
# MA'LUMOTLAR BAZASI
# ============================================================

DATABASE_PATH = os.path.join(
    os.path.dirname(os.path.abspath(__file__)), "bot_database.db"
)

# ============================================================
# FOYDALANUVCHI HOLATLARI
# ============================================================

STATE_IDLE = "idle"           # Hali operatorga ulanmagan
STATE_CONNECTED = "connected" # Operator bilan chatda

# ============================================================
# CALLBACK DATA (Tugmalar identifikatorlari)
# ============================================================

CB_FAQ = "faq"
CB_CONNECT = "connect_operator"
CB_BACK = "back_to_menu"

# ============================================================
# XABARLAR MATNI
# ============================================================

def get_welcome_msg(bot_name: str) -> str:
    return (
        f"🤖 Welcome to <b>{bot_name}</b>!\n\n"
        "Please choose one of the options below:"
    )

MSG_CONNECTED = (
    "✅ <b>You have started a chat with an operator.</b>\n\n"
    "Send your message, and you will receive a reply shortly."
)

MSG_OUTSIDE_HOURS = (
    "⏰ <b>It is currently outside of working hours.</b>\n\n"
    "📅 Working hours: <b>Monday–Friday, 09:00–18:00</b>\n\n"
    "📝 You can leave a message.\n"
    "A reply will be provided on the next working day."
)

MSG_FAQ_DEFAULT = (
    "📋 <b>Frequently Asked Questions:</b>\n\n"
    "Here are frequently asked questions and their answers.\n\n"
    "❓ <b>Question:</b> How can I get information about your services?\n"
    "✅ <b>Answer:</b> To get detailed information about all our services, you can connect with an operator.\n\n"
    "If you cannot find the answer to your question, click the 💬 <b>Connect to an Operator</b> button."
)

MSG_OUTSIDE_HOURS_TAG = "⏰ <i>Message received outside working hours</i>"

MSG_ERROR = "❌ An error occurred. Please try again later."

MSG_SESSION_CLOSED = (
    "📝 Your request has been closed.\n"
    "If you have a new question, send the /start command."
)

# ============================================================
# WEB SERVER SOZLAMALARI (Phase 2)
# ============================================================

WEB_HOST = os.getenv("WEB_HOST", "0.0.0.0")
WEB_PORT = int(os.getenv("WEB_PORT", "8000"))

# CORS - ruxsat berilgan originlar
CORS_ORIGINS = [
    origin.strip()
    for origin in os.getenv(
        "CORS_ORIGINS",
        "https://example.com,http://localhost:8000"
    ).split(",")
]

# ============================================================
# LOKAL AUTH SOZLAMALARI
# ============================================================

JWT_SECRET = os.getenv("JWT_SECRET", "super-secret-local-jwt-key")
JWT_ALGORITHM = "HS256"
JWT_EXPIRATION_HOURS = 24
JWT_COOKIE_NAME = "access_token"


