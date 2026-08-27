"""
Lokal Autentifikatsiya API.

- Local login, first-time password set mechanism.
- 2FA (Google Authenticator) integratsiyasi.
- Adminlar uchun operator qo'shish endpointi.
"""

import logging
import hashlib
from datetime import datetime, timedelta, timezone
from typing import Optional
import io
import base64
import pyotp
import qrcode

from fastapi import APIRouter, Request, Response, HTTPException, Depends
from fastapi.security import APIKeyCookie
from pydantic import BaseModel
import jwt

from config import (
    JWT_SECRET, JWT_ALGORITHM, JWT_EXPIRATION_HOURS, JWT_COOKIE_NAME
)
from database import (
    get_operator_by_username, create_operator, 
    update_operator_password, update_operator_last_login,
    get_bot_ids_for_operator, update_operator_totp_secret
)

logger = logging.getLogger(__name__)

router = APIRouter(prefix="/api/auth", tags=["auth"])

cookie_sec = APIKeyCookie(name=JWT_COOKIE_NAME, auto_error=False)


def hash_password(password: str) -> str:
    """Parolni SHA-256 bilan heshlash."""
    return hashlib.sha256(password.encode('utf-8')).hexdigest()


def create_access_token(data: dict) -> str:
    to_encode = data.copy()
    expire = datetime.now(timezone.utc) + timedelta(hours=JWT_EXPIRATION_HOURS)
    to_encode.update({"exp": expire})
    return jwt.encode(to_encode, JWT_SECRET, algorithm=JWT_ALGORITHM)


async def get_current_user(request: Request, token: str = Depends(cookie_sec)) -> dict:
    """JWT cookie'dan foydalanuvchini aniqlash."""
    if not token:
        raise HTTPException(status_code=401, detail="Tizimga kirmagansiz")

    try:
        payload = jwt.decode(token, JWT_SECRET, algorithms=[JWT_ALGORITHM])
        username: str = payload.get("sub")
        if username is None:
            raise HTTPException(status_code=401, detail="Yaroqsiz token")
    except jwt.ExpiredSignatureError:
        raise HTTPException(status_code=401, detail="Token muddati tugagan")
    except jwt.InvalidTokenError:
        raise HTTPException(status_code=401, detail="Yaroqsiz token")

    operator = await get_operator_by_username(username)
    if not operator or not operator["is_active"]:
        raise HTTPException(status_code=401, detail="Foydalanuvchi topilmadi yoki faol emas")

    platform_role = operator["platform_role"]
    is_admin = platform_role == 'admin'

    user_info = {
        "id": operator["id"],
        "username": operator["username"],
        "full_name": operator["full_name"],
        "platform_role": platform_role,
        "is_admin": is_admin,
        "has_2fa": bool(operator.get("totp_secret"))
    }

    if is_admin:
        user_info["accessible_bot_ids"] = []
    else:
        user_info["accessible_bot_ids"] = await get_bot_ids_for_operator(operator["id"])

    return user_info


async def require_admin(user: dict = Depends(get_current_user)) -> dict:
    if not user.get("is_admin"):
        raise HTTPException(status_code=403, detail="Faqat admin ruxsatiga ega")
    return user


class LoginRequest(BaseModel):
    username: str
    password: str
    totp_code: Optional[str] = None


@router.post("/login")
async def login(req: LoginRequest, response: Response):
    """Lokal login. Agar birinchi marta kirayotgan bo'lsa, parolni o'rnatadi. 2FA tekshiradi."""
    operator = await get_operator_by_username(req.username)
    if not operator or not operator["is_active"]:
        raise HTTPException(status_code=401, detail="Login yoki parol noto'g'ri")

    # Birinchi marta kirish: parolni saqlab qolamiz
    if not operator["password_hash"]:
        hashed_pw = hash_password(req.password)
        await update_operator_password(operator["id"], hashed_pw)
    else:
        # Keyingi kirishlar: parolni tekshiramiz
        if hash_password(req.password) != operator["password_hash"]:
            raise HTTPException(status_code=401, detail="Login yoki parol noto'g'ri")

    # 2FA tekshirish
    if operator.get("totp_secret"):
        if not req.totp_code:
            # 401 bilan require_2fa=true qaytaramiz (Frontend kod so'rashi kerak)
            return Response(
                status_code=401,
                content='{"detail": "2FA kodi kiritilishi shart", "require_2fa": true}',
                media_type="application/json"
            )
        
        totp = pyotp.TOTP(operator["totp_secret"])
        if not totp.verify(req.totp_code):
            raise HTTPException(status_code=401, detail="2FA kodi noto'g'ri")

    await update_operator_last_login(operator["id"])

    # Token yaratish
    access_token = create_access_token(data={"sub": operator["username"]})
    
    # Cookie o'rnatish
    response.set_cookie(
        key=JWT_COOKIE_NAME,
        value=access_token,
        httponly=True,
        max_age=JWT_EXPIRATION_HOURS * 3600,
        samesite="lax",
        secure=False  # Hozircha False (HTTPS yo'q bo'lsa ham ishlaydi)
    )

    return {"message": "Muvaffaqiyatli", "access_token": access_token}


# ==========================================
# 2FA (Google Authenticator) SETUP ENDPOINTS
# ==========================================

@router.get("/2fa/generate")
async def generate_2fa(user: dict = Depends(get_current_user)):
    """QR kod va yangi TOTP secret generatsiya qilish (sozlash uchun)."""
    if user.get("has_2fa"):
        raise HTTPException(status_code=400, detail="2FA allaqachon yoqilgan")
        
    secret = pyotp.random_base32()
    totp = pyotp.TOTP(secret)
    # Tizim nomi va user name ni QR kodga joylashtiramiz
    provisioning_uri = totp.provisioning_uri(name=user["username"], issuer_name="TelegramAssistant")
    
    # QR kodni rasmga (base64) aylantirish
    qr = qrcode.make(provisioning_uri)
    buffered = io.BytesIO()
    qr.save(buffered, format="PNG")
    qr_base64 = base64.b64encode(buffered.getvalue()).decode("utf-8")
    
    return {
        "secret": secret,
        "qr_code_base64": f"data:image/png;base64,{qr_base64}"
    }


class Enable2FARequest(BaseModel):
    secret: str
    code: str

@router.post("/2fa/enable")
async def enable_2fa(req: Enable2FARequest, user: dict = Depends(get_current_user)):
    """Kodni tekshirib 2FA ni saqlash."""
    if user.get("has_2fa"):
        raise HTTPException(status_code=400, detail="2FA allaqachon yoqilgan")
        
    totp = pyotp.TOTP(req.secret)
    if not totp.verify(req.code):
        raise HTTPException(status_code=400, detail="Kod noto'g'ri")
        
    await update_operator_totp_secret(user["id"], req.secret)
    return {"message": "2FA muvaffaqiyatli yoqildi"}


class Disable2FARequest(BaseModel):
    code: str

@router.post("/2fa/disable")
async def disable_2fa(req: Disable2FARequest, user: dict = Depends(get_current_user)):
    """2FA ni o'chirish (avval kod tasdiqlanishi kerak)."""
    if not user.get("has_2fa"):
        raise HTTPException(status_code=400, detail="2FA yoqilmagan")
        
    operator = await get_operator_by_username(user["username"])
    totp = pyotp.TOTP(operator["totp_secret"])
    
    if not totp.verify(req.code):
        raise HTTPException(status_code=400, detail="Kod noto'g'ri")
        
    await update_operator_totp_secret(user["id"], None)
    return {"message": "2FA o'chirildi"}


@router.get("/me")
async def get_me(user: dict = Depends(get_current_user)):
    """Joriy operator ma'lumotlarini qaytarish."""
    return user


@router.get("/logout")
async def logout(response: Response):
    """Logout - cookie'ni tozalash."""
    response.delete_cookie(JWT_COOKIE_NAME, path="/")
    return {"message": "Logged out", "redirect_url": "/"}


class CreateOperatorRequest(BaseModel):
    username: str
    full_name: str
    platform_role: str = "operator"


@router.post("/operators")
async def create_new_operator(req: CreateOperatorRequest, user: dict = Depends(require_admin)):
    """(Admin) Yangi operator qo'shish."""
    # Parol va 2FA NULL bo'lib saqlanadi
    new_op = await create_operator(
        username=req.username,
        full_name=req.full_name,
        platform_role=req.platform_role
    )
    return {"message": "Operator yaratildi", "operator": new_op}


