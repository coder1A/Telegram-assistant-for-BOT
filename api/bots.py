"""
Telegram Support Platform - Botlar API (Phase 3).
Admin panel orqali botlarni boshqarish (CRUD va ishga tushirish/to'xtatish).
"""

import logging
from fastapi import APIRouter, Depends, HTTPException, status
from pydantic import BaseModel

from api.auth import get_current_user
from bot_manager import bot_manager
from database import (
    get_all_bots, get_bot, create_bot, update_bot, delete_bot
)

logger = logging.getLogger(__name__)

router = APIRouter(prefix="/api/bots", tags=["Bots"])

class BotCreate(BaseModel):
    name: str
    token: str
    group_id: int
    username: str = ""
    description: str = ""
    color: str = "#0088cc"

class BotUpdate(BotCreate):
    is_active: int

def require_admin(user=Depends(get_current_user)):
    """Faqat adminlar bu API larga kira oladi."""
    if not user.get("is_admin"):
        raise HTTPException(status_code=403, detail="Faqat adminlar uchun ruxsat etilgan")
    return user


@router.get("", response_model=dict)
async def list_bots(user=Depends(get_current_user)):
    """Barcha botlarni olish. Operatorlar faqat o'ziga ruxsat etilganlarni ko'rishi kerak."""
    bots = await get_all_bots()
    
    if not user.get("is_admin"):
        accessible_ids = user.get("accessible_bot_ids", [])
        bots = [b for b in bots if b["id"] in accessible_ids]
        
    # Har bir botga uning hozirgi (runtime) holatini qo'shib yuboramiz
    for b in bots:
        b["is_running"] = b["id"] in bot_manager.apps

    return {"bots": bots}


@router.post("", response_model=dict)
async def add_new_bot(bot: BotCreate, admin=Depends(require_admin)):
    """Yangi bot qo'shish."""
    try:
        bot_id = await create_bot(
            bot.name, bot.token, bot.group_id, 
            bot.username, bot.description, bot.color
        )
        return {"success": True, "bot_id": bot_id}
    except Exception as e:
        logger.error(f"Failed to create bot: {e}")
        raise HTTPException(status_code=400, detail=str(e))


@router.put("/{bot_id}", response_model=dict)
async def update_existing_bot(bot_id: int, bot: BotUpdate, admin=Depends(require_admin)):
    """Mavjud botni yangilash."""
    success = await update_bot(
        bot_id, bot.name, bot.token, bot.group_id, 
        bot.username, bot.description, bot.color, bot.is_active
    )
    if not success:
        raise HTTPException(status_code=404, detail="Bot topilmadi")
    return {"success": True}


@router.delete("/{bot_id}", response_model=dict)
async def remove_bot(bot_id: int, admin=Depends(require_admin)):
    """Botni o'chirish."""
    # Oldin to'xtatamiz
    await bot_manager.stop_bot(bot_id)
    success = await delete_bot(bot_id)
    if not success:
        raise HTTPException(status_code=404, detail="Bot topilmadi")
    return {"success": True}


@router.post("/{bot_id}/start", response_model=dict)
async def start_bot_action(bot_id: int, admin=Depends(require_admin)):
    """Botni qo'lda ishga tushirish."""
    bot = await get_bot(bot_id)
    if not bot:
        raise HTTPException(status_code=404, detail="Bot topilmadi")
    
    if not bot["is_active"]:
        raise HTTPException(status_code=400, detail="Bot faolsizlantirilgan (is_active=0)")

    await bot_manager.start_bot(bot["id"], bot["token"], bot["group_id"])
    return {"success": True, "is_running": bot_id in bot_manager.apps}


@router.post("/{bot_id}/stop", response_model=dict)
async def stop_bot_action(bot_id: int, admin=Depends(require_admin)):
    """Botni to'xtatish."""
    await bot_manager.stop_bot(bot_id)
    return {"success": True, "is_running": False}
