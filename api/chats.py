"""
Chatlar API - mijozlar bilan yozishmalarni boshqarish.
"""

import logging
from fastapi import APIRouter, Depends, HTTPException, Request
from pydantic import BaseModel

from api.auth import get_current_user
from database import (
    get_chats_list, get_messages, get_user, save_message,
    close_user_topic
)
from api.websocket import ws_manager

logger = logging.getLogger(__name__)

router = APIRouter(prefix="/api/chats", tags=["chats"])

# Xabar yuborish uchun global bot reference (server.py da o'rnatiladi)
_bot_instance = None


def set_bot_instance(bot):
    """Bot instance'ni o'rnatish (server.py dan chaqiriladi)."""
    global _bot_instance
    _bot_instance = bot


class SendMessageRequest(BaseModel):
    text: str


@router.get("")
async def list_chats(bot_id: int = 1, user: dict = Depends(get_current_user)):
    """Barcha chatlar ro'yxatini olish."""
    chats = await get_chats_list(bot_id=bot_id)
    return {"chats": chats}


@router.get("/{user_id}")
async def get_chat_info(user_id: int, bot_id: int = 1, user: dict = Depends(get_current_user)):
    """Mijoz profili va malumotlarini olish."""
    db_user = await get_user(user_id, bot_id=bot_id)
    if not db_user:
        raise HTTPException(status_code=404, detail="Foydalanuvchi topilmadi")
    return db_user


@router.get("/{user_id}/messages")
async def get_chat_messages(
    user_id: int,
    bot_id: int = 1,
    limit: int = 100,
    offset: int = 0,
    user: dict = Depends(get_current_user),
):
    """Mijoz bilan yozishmalar tarixini olish."""
    messages = await get_messages(user_id, limit=limit, offset=offset, bot_id=bot_id)
    return {"messages": messages, "user_id": user_id}


@router.post("/{user_id}/messages")
async def send_message_to_user(
    user_id: int,
    body: SendMessageRequest,
    bot_id: int = 1,
    user: dict = Depends(get_current_user),
):
    """
    Web paneldan mijozga xabar yuborish.
    
    Bot orqali Telegram'ga yuboriladi va bazaga saqlanadi.
    """
    from bot_manager import bot_manager

    app_instance = bot_manager.apps.get(bot_id)
    if not app_instance:
        raise HTTPException(status_code=503, detail="Bot is not initialized")

    text = body.text.strip()
    if not text:
        raise HTTPException(status_code=400, detail="Message cannot be empty")

    # Telegram orqali yuborish
    try:
        await app_instance.bot.send_message(chat_id=user_id, text=text)
        
        # Guruhdagi topic'ga ham nusxasini yuborish (Web UI dan yozilganligini bildirish uchun)
        db_user = await get_user(user_id, bot_id=bot_id)
        if db_user and db_user.get("topic_id"):
            group_id = app_instance.bot_data.get("group_id")
            operator_name = user.get("username", "Web Admin")
            if group_id:
                await app_instance.bot.send_message(
                    chat_id=group_id,
                    message_thread_id=db_user["topic_id"],
                    text=f"💻 <b>[{operator_name}]</b>:\n{text}",
                    parse_mode="HTML"
                )
    except Exception as e:
        logger.error(f"Failed to send message: {e}")
        raise HTTPException(status_code=500, detail=f"Failed to send message: {e}")

    # Bazaga saqlash
    msg_id = await save_message(
        user_id=user_id,
        direction="outgoing",
        content_type="text",
        content=text,
        operator_id=None,
        bot_id=bot_id,
    )

    # WebSocket orqali barcha operatorlarga xabar berish
    await ws_manager.broadcast_new_message({
        "id": msg_id,
        "user_id": user_id,
        "direction": "outgoing",
        "content_type": "text",
        "content": text,
        "operator_username": user["username"],
        "bot_id": bot_id,
    })

    return {"success": True, "message_id": msg_id}


@router.post("/{user_id}/close")
async def close_chat(user_id: int, bot_id: int = 1, user: dict = Depends(get_current_user)):
    """Murojaatni yopish."""
    from bot_manager import bot_manager
    
    app_instance = bot_manager.apps.get(bot_id)
    if not app_instance:
        raise HTTPException(status_code=503, detail="Bot hali ishga tushmagan")

    db_user = await get_user(user_id, bot_id=bot_id)
    if not db_user:
        raise HTTPException(status_code=404, detail="Foydalanuvchi topilmadi")

    topic_id = db_user.get("topic_id")
    group_id = app_instance.bot_data.get("group_id")

    if topic_id:
        await close_user_topic(topic_id)
        
        # Topic'ni Telegramda ham yopish va guruhga xabar yuborish
        if group_id:
            try:
                await app_instance.bot.send_message(
                    chat_id=group_id,
                    message_thread_id=topic_id,
                    text="🔒 <b>Request closed by Web Admin.</b>",
                    parse_mode="HTML"
                )
                await app_instance.bot.close_forum_topic(
                    chat_id=group_id,
                    message_thread_id=topic_id
                )
            except Exception as e:
                logger.warning(f"Failed to close forum topic {topic_id}: {e}")

    # Mijozga xabar yuborish
    try:
        await app_instance.bot.send_message(
            chat_id=user_id,
            text="📝 Your request has been closed.\nIf you have a new question, send the /start command."
        )
    except Exception as e:
        logger.warning(f"Could not notify user {user_id}: {e}")

    # WebSocket orqali xabar berish
    await ws_manager.broadcast_chat_update(user_id, "closed", bot_id=bot_id)

    return {"success": True}
