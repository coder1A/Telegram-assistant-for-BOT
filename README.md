# 🤖 Telegram Support Bot

Telegram yordamchi bot — mijozlar botga yozadi, operatorlar guruhda jamoaviy javob beradi.

## ✨ Imkoniyatlari

- 📋 **FAQ tugmasi** — Ko'p beriladigan savollarga avtomatik javob
- 💬 **Operatorga ulanish** — Mijoz operatorlar bilan chat boshlaydi
- 📂 **Forum Topics** — Har bir mijoz uchun alohida mavzu (tartibli)
- 👥 **Ko'p operatorli** — 2-3+ operator jamoaviy ishlaydi
- ⏰ **Ish vaqti nazorati** — Dush–Juma, 09:00–18:00
- 📅 **Bayram kunlari** — Bayramlarda avtomatik ogohlantirish
- 📎 **Media qo'llab-quvvatlash** — Matn, rasm, video, fayl, ovozli xabar

## 🚀 O'rnatish

### 1. Python kutubxonalarini o'rnatish

```bash
pip install -r requirements.txt
```

### 2. Bot yaratish

1. Telegramda [@BotFather](https://t.me/BotFather) ga kiring
2. `/newbot` buyrug'ini yuboring
3. Bot nomini va username'ini kiriting
4. Olingan **API Token** ni ko'chirib oling

### 3. Forum guruh yaratish

1. Telegramda yangi **guruh** oching
2. Guruh sozlamalaridan → **Topics (Mavzular)** ni yoqing
3. Botni guruhga qo'shing va **admin** qiling (xabar yuborish, mavzu boshqarish huquqlari kerak)
4. Barcha operatorlarni guruhga qo'shing

### 4. Guruh ID sini olish

Botni guruhga qo'shganingizdan keyin, guruhda biror xabar yozing. 
Keyin brauzerda quyidagi havolani oching (TOKEN ni almashtiring):

```
https://api.telegram.org/bot<TOKEN>/getUpdates
```

Javobda `"chat": {"id": -100xxxxxxxxxx}` ko'rinishida guruh ID si bo'ladi.

### 5. .env faylini yaratish

`.env.example` faylini `.env` deb nusxalab, qiymatlarini kiriting:

```bash
copy .env.example .env
```

`.env` faylini oching va to'ldiring:
```env
BOT_TOKEN=1234567890:ABCdefGHIjklMNOpqrSTUvwxYZ
GROUP_ID=-1001234567890
```

### 6. Botni ishga tushirish

```bash
python bot.py
```

## 📋 Admin Buyruqlari

Bu buyruqlar **faqat operatorlar guruhida** ishlaydi:

| Buyruq | Tavsif | Misol |
|--------|--------|-------|
| `/set_faq <matn>` | FAQ matnini o'zgartirish | `/set_faq Bizning ish vaqtimiz 9-18` |
| `/add_holiday <sana> <nom>` | Bayram kuni qo'shish | `/add_holiday 2026-03-21 Navro'z` |
| `/remove_holiday <sana>` | Bayram kunini o'chirish | `/remove_holiday 2026-03-21` |
| `/holidays` | Bayram kunlari ro'yxati | `/holidays` |
| `/stats` | Bot statistikasi | `/stats` |
| `/close` | Joriy murojaatni yopish | Topic ichida `/close` |

## 📁 Loyiha tuzilmasi

```
Telegram asistant/
├── bot.py                    # Asosiy ishga tushirish fayli
├── config.py                 # Barcha sozlamalar
├── database.py               # SQLite bilan ishlash
├── handlers/
│   ├── __init__.py
│   ├── start.py              # /start va tugmalar
│   ├── faq.py                # FAQ tugmasi
│   ├── user_message.py       # Mijoz → Guruh
│   └── admin_reply.py        # Operator → Mijoz + buyruqlar
├── utils/
│   ├── __init__.py
│   ├── working_hours.py      # Ish vaqti tekshiruvi
│   └── helpers.py            # Yordamchi funksiyalar
├── requirements.txt          # Kutubxonalar
├── .env.example              # Env namunasi
└── README.md                 # Shu fayl
```

## 🔄 Ishlash tartibi

```
Mijoz → /start → [FAQ] yoki [Operatorga ulanish]
                         ↓
              Xabar yozadi → Bot guruhga yuboradi (Topic ichiga)
                         ↓
              Operator Topic'da javob yozadi
                         ↓
              Bot javobni mijozga yuboradi
```

## ⚙️ Sozlamalarni o'zgartirish

`config.py` faylidagi asosiy sozlamalar:

- `WORK_START_HOUR` — Ish boshlanish soati (standart: 9)
- `WORK_END_HOUR` — Ish tugash soati (standart: 18)
- `WORK_DAYS` — Ish kunlari (standart: Dush–Juma)
- `TIMEZONE` — Vaqt zonasi (standart: Asia/Tashkent)
- Barcha xabar matnlari `MSG_*` o'zgaruvchilarida

## 📝 Litsenziya

Bepul foydalanish uchun.
