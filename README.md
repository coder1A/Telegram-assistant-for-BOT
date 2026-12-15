<div align="center">
  <h1>🤖 Telegram Support Assistant Bot</h1>
  <p><strong>A Next-Generation, Open-Source Support Platform for Telegram Communities</strong></p>
  
  <p>
    <a href="https://github.com/coder1A/Telegram-assistant-for-BOT/stargazers"><img src="https://img.shields.io/github/stars/coder1A/Telegram-assistant-for-BOT?style=for-the-badge&color=yellow" alt="Stars"></a>
    <a href="https://github.com/coder1A/Telegram-assistant-for-BOT/network/members"><img src="https://img.shields.io/github/forks/coder1A/Telegram-assistant-for-BOT?style=for-the-badge&color=blue" alt="Forks"></a>
    <a href="https://github.com/coder1A/Telegram-assistant-for-BOT/issues"><img src="https://img.shields.io/github/issues/coder1A/Telegram-assistant-for-BOT?style=for-the-badge&color=red" alt="Issues"></a>
    <img src="https://img.shields.io/badge/.NET-9.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" alt=".NET">
    <img src="https://img.shields.io/badge/React-19-20232A?style=for-the-badge&logo=react" alt="React">
  </p>
</div>

---

## 🌟 Why Choose This Support Bot?

Tired of chaotic customer support in Telegram? Say hello to **Telegram Support Assistant Bot** – the ultimate tool that bridges the gap between your users and your support team, directly inside Telegram!

Instead of managing hundreds of private messages, this bot creates a **dedicated Forum Topic** for every single user inside a private staff group. Your operators can collaborate, discuss, and reply to customers seamlessly without ever leaving Telegram!

### 🔥 Killer Features

- 💬 **1-on-1 Dedicated Topics:** Every user gets their own private "room" (Topic) in your staff group.
- 👥 **Team Collaboration:** Multiple operators can view and reply to the same user. No more "Who is talking to this client?" confusion.
- ⚡ **Auto-FAQ System:** Reduce server load! Bot automatically answers the most common questions before they even reach a human.
- ⏰ **Smart Working Hours:** Define your business hours (e.g., Mon-Fri, 9 AM - 6 PM). The bot will automatically notify users if they write during off-hours.
- 🏖️ **Holiday Mode:** Built-in holiday management. Customers are instantly informed if your team is out celebrating!
- 📎 **Full Media Support:** Send and receive Text, Photos, Videos, Voice Messages, and Documents flawlessly.
- 🔐 **Enterprise-Grade Security:** Includes a fully-featured Admin Web Panel built with **ASP.NET Core** and **React**, featuring JWT authentication and **Two-Factor Authentication (2FA)**.

---

## 🚀 Quick Start Guide

### 1. Prerequisites
- [.NET SDK 9](https://dotnet.microsoft.com/download/dotnet/9.0)
- [Node.js](https://nodejs.org) 22+
- A Telegram Bot Token from [@BotFather](https://t.me/BotFather)
- A Telegram Group with **Topics (Forums)** enabled.

### 2. Installation
Clone the repository and build the web panel:
```bash
git clone https://github.com/coder1A/Telegram-assistant-for-BOT.git
cd Telegram-assistant-for-BOT
cd frontend
npm install
npm run build
cd ..
```

### 3. Configuration
Duplicate the example environment file and fill in your details:
```bash
cp .env.example .env
```
Inside `.env`, set your `BOT_TOKEN` and your Staff `GROUP_ID` (where topics will be created).

### 4. Run the Platform
Start the bot and the Web API simultaneously:
```bash
dotnet run --project backend -c Release
```
*Your bot is now live, and the Web Panel is accessible at `http://localhost:8000`!*

On Windows you can run `start.bat` instead; with Docker, `docker compose up -d --build`.

**Frontend development:** keep the backend running and start `npm run dev` in `frontend/` (`http://localhost:5173`, hot reload).

---

## 🎮 Operator Commands (In-Group)
Your team can control the bot directly from the Telegram Staff Group:

| Command | Action | Example |
|---|---|---|
| `/set_faq <text>` | Updates the automated FAQ response. | `/set_faq We are open 9-6!` |
| `/add_holiday <date> <name>` | Registers a new holiday. | `/add_holiday 2026-01-01 New Year` |
| `/holidays` | Lists all upcoming holidays. | `/holidays` |
| `/stats` | Shows live system statistics. | `/stats` |
| `/close` | Closes a user's ticket/topic. | `/close` (Inside a topic) |

---

## 🏗️ Architecture Under the Hood

Built with a robust, modern tech stack designed to scale:
- **Telegram Interface:** `Telegram.Bot` (long polling, one client per bot)
- **API:** `ASP.NET Core 9` minimal APIs + WebSocket (`backend/`)
- **Database:** `SQLite` via `Microsoft.Data.Sqlite` (`bot_database.db` in the project root)
- **Security:** HS256 JWT session cookie, TOTP 2FA (Google Authenticator compatible).

```text
User ➔ Bot ➔ SQLite Database ➔ ASP.NET Core WebSocket ➔ Web Dashboard
  ↑                               ↓
   `-- Telegram Forum Topic ⟵ Operator
```

---

## 🤝 Contributing

We welcome contributions! Have an idea? Found a bug? 
Feel free to open an **Issue** or submit a **Pull Request**. Let's build the best Telegram Support platform together!

## 📜 License

This project is open-source and available under the **MIT License**. Use it, modify it, and scale your community!
