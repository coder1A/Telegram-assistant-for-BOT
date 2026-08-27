"""
Statistika API - Dashboard uchun raqamlar.
"""

from fastapi import APIRouter, Depends, Query
from typing import Optional
from api.auth import get_current_user
from database import get_dashboard_stats

router = APIRouter(prefix="/api/stats", tags=["stats"])


@router.get("")
async def dashboard_stats(
    bot_id: Optional[int] = Query(None),
    user: dict = Depends(get_current_user)
):
    """Dashboard statistikasini qaytarish. bot_id berilsa — faqat o'sha bot uchun."""
    stats = await get_dashboard_stats(bot_id=bot_id)
    return stats

