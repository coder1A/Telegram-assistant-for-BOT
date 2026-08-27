"""
Sozlamalar API - FAQ, bayramlar, tayyor javoblar, operatorlar.
"""

import logging
from fastapi import APIRouter, Depends, HTTPException
from pydantic import BaseModel

from api.auth import get_current_user, require_admin
from database import (
    get_faq_text, set_faq_text,
    get_holidays, add_holiday, remove_holiday,
    get_canned_responses, create_canned_response, delete_canned_response,
    get_all_operators,
)

logger = logging.getLogger(__name__)

router = APIRouter(prefix="/api/settings", tags=["settings"])


# --- FAQ ---

class FaqRequest(BaseModel):
    text: str


@router.get("/faq")
async def get_faq(user: dict = Depends(get_current_user)):
    """FAQ matnini olish."""
    text = await get_faq_text()
    return {"faq_text": text}


@router.put("/faq")
async def update_faq(body: FaqRequest, user: dict = Depends(require_admin)):
    """FAQ matnini yangilash (faqat admin)."""
    text = body.text.strip()
    if not text:
        raise HTTPException(status_code=400, detail="Matn bo'sh bo'lishi mumkin emas")
    await set_faq_text(text)
    logger.info(f"FAQ updated by {user['username']}")
    return {"success": True}


# --- Bayramlar ---

class HolidayRequest(BaseModel):
    date: str
    name: str


@router.get("/holidays")
async def list_holidays(user: dict = Depends(get_current_user)):
    """Bayram kunlari ro'yxati."""
    holidays = await get_holidays()
    return {"holidays": holidays}


@router.post("/holidays")
async def add_holiday_api(body: HolidayRequest, user: dict = Depends(require_admin)):
    """Bayram kuni qo'shish (faqat admin)."""
    success = await add_holiday(body.date, body.name)
    if not success:
        raise HTTPException(status_code=409, detail="Bu sana allaqachon mavjud")
    logger.info(f"Holiday added: {body.date} by {user['username']}")
    return {"success": True}


@router.delete("/holidays/{date_str}")
async def remove_holiday_api(date_str: str, user: dict = Depends(require_admin)):
    """Bayram kunini o'chirish (faqat admin)."""
    success = await remove_holiday(date_str)
    if not success:
        raise HTTPException(status_code=404, detail="Sana topilmadi")
    return {"success": True}


# --- Tayyor javoblar ---

class CannedResponseRequest(BaseModel):
    title: str
    text: str
    category: str = ""


@router.get("/canned-responses")
async def list_canned_responses(user: dict = Depends(get_current_user)):
    """Tayyor javoblar ro'yxati."""
    responses = await get_canned_responses()
    return {"responses": responses}


@router.post("/canned-responses")
async def add_canned_response(
    body: CannedResponseRequest,
    user: dict = Depends(require_admin)
):
    """Tayyor javob qo'shish (faqat admin)."""
    resp_id = await create_canned_response(body.title, body.text, body.category)
    logger.info(f"Canned response created: {body.title} by {user['username']}")
    return {"success": True, "id": resp_id}


@router.delete("/canned-responses/{response_id}")
async def remove_canned_response(
    response_id: int,
    user: dict = Depends(require_admin)
):
    """Tayyor javobni o'chirish (faqat admin)."""
    success = await delete_canned_response(response_id)
    if not success:
        raise HTTPException(status_code=404, detail="Javob topilmadi")
    return {"success": True}


# --- Operatorlar ---

@router.get("/operators")
async def list_operators(user: dict = Depends(require_admin)):
    """Barcha operatorlar ro'yxati (faqat admin)."""
    operators = await get_all_operators()
    return {"operators": operators}
