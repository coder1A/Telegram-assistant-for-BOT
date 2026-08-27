"""
Ish vaqtini tekshirish moduli.

Dushanba–Juma, 09:00–18:00, bayram kunlaridan tashqari.
"""

from datetime import datetime
import pytz
from config import TIMEZONE, WORK_START_HOUR, WORK_END_HOUR, WORK_DAYS
from database import get_holiday_dates


async def is_working_hours() -> bool:
    """
    Hozirgi vaqt ish vaqti ichidami?
    
    Tekshirishlar:
    1. Hafta kuni (Dush–Juma)
    2. Bayram kuni emasmi
    3. Soat (09:00–18:00 oralig'ida)
    
    Returns:
        True - ish vaqti ichida
        False - ish vaqtidan tashqari
    """
    tz = pytz.timezone(TIMEZONE)
    now = datetime.now(tz)

    # 1. Hafta kunini tekshirish
    if now.weekday() not in WORK_DAYS:
        return False

    # 2. Bayram kunini tekshirish
    today_str = now.strftime("%Y-%m-%d")
    holidays = await get_holiday_dates()
    if today_str in holidays:
        return False

    # 3. Soatni tekshirish
    if now.hour < WORK_START_HOUR or now.hour >= WORK_END_HOUR:
        return False

    return True


def get_working_hours_text() -> str:
    """Ish vaqti haqida matn qaytaradi (informatsion maqsadda)."""
    days_map = {
        0: "Dushanba",
        1: "Seshanba",
        2: "Chorshanba",
        3: "Payshanba",
        4: "Juma",
        5: "Shanba",
        6: "Yakshanba",
    }
    work_day_names = [days_map[d] for d in WORK_DAYS]
    return (
        f"📅 {work_day_names[0]}–{work_day_names[-1]}, "
        f"{WORK_START_HOUR:02d}:00–{WORK_END_HOUR:02d}:00"
    )
