#!/bin/bash
# ============================================
# Telegram Support Bot — Server Deploy Script
# ============================================
# Ishlatish: ssh server "bash -s" < deploy.sh
# Yoki serverda: bash deploy.sh
# ============================================

set -e

APP_DIR="/opt/supportbot"
REPO_URL="https://github.com/username/itsupportbot.git"
BRANCH="main"

echo "=========================================="
echo "  Telegram Support Bot — Deploy"
echo "=========================================="

# 1. Kodni olish
if [ -d "$APP_DIR/.git" ]; then
    echo ">>> Git pull..."
    cd "$APP_DIR"
    git pull origin $BRANCH
else
    echo ">>> Git clone..."
    sudo mkdir -p "$APP_DIR"
    sudo chown $USER:$USER "$APP_DIR"
    git clone "$REPO_URL" "$APP_DIR"
    cd "$APP_DIR"
fi

# 2. Build (serverda .NET SDK 9 va Node.js 22+ o'rnatilgan bo'lishi kerak)
echo ">>> React panel yig'ilmoqda..."
(cd "$APP_DIR/frontend" && npm ci && npm run build)

echo ">>> Backend yig'ilmoqda..."
sudo systemctl stop supportbot 2>/dev/null || true
dotnet publish "$APP_DIR/backend" -c Release -o "$APP_DIR/publish_backend"

# 3. .env tekshirish
if [ ! -f "$APP_DIR/.env" ]; then
    echo ">>> .env fayl topilmadi! .env.example dan nusxa olinmoqda..."
    cp "$APP_DIR/.env.example" "$APP_DIR/.env"
    echo "!!! MUHIM: $APP_DIR/.env faylni to'ldiring (BOT_TOKEN, GROUP_ID, JWT_SECRET)"
fi

# 4. Systemd service o'rnatish
echo ">>> Systemd service o'rnatilmoqda..."
sudo cp "$APP_DIR/deploy/supportbot.service" /etc/systemd/system/supportbot.service
sudo systemctl daemon-reload
sudo systemctl enable supportbot

# 5. Nginx konfiguratsiya
echo ">>> Nginx konfiguratsiya o'rnatilmoqda..."
sudo cp "$APP_DIR/deploy/nginx.conf" /etc/nginx/sites-available/supportbot
sudo ln -sf /etc/nginx/sites-available/supportbot /etc/nginx/sites-enabled/supportbot
sudo nginx -t && sudo systemctl reload nginx

# 6. Serverni qayta ishga tushirish
echo ">>> Servis qayta ishga tushirilmoqda..."
sudo systemctl restart supportbot

echo ""
echo "=========================================="
echo "  Deploy muvaffaqiyatli yakunlandi!"
echo "=========================================="
echo ""
echo "  Frontend: https://example.com/"
echo "  Backend:  https://api.example.com/"
echo ""
echo "  Holat tekshirish: sudo systemctl status supportbot"
echo "  Loglar:           sudo journalctl -u supportbot -f"
echo "=========================================="
