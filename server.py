"""
Telegram Support Platform - Asosiy Server.

FastAPI (web panel API + statik fayllar) va Telegram Bot
birgalikda ishga tushiradi.

Ishga tushirish:
    python server.py
"""

import logging
import os
from contextlib import asynccontextmanager

import uvicorn
from fastapi import FastAPI, WebSocket, WebSocketDisconnect
from fastapi.middleware.cors import CORSMiddleware
from fastapi.staticfiles import StaticFiles
from fastapi.responses import FileResponse
from telegram.ext import (
    Application, CommandHandler, CallbackQueryHandler,
    MessageHandler, filters,
)

from config import (
    WEB_HOST, WEB_PORT,
    CORS_ORIGINS,
    JWT_COOKIE_NAME, JWT_SECRET, JWT_ALGORITHM
)
from database import init_db, get_all_bots, create_bot, get_operator_by_username
from api import auth, chats, stats, settings, bots, files, operator_bots
from api.websocket import ws_manager
from bot_manager import bot_manager
import config
import jwt

# Logging
logging.basicConfig(
    format="%(asctime)s - %(name)s - %(levelname)s - %(message)s",
    level=logging.INFO,
)
logging.getLogger("httpx").setLevel(logging.WARNING)
logging.getLogger("httpcore").setLevel(logging.WARNING)
logging.getLogger("uvicorn.access").setLevel(logging.WARNING)

logger = logging.getLogger(__name__)

# Bot application (global) removed in Phase 3
# Handlers are now registered in bot_manager.py

@asynccontextmanager
async def lifespan(app: FastAPI):
    """FastAPI lifecycle - bot va bazani ishga tushirish/to'xtatish."""
    
    # ---- STARTUP ----
    logger.info("Server ishga tushmoqda...")

    # Bazani yaratish
    await init_db()

    # Agar bots jadvali bo'sh bo'lsa va .env da BOT_TOKEN bo'lsa,
    # avtomatik ravishda birinchi botni qo'shamiz (migratsiya)
    bots = await get_all_bots()
    if not bots and getattr(config, "BOT_TOKEN", None) and getattr(config, "GROUP_ID", None):
        logger.info("Yangi tizim: .env dagi botni bazaga avtomatik qo'shmoqdamiz...")
        await create_bot(
            name="Default Bot",
            token=config.BOT_TOKEN,
            group_id=config.GROUP_ID,
            description="Initial bot from .env",
            color="#0088cc"
        )

    # Barcha botlarni ishga tushirish
    await bot_manager.start_all()
    logger.info(f"Server tayyor: http://{WEB_HOST}:{WEB_PORT}")
    
    yield

    # ---- SHUTDOWN ----
    logger.info("Botlar to'xtatilmoqda...")
    await bot_manager.stop_all()
    logger.info("Server to'xtatildi.")


# ============================================================
# FASTAPI APPLICATION
# ============================================================

app = FastAPI(
    title="Telegram Support Platform",
    version="2.0",
    lifespan=lifespan,
    docs_url="/swagger",
    redoc_url=None,
)

# CORS
app.add_middleware(
    CORSMiddleware,
    allow_origins=CORS_ORIGINS,
    allow_origin_regex=r"https?://(.*\.)?(example\.com|localhost|127\.0\.0\.1|192\.168\.\d+\.\d+|10\.\d+\.\d+\.\d+)(:\d+)?",
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
)

# API routerlar
app.include_router(auth.router)
app.include_router(chats.router)
app.include_router(operator_bots.router)
app.include_router(stats.router)
app.include_router(settings.router)
app.include_router(bots.router)
app.include_router(files.router)


# ============================================================
# WEBSOCKET ENDPOINT
# ============================================================

@app.websocket("/ws")
async def websocket_endpoint(websocket: WebSocket):
    """
    WebSocket ulanish - real-time xabar olish.
    """
    # Cookie'dan autentifikatsiya (Lokal JWT)
    cookies = websocket.cookies
    token = cookies.get(JWT_COOKIE_NAME)
    if not token:
        await websocket.close(code=4001, reason="Cookie topilmadi")
        return

    try:
        payload = jwt.decode(token, JWT_SECRET, algorithms=[JWT_ALGORITHM])
        username: str = payload.get("sub")
        if not username:
            raise ValueError()
    except Exception:
        await websocket.close(code=4001, reason="Token yaroqsiz")
        return

    operator = await get_operator_by_username(username)
    if not operator or not operator["is_active"]:
        await websocket.close(code=4003, reason="Ruxsat yoq")
        return

    # Ulanish
    await ws_manager.connect(websocket, username)
    try:
        while True:
            # Client dan kelgan xabarlarni qabul qilish (ping/pong uchun)
            data = await websocket.receive_text()
            # Hozircha client xabarlari e'tiborga olinmaydi
    except WebSocketDisconnect:
        ws_manager.disconnect(username)


# ============================================================
# STATIC FILES (Web Panel)
# ============================================================

WEB_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "web")

if os.path.exists(WEB_DIR):
    # CSS va JS fayllarni serve qilish
    css_dir = os.path.join(WEB_DIR, "css")
    js_dir = os.path.join(WEB_DIR, "js")

    if os.path.exists(css_dir):
        app.mount("/css", StaticFiles(directory=css_dir), name="css")
    if os.path.exists(js_dir):
        app.mount("/js", StaticFiles(directory=js_dir), name="js")

    @app.get("/")
    async def serve_login():
        """Login sahifasi."""
        return FileResponse(os.path.join(WEB_DIR, "index.html"))

    @app.get("/dashboard")
    async def serve_dashboard():
        """Dashboard sahifasi."""
        return FileResponse(os.path.join(WEB_DIR, "dashboard.html"))

    @app.get("/chats")
    async def serve_chats():
        """Chatlar sahifasi."""
        return FileResponse(os.path.join(WEB_DIR, "chats.html"))

    @app.get("/settings")
    async def serve_settings():
        """Sozlamalar sahifasi."""
        return FileResponse(os.path.join(WEB_DIR, "settings.html"))


# ============================================================
# ENTRY POINT
# ============================================================

if __name__ == "__main__":
    uvicorn.run(
        "server:app",
        host=WEB_HOST,
        port=WEB_PORT,
        reload=False,
        log_level="info",
    )
