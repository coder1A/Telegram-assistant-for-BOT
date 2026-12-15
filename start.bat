@echo off
title Telegram Support Bot
cd /d "%~dp0"
if not exist "frontend\dist\index.html" (
    echo Web panel yig'ilmoqda...
    pushd frontend
    call npm install
    call npm run build
    popd
)
echo Bot va Web panel ishga tushirilmoqda...
:loop
dotnet run --project backend -c Release
echo.
echo Server kutilmaganda to'xtadi! 5 soniyadan so'ng qayta ishga tushadi...
timeout /t 5
goto loop
