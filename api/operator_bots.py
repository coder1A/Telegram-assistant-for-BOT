"""
Operator-Bot Mapping API - Operatorlarga botlarni biriktirish.

Admin web panelda operatorni tanlaydi va unga bot biriktiradi.
Bu mapping asosida operator qaysi bot'ning chatlarini ko'rishini aniqlaydi.
"""

import logging
from fastapi import APIRouter, Depends, HTTPException
from pydantic import BaseModel

from api.auth import require_admin
from database import (
    get_operator_bot_mappings, create_operator_bot_mapping,
    delete_operator_bot_mapping
)

logger = logging.getLogger(__name__)

router = APIRouter(prefix="/api/operator-bots", tags=["operator-bots"])


class OperatorBotMappingRequest(BaseModel):
    operator_id: int
    bot_id: int = 1


@router.get("")
async def list_operator_bot_mappings(user: dict = Depends(require_admin)):
    """Barcha operator-bot mapping larni olish (faqat admin)."""
    mappings = await get_operator_bot_mappings()
    return {"mappings": mappings}


@router.post("")
async def add_operator_bot_mapping(
    body: OperatorBotMappingRequest,
    user: dict = Depends(require_admin)
):
    """Yangi operator-bot mapping qo'shish (faqat admin)."""
    if body.operator_id <= 0:
        raise HTTPException(status_code=400, detail="Noto'g'ri operator ID")

    success = await create_operator_bot_mapping(body.operator_id, body.bot_id)
    if not success:
        raise HTTPException(
            status_code=409,
            detail=f"Operator {body.operator_id} allaqachon bot {body.bot_id} ga bog'langan"
        )

    logger.info(f"Operator mapping created: operator {body.operator_id} -> bot {body.bot_id} by {user['username']}")
    return {"success": True}


@router.delete("/{operator_id}/{bot_id}")
async def remove_operator_bot_mapping(
    operator_id: int,
    bot_id: int,
    user: dict = Depends(require_admin)
):
    """Operator-bot mapping o'chirish (faqat admin)."""
    success = await delete_operator_bot_mapping(operator_id, bot_id)
    if not success:
        raise HTTPException(status_code=404, detail="Mapping topilmadi")

    logger.info(f"Operator mapping {operator_id}->{bot_id} deleted by {user['username']}")
    return {"success": True}
