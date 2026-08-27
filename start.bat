@echo off
title Telegram Support Bot
cd /d "C:\Users\User\Desktop\Telegram asistant"
echo Bot va Web panel ishga tushirilmoqda...
:loop
"C:\Users\User\AppData\Local\Programs\Python\Python311\python.exe" server.py
echo.
echo Server kutilmaganda to'xtadi! 5 soniyadan so'ng qayta ishga tushadi...
timeout /t 5
goto loop
