from fastapi import APIRouter, HTTPException
from fastapi.responses import RedirectResponse
from bot_manager import bot_manager

router = APIRouter(prefix="/api/files", tags=["files"])

@router.get("/{bot_id}/{file_id}")
async def get_telegram_file(bot_id: int, file_id: str):
    """
    Telegram'dan faylni olish uchun file_id orqali haqiqiy fayl URL'sini qaytaradi
    yoki to'g'ridan-to'g'ri o'sha URL'ga yo'naltiradi (redirect).
    """
    app_instance = bot_manager.apps.get(bot_id)
    if not app_instance:
        raise HTTPException(status_code=404, detail="Bot topilmadi")

    try:
        # Telegram API orqali fayl ma'lumotlarini olish
        file = await app_instance.bot.get_file(file_id)
        
        # Faylning haqiqiy yuklab olish manzili (URL)
        # file.file_path orqali Telegram serveridagi manzilni olamiz
        # Buni to'g'ridan-to'g'ri qaytarish yoki yo'naltirish mumkin.
        file_url = file.file_path
        
        if not file_url:
             raise HTTPException(status_code=404, detail="Fayl URL topilmadi")
             
        if not file_url.startswith("http"):
            file_url = f"https://api.telegram.org/file/bot{app_instance.bot.token}/{file_url}"
             
        # Faylni yuklash manziliga redirect qilamiz
        return RedirectResponse(url=file_url)

    except Exception as e:
        raise HTTPException(status_code=500, detail=str(e))
