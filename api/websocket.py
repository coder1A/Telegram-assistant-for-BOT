"""
WebSocket Manager - operatorlarga real-time xabar yuborish.

Yangi xabar kelganda, barcha ulangan operatorlarga darhol bildiradi.
"""

import logging
import json
from typing import Any
from fastapi import WebSocket

logger = logging.getLogger(__name__)


class ConnectionManager:
    """
    WebSocket ulanishlarni boshqarish.
    
    Har bir operator o'z WebSocket ulanishi orqali real-time
    yangilanishlarni oladi.
    """

    def __init__(self):
        # {operator_username: WebSocket}
        self.active_connections: dict[str, WebSocket] = {}

    async def connect(self, websocket: WebSocket, username: str):
        """Yangi WebSocket ulanishni qabul qilish."""
        await websocket.accept()
        self.active_connections[username] = websocket
        logger.info(f"WebSocket connected: {username} (total: {len(self.active_connections)})")

    def disconnect(self, username: str):
        """WebSocket ulanishni o'chirish."""
        self.active_connections.pop(username, None)
        logger.info(f"WebSocket disconnected: {username} (total: {len(self.active_connections)})")

    async def send_to_user(self, username: str, data: dict):
        """Bitta operatorga xabar yuborish."""
        ws = self.active_connections.get(username)
        if ws:
            try:
                await ws.send_text(json.dumps(data, default=str))
            except Exception as e:
                logger.warning(f"Failed to send to {username}: {e}")
                self.disconnect(username)

    async def broadcast(self, data: dict):
        """Barcha ulangan operatorlarga xabar yuborish."""
        disconnected = []
        for username, ws in self.active_connections.items():
            try:
                await ws.send_text(json.dumps(data, default=str))
            except Exception:
                disconnected.append(username)

        for username in disconnected:
            self.disconnect(username)

    async def broadcast_new_message(self, message_data: dict):
        """Yangi xabar haqida barcha operatorlarga xabar berish."""
        await self.broadcast({
            "type": "new_message",
            "bot_id": message_data.get("bot_id", 1),
            "data": message_data,
        })

    async def broadcast_chat_update(self, user_id: int, update_type: str, bot_id: int = 1):
        """Chat holati o'zgarganda (yopilgan, yangi chat) xabar berish."""
        await self.broadcast({
            "type": "chat_update",
            "bot_id": bot_id,
            "data": {"user_id": user_id, "update_type": update_type},
        })


# Global manager instance
ws_manager = ConnectionManager()
