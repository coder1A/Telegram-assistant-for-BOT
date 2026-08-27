/**
 * Asosiy ilovaning logikasi — Chatlar sahifasi.
 */

const App = {
    currentChatUserId: null,
    currentBotId: 1, // Default bot
    chats: [],
    messages: [],
    cannedResponses: [],
    bots: [],

    /** Botlar ro'yxatini yuklash va UI ni to'ldirish */
    async loadBots() {
        try {
            const data = await API.get('/api/bots');
            if (data && data.bots) {
                this.bots = data.bots;
                // Update all select elements on the page (in case there are multiple)
                document.querySelectorAll('#botSelect').forEach(selectEl => {
                    selectEl.innerHTML = this.bots.map(b => 
                        `<option value="${b.id}">${b.name}</option>`
                    ).join('');
                });
                
                if (this.bots.length > 0) {
                    const savedBotId = localStorage.getItem('selectedBotId');
                    if (savedBotId && this.bots.some(b => b.id == savedBotId)) {
                        this.currentBotId = parseInt(savedBotId, 10);
                    } else {
                        this.currentBotId = this.bots[0].id;
                    }
                    
                    document.querySelectorAll('#botSelect').forEach(selectEl => {
                        selectEl.value = this.currentBotId;
                    });
                }
            }
        } catch (e) {
            console.error("Botlarni yuklashda xatolik", e);
        }
    },

    /** Chatlar sahifasini boshlash */
    async initChats() {
        await this.loadBots();
        await this.loadChats();
        this.setupChatInput();
        this.setupSearch();
        this.setupFilters();

        // WebSocket orqali real-time yangilanish
        WS.onMessage((data) => this.handleWsMessage(data));
        WS.connect();
    },

    /** Dashboard sahifasini boshlash */
    async initDashboard() {
        await this.loadBots();
        await this.loadStats();
    },

    /** Sozlamalar sahifasini boshlash */
    async initSettings() {
        await this.loadBots();
        await this.loadFaq();
        await this.loadHolidays();
        await this.loadCannedResponses();
        await this.load2FAStatus(); // Yangi 2FA
        if (Auth.isAdmin()) {
            await this.loadOperators();
        } else {
            // Admin bo'lmaganlardan maxsus qismlarni yashirish
            document.querySelectorAll('[data-admin-only]').forEach(el => el.style.display = 'none');
        }
    },

    // ============================================================
    // CHATLAR
    // ============================================================

    async loadChats() {
        try {
            const data = await API.get(`/api/chats?bot_id=${this.currentBotId}`);
            if (data) {
                this.chats = data.chats || [];
                this.renderChatList();
                if (this.currentChatUserId) {
                    const currentChat = this.chats.find(c => c.user_id === this.currentChatUserId);
                    this.updateResolveButton(currentChat);
                }
            }
        } catch (e) {
            Toast.show('Failed to load chats', 'error');
        }
    },

    updateResolveButton(chat) {
        const resolveBtn = document.getElementById('resolveBtn');
        if (resolveBtn) {
            if (chat && chat.state === 'connected') {
                resolveBtn.style.display = '';
            } else {
                resolveBtn.style.display = 'none';
            }
        }
    },

    renderChatList(filter = 'all') {
        const listEl = document.getElementById('chatList');
        if (!listEl) return;

        let filtered = this.chats;
        if (filter === 'active') {
            filtered = this.chats.filter(c => c.state === 'connected');
        } else if (filter === 'closed') {
            filtered = this.chats.filter(c => c.state !== 'connected');
        }

        if (filtered.length === 0) {
            listEl.innerHTML = `
                <div style="padding: 40px 16px; text-align: center; color: var(--text-muted);">
                    <div style="font-size: 40px; margin-bottom: 12px;">💬</div>
                    <p>Chatlar yo'q</p>
                </div>`;
            return;
        }

        listEl.innerHTML = filtered.map(chat => {
            const initials = (chat.full_name || chat.username || '?').charAt(0).toUpperCase();
            const name = chat.full_name || chat.username || `ID: ${chat.user_id}`;
            const preview = chat.last_message_type !== 'text'
                ? `📎 ${chat.last_message_type}`
                : (chat.last_message || '');
            const time = chat.last_message_time
                ? new Date(chat.last_message_time + 'Z').toLocaleTimeString('uz', { hour: '2-digit', minute: '2-digit' })
                : '';
            const isActive = chat.user_id === this.currentChatUserId;
            const unread = chat.unread_count > 0
                ? `<div class="chat-badge">${chat.unread_count}</div>` : '';

            return `
                <div class="chat-item ${isActive ? 'active' : ''}"
                     onclick="App.selectChat(${chat.user_id})" data-user-id="${chat.user_id}">
                    <div class="avatar avatar-sm">${initials}</div>
                    <div class="chat-item-content">
                        <div class="chat-item-top">
                            <span class="chat-item-name">${this.escapeHtml(name)}</span>
                            <span class="chat-item-time">${time}</span>
                        </div>
                        <div class="chat-item-bottom">
                            <span class="chat-item-msg">${this.escapeHtml(preview)}</span>
                            ${unread}
                        </div>
                    </div>
                </div>`;
        }).join('');
    },

    async selectChat(userId) {
        this.currentChatUserId = userId;
        this.renderChatList();

        // Chat header yangilash
        const chat = this.chats.find(c => c.user_id === userId);
        const headerName = document.getElementById('chatHeaderName');
        const headerStatus = document.getElementById('chatHeaderStatus');
        const headerAvatar = document.getElementById('chatHeaderAvatar');
        const windowEl = document.getElementById('chatWindow');
        const contextEl = document.getElementById('contextPanel');
        const emptyEl = document.getElementById('noChat');

        if (windowEl) {
            windowEl.style.display = 'flex';
            // Also add .open for mobile slide-in
            windowEl.classList.add('open');
        }
        if (contextEl) contextEl.style.display = 'flex';
        if (emptyEl) emptyEl.style.display = 'none';

        if (chat) {
            const name = chat.full_name || chat.username || `ID: ${userId}`;
            const initials = name.charAt(0).toUpperCase();
            if (headerName) headerName.textContent = name;
            if (headerAvatar) headerAvatar.textContent = initials;
            if (headerStatus) headerStatus.textContent = chat.state === 'connected' ? '🟢 Active' : '⚪ Inactive';
            
            const cAvatar = document.getElementById('contextAvatar');
            const cName = document.getElementById('contextName');
            const cUser = document.getElementById('contextUsername');
            const cId = document.getElementById('contextId');
            if (cAvatar) cAvatar.textContent = initials;
            if (cName) cName.textContent = name;
            if (cUser) cUser.textContent = chat.username ? '@' + chat.username : '-';
            if (cId) cId.textContent = userId;
            this.updateResolveButton(chat);
        }

        await this.loadMessages(userId);
    },

    async loadMessages(userId) {
        try {
            const data = await API.get(`/api/chats/${userId}/messages?bot_id=${this.currentBotId}`);
            if (data) {
                this.messages = data.messages || [];
                this.renderMessages();
            }
        } catch (e) {
            Toast.show('Failed to load messages', 'error');
        }
    },

    renderMessages() {
        const container = document.getElementById('chatMessages');
        if (!container) return;

        if (this.messages.length === 0) {
            container.innerHTML = `
                <div style="text-align: center; color: var(--text-muted); padding: 40px;">
                    Xabarlar yo'q
                </div>`;
            return;
        }

        container.innerHTML = this.messages.map(msg => {
            const time = new Date(msg.created_at + 'Z').toLocaleTimeString('uz', {
                hour: '2-digit', minute: '2-digit'
            });
            
            let content = '';
            if (msg.content_type === 'text') {
                content = this.escapeHtml(msg.content);
            } else {
                const fileUrl = `/api/files/${this.currentBotId}/${msg.content}`;
                if (msg.content_type === 'photo') {
                    content = `<a href="${fileUrl}" target="_blank"><img src="${fileUrl}" alt="Photo" style="max-width: 100%; border-radius: 8px; margin-bottom: 5px; cursor: pointer;"></a>`;
                    if (msg.caption) content += `<br><span>${this.escapeHtml(msg.caption)}</span>`;
                } else if (msg.content_type === 'video') {
                    content = `<video src="${fileUrl}" controls style="max-width: 100%; border-radius: 8px; margin-bottom: 5px;"></video>`;
                    if (msg.caption) content += `<br><span>${this.escapeHtml(msg.caption)}</span>`;
                } else if (msg.content_type === 'voice' || msg.content_type === 'audio') {
                    content = `<audio src="${fileUrl}" controls style="max-width: 100%;"></audio>`;
                } else {
                    // Document yoki boshqa
                    content = `<a href="${fileUrl}" target="_blank" class="file-link" style="color: inherit; text-decoration: underline;">📎 ${msg.content_type} (Yuklab olish)</a>`;
                }
            }

            return `
                <div class="message ${msg.direction}">
                    <div class="message-bubble">
                        ${content}
                    </div>
                    <div class="message-meta">
                        <span>${time}</span>
                        ${msg.direction === 'outgoing' ? '<svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><polyline points="20 6 9 17 4 12"></polyline></svg>' : ''}
                    </div>
                </div>`;
        }).join('');

        container.scrollTop = container.scrollHeight;
    },

    setupChatInput() {
        const input = document.getElementById('messageInput');
        const sendBtn = document.getElementById('sendBtn');
        if (!input || !sendBtn) return;

        const send = async () => {
            const text = input.value.trim();
            if (!text || !this.currentChatUserId) return;

            sendBtn.disabled = true;
            try {
                await API.post(`/api/chats/${this.currentChatUserId}/messages?bot_id=${this.currentBotId}`, { text });
                input.value = '';
                // Xabar WebSocket orqali keladi, lekin tezroq ko'rsatish uchun qo'shamiz
                this.messages.push({
                    direction: 'outgoing',
                    content_type: 'text',
                    content: text,
                    created_at: new Date().toISOString().replace('Z', ''),
                });
                this.renderMessages();
            } catch (e) {
                Toast.show(e.message || 'Failed to send message', 'error');
            }
            sendBtn.disabled = false;
            input.focus();
        };

        sendBtn.addEventListener('click', send);
        input.addEventListener('keydown', (e) => {
            if (e.key === 'Enter' && !e.shiftKey) {
                e.preventDefault();
                send();
            }
        });
    },

    setupSearch() {
        const input = document.getElementById('searchInput');
        if (!input) return;

        input.addEventListener('input', () => {
            const query = input.value.toLowerCase();
            document.querySelectorAll('.chat-item').forEach(item => {
                const name = item.querySelector('.chat-item-name')?.textContent?.toLowerCase() || '';
                item.style.display = name.includes(query) ? '' : 'none';
            });
        });
    },

    setupFilters() {
        document.querySelectorAll('.filter-btn').forEach(btn => {
            btn.addEventListener('click', () => {
                document.querySelectorAll('.filter-btn').forEach(b => b.classList.remove('active'));
                btn.classList.add('active');
                this.renderChatList(btn.dataset.filter);
            });
        });
    },

    async closeChat() {
        if (!this.currentChatUserId) return;
        if (!(await ConfirmModal.show('Murojaatni yopishni xohlaysizmi?'))) return;

        try {
            await API.post(`/api/chats/${this.currentChatUserId}/close?bot_id=${this.currentBotId}`);
            Toast.show('Conversation resolved', 'success');
            await this.loadChats();
        } catch (e) {
            Toast.show('An error occurred', 'error');
        }
    },

    closeChatWindow() {
        const windowEl = document.getElementById('chatWindow');
        if (windowEl) {
            windowEl.classList.remove('open');
        }
        // Deselect chat visually
        this.currentChatUserId = null;
        this.renderChatList();
    },

    // ============================================================
    // WEBSOCKET HANDLER
    // ============================================================

    handleWsMessage(data) {
        if (!data) return;

        // Boshqa botga tegishli xabarlarni e'tiborsiz qoldiramiz
        if (data.bot_id && data.bot_id !== this.currentBotId) {
            return;
        }

        if (data.type === 'new_message') {
            const msg = data.data;
            // Agar hozir ochiq chatga tegishli bo'lsa — xabarni qo'shamiz
            if (msg.user_id === this.currentChatUserId) {
                // Duplikat tekshirish
                if (!this.messages.find(m => m.id === msg.id)) {
                    this.messages.push({
                        id: msg.id,
                        direction: msg.direction,
                        content_type: msg.content_type,
                        content: msg.content,
                        created_at: new Date().toISOString().replace('Z', ''),
                    });
                    this.renderMessages();
                }
            }
            // Chat ro'yxatini yangilash
            this.loadChats();

            // Incoming xabar bo'lsa, ovozli signal
            if (msg.direction === 'incoming') {
                this.playNotificationSound();
            }
        } else if (data.type === 'chat_update') {
            this.loadChats();
        }
    },

    playNotificationSound() {
        try {
            const ctx = new (window.AudioContext || window.webkitAudioContext)();
            const osc = ctx.createOscillator();
            const gain = ctx.createGain();
            osc.connect(gain);
            gain.connect(ctx.destination);
            osc.frequency.value = 800;
            gain.gain.value = 0.1;
            osc.start();
            osc.stop(ctx.currentTime + 0.15);
        } catch (e) { /* ignore */ }
    },

    // ============================================================
    // DASHBOARD
    // ============================================================

    async loadStats() {
        try {
            const stats = await API.get(`/api/stats?bot_id=${this.currentBotId}`);
            if (!stats) return;

            this.setStatValue('totalUsers', stats.total_users);
            this.setStatValue('todayNewUsers', stats.today_new_users);
            this.setStatValue('totalMessages', stats.total_messages);
            this.setStatValue('todayMessages', stats.today_messages);
            this.setStatValue('unansweredChats', stats.unanswered_chats);
            this.setStatValue('activeChats', stats.active_chats);
        } catch (e) {
            Toast.show('Failed to load statistics', 'error');
        }
    },

    setStatValue(id, value) {
        const el = document.getElementById(id);
        if (el) el.textContent = value ?? 0;
    },

    // ============================================================
    // SOZLAMALAR
    // ============================================================

    async loadFaq() {
        try {
            const data = await API.get('/api/settings/faq');
            const el = document.getElementById('faqText');
            if (el && data) el.value = data.faq_text || '';
        } catch (e) { /* ignore */ }
    },

    async saveFaq() {
        const el = document.getElementById('faqText');
        if (!el) return;
        try {
            await API.put('/api/settings/faq', { text: el.value });
            Toast.show('FAQ updated', 'success');
        } catch (e) {
            Toast.show(e.message || 'Error', 'error');
        }
    },

    async loadHolidays() {
        try {
            const data = await API.get('/api/settings/holidays');
            const tbody = document.getElementById('holidaysList');
            if (!tbody || !data) return;

            tbody.innerHTML = (data.holidays || []).map(h => `
                <tr>
                    <td>${h.date}</td>
                    <td>${this.escapeHtml(h.name)}</td>
                    <td style="text-align: right;"><button class="btn btn-danger" style="padding: 6px 12px; font-size: 13px;" onclick="App.removeHoliday('${h.date}')" data-admin-only>O'chirish</button></td>
                </tr>
            `).join('');
        } catch (e) { /* ignore */ }
    },

    async addHoliday() {
        const dateEl = document.getElementById('holidayDate');
        const nameEl = document.getElementById('holidayName');
        if (!dateEl || !nameEl) return;

        try {
            await API.post('/api/settings/holidays', {
                date: dateEl.value, name: nameEl.value,
            });
            Toast.show('Holiday added', 'success');
            dateEl.value = '';
            nameEl.value = '';
            await this.loadHolidays();
        } catch (e) {
            Toast.show(e.message || 'Error', 'error');
        }
    },

    async removeHoliday(date) {
        try {
            await API.delete(`/api/settings/holidays/${date}`);
            await this.loadHolidays();
        } catch (e) {
            Toast.show('Error', 'error');
        }
    },

    async loadCannedResponses() {
        try {
            const data = await API.get('/api/settings/canned-responses');
            this.cannedResponses = data?.responses || [];
            const tbody = document.getElementById('cannedList');
            if (!tbody) return;

            tbody.innerHTML = this.cannedResponses.map(r => `
                <tr>
                    <td><strong style="color: var(--text-primary); font-weight: 500;">${this.escapeHtml(r.title)}</strong></td>
                    <td style="color: var(--text-secondary);">${this.escapeHtml(r.text).substring(0, 60)}...</td>
                    <td><span class="badge ${r.category ? 'info' : 'secondary'}">${r.category || 'Umumiy'}</span></td>
                    <td style="text-align: right;"><button class="btn btn-danger" style="padding: 6px 12px; font-size: 13px;" onclick="App.removeCanned(${r.id})" data-admin-only>O'chirish</button></td>
                </tr>
            `).join('');
        } catch (e) { /* ignore */ }
    },

    async addCanned() {
        const title = document.getElementById('cannedTitle');
        const text = document.getElementById('cannedText');
        const cat = document.getElementById('cannedCategory');
        if (!title || !text) return;

        try {
            await API.post('/api/settings/canned-responses', {
                title: title.value, text: text.value, category: cat?.value || '',
            });
            Toast.show('Canned response added', 'success');
            title.value = '';
            text.value = '';
            if (cat) cat.value = '';
            await this.loadCannedResponses();
        } catch (e) {
            Toast.show(e.message || 'Error', 'error');
        }
    },

    async removeCanned(id) {
        try {
            await API.delete(`/api/settings/canned-responses/${id}`);
            await this.loadCannedResponses();
        } catch (e) {
            Toast.show('Error', 'error');
        }
    },



    async loadOperators() {
        try {
            const data = await API.get('/api/settings/operators');
            const tbody = document.getElementById('operatorsList');
            if (!tbody || !data) return;

            tbody.innerHTML = (data.operators || []).map(op => `
                <tr>
                    <td>${this.escapeHtml(op.username)}</td>
                    <td>${this.escapeHtml(op.full_name || '-')}</td>
                    <td><span class="badge ${op.platform_role}">${op.platform_role}</span></td>
                    <td>${op.last_login ? new Date(op.last_login + 'Z').toLocaleString('uz') : '-'}</td>
                </tr>
            `).join('');
        } catch (e) { /* ignore */ }
    },

    // ============================================================
    // CANNED RESPONSES MODAL (chatlar sahifasida)
    // ============================================================

    async showCannedModal() {
        if (this.cannedResponses.length === 0) {
            try {
                const data = await API.get('/api/settings/canned-responses');
                this.cannedResponses = data?.responses || [];
            } catch (e) { /* ignore */ }
        }

        const overlay = document.getElementById('cannedModal');
        const list = document.getElementById('cannedModalList');
        if (!overlay || !list) return;

        list.innerHTML = this.cannedResponses.map(r => `
            <div class="canned-item" onclick="App.useCanned(${JSON.stringify(r.text).replace(/"/g, '&quot;')})">
                <div class="canned-title">${this.escapeHtml(r.title)}</div>
                <div class="canned-preview">${this.escapeHtml(r.text)}</div>
            </div>
        `).join('');

        overlay.classList.add('active');
    },

    // ============================================================
    // 2FA XAVFSIZLIK SOZLAMALARI
    // ============================================================

    temp2faSecret: null,

    async load2FAStatus() {
        if (!Auth.currentUser) return;
        const has2fa = Auth.currentUser.has_2fa;
        const badge = document.getElementById('2faBadge');
        const enableBtn = document.getElementById('enable2FABtn');
        const disableBtn = document.getElementById('disable2FABtn');

        if (badge) {
            badge.className = `badge ${has2fa ? 'primary' : 'secondary'}`;
            badge.textContent = `Status: ${has2fa ? 'Enabled' : 'Disabled'}`;
        }
        if (enableBtn) enableBtn.style.display = has2fa ? 'none' : 'inline-block';
        if (disableBtn) disableBtn.style.display = has2fa ? 'inline-block' : 'none';
        
        const setupContainer = document.getElementById('2faSetupContainer');
        if (setupContainer) setupContainer.style.display = 'none';
    },

    async start2FASetup() {
        try {
            const data = await API.get('/api/auth/2fa/generate');
            this.temp2faSecret = data.secret;
            
            const qrImage = document.getElementById('2faQrImage');
            const setupContainer = document.getElementById('2faSetupContainer');
            
            if (qrImage) qrImage.src = data.qr_code_base64;
            if (setupContainer) setupContainer.style.display = 'block';
        } catch (e) {
            Toast.show(e.message || "Xatolik yuz berdi", "error");
        }
    },

    async confirm2FASetup() {
        const input = document.getElementById('2faVerifyCode');
        if (!input || !input.value) return;

        try {
            await API.post('/api/auth/2fa/enable', {
                secret: this.temp2faSecret,
                code: input.value
            });
            Toast.show("2FA muvaffaqiyatli yoqildi!", "success");
            input.value = '';
            Auth.currentUser.has_2fa = true;
            this.load2FAStatus();
        } catch (e) {
            Toast.show(e.message || "Kod noto'g'ri", "error");
        }
    },

    async disable2FA() {
        const code = prompt("2FA ni o'chirish uchun joriy Authenticator kodini kiriting:");
        if (!code) return;

        try {
            await API.post('/api/auth/2fa/disable', { code: code });
            Toast.show("2FA o'chirildi", "success");
            Auth.currentUser.has_2fa = false;
            this.load2FAStatus();
        } catch (e) {
            Toast.show(e.message || "Kod noto'g'ri", "error");
        }
    },

    // ============================================================
    // ADMIN SOZLAMALARI (Rol Mapping & Operatorlar)
    // ============================================================

    async addOperator() {
        const usernameEl = document.getElementById('newOperatorUsername');
        const nameEl = document.getElementById('newOperatorName');
        if (!usernameEl || !nameEl) return;

        const username = usernameEl.value.trim();
        const fullName = nameEl.value.trim();

        if (!username) {
            Toast.show("Username kiritilishi shart", "error");
            return;
        }

        try {
            const res = await API.post('/api/auth/operators', {
                username: username,
                full_name: fullName,
                platform_role: "operator"
            });
            if (res) {
                Toast.show("Operator qo'shildi", "success");
                usernameEl.value = '';
                nameEl.value = '';
                await this.loadOperators();
            }
        } catch (e) {
            Toast.show(e.message || "Xatolik yuz berdi", "error");
        }
    },

    async addOperatorBotMapping(opId, selectElement) {
        const botId = parseInt(selectElement.value, 10);
        if (isNaN(botId)) return;

        try {
            const res = await API.post('/api/operator-bots', {
                operator_id: opId,
                bot_id: botId
            });
            if (res && res.success) {
                Toast.show("Bot biriktirildi", "success");
                await this.loadOperators();
            }
        } catch (e) {
            Toast.show(e.message || "Xatolik yuz berdi", "error");
            selectElement.value = ''; // reset on error
        }
    },

    async deleteOperatorBotMapping(operatorId, botId) {
        if (!(await ConfirmModal.show("Rostdan ham o'chirmoqchimisiz?"))) return;
        try {
            const res = await API.delete(`/api/operator-bots/${operatorId}/${botId}`);
            if (res && res.success) {
                Toast.show("O'chirildi", "success");
                await this.loadOperators();
            }
        } catch (e) {
            Toast.show(e.message || "Xatolik yuz berdi", "error");
        }
    },

    async loadOperators() {
        try {
            // Fetch operators
            const data = await API.get('/api/settings/operators');
            
            // Fetch mappings
            let mappings = [];
            try {
                const mappingData = await API.get('/api/operator-bots');
                if (mappingData && mappingData.mappings) {
                    mappings = mappingData.mappings;
                }
            } catch (err) {
                console.error("Mapping larni yuklashda xatolik", err);
            }
            
            if (data && data.operators) {
                const tbody = document.getElementById('operatorsList');
                if (tbody) {
                    tbody.innerHTML = data.operators.map(o => {
                        const opMappings = mappings.filter(m => m.operator_id === o.id);
                        
                        let botsHtml = '<div style="display: flex; flex-wrap: wrap; gap: 4px; align-items: center;">';
                        botsHtml += opMappings.map(m => `
                            <span class="badge primary" style="display: inline-flex; align-items: center; gap: 4px;">
                                ${this.escapeHtml(m.bot_name)}
                                <button onclick="App.deleteOperatorBotMapping(${o.id}, ${m.bot_id})" style="background: none; border: none; color: inherit; cursor: pointer; padding: 0 2px; font-size: 14px; display: flex; align-items: center; justify-content: center;">&times;</button>
                            </span>
                        `).join('');
                        
                        const botOptions = (this.bots || []).map(b => `<option value="${b.id}">${this.escapeHtml(b.name)}</option>`).join('');
                        
                        botsHtml += `
                            <select onchange="App.addOperatorBotMapping(${o.id}, this)" style="border: 1px solid var(--border); background: var(--bg-surface-solid); color: var(--text-primary); border-radius: 4px; padding: 2px 4px; font-size: 12px; outline: none; cursor: pointer;">
                                <option value="">+ Add Bot...</option>
                                ${botOptions}
                            </select>
                        </div>`;

                        return `
                            <tr>
                                <td>${this.escapeHtml(o.username)}</td>
                                <td>${this.escapeHtml(o.full_name)}</td>
                                <td>${this.escapeHtml(o.platform_role)}</td>
                                <td>${o.last_login || 'Hech qachon'}</td>
                                <td>${botsHtml}</td>
                            </tr>
                        `;
                    }).join('');
                }
            }
        } catch (e) {
            console.log("Operatorlarni yuklab bo'lmadi", e);
        }
    },

    hideCannedModal() {
        const overlay = document.getElementById('cannedModal');
        if (overlay) overlay.classList.remove('active');
    },

    useCanned(text) {
        const input = document.getElementById('messageInput');
        if (input) {
            input.value = text;
            input.focus();
        }
        this.hideCannedModal();
    },

    // ============================================================
    // UTILS
    // ============================================================

    escapeHtml(text) {
        if (!text) return '';
        const div = document.createElement('div');
        div.textContent = text;
        return div.innerHTML;
    },

    // ============================================================
    // THEME TOGGLE
    // ============================================================
    initTheme() {
        const theme = localStorage.getItem('theme') || 'light';
        this.updateThemeIcon(theme);
    },

    toggleTheme() {
        const current = document.documentElement.getAttribute('data-theme') || 'light';
        const next = current === 'dark' ? 'light' : 'dark';
        document.documentElement.setAttribute('data-theme', next);
        localStorage.setItem('theme', next);
        this.updateThemeIcon(next);
    },

    updateThemeIcon(theme) {
        document.querySelectorAll('#themeToggleBtn').forEach(btn => {
            if (theme === 'dark') {
                btn.innerHTML = `<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="12" cy="12" r="5"></circle><line x1="12" y1="1" x2="12" y2="3"></line><line x1="12" y1="21" x2="12" y2="23"></line><line x1="4.22" y1="4.22" x2="5.64" y2="5.64"></line><line x1="18.36" y1="18.36" x2="19.78" y2="19.78"></line><line x1="1" y1="12" x2="3" y2="12"></line><line x1="21" y1="12" x2="23" y2="12"></line><line x1="4.22" y1="19.78" x2="5.64" y2="18.36"></line><line x1="18.36" y1="5.64" x2="19.78" y2="4.22"></line></svg>`;
            } else {
                btn.innerHTML = `<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z"></path></svg>`;
            }
        });
    }
};

// Start theme UI init when App loads
document.addEventListener('DOMContentLoaded', () => {
    if (App.initTheme) App.initTheme();
});

// ==========================================
// Yordamchi Global Funksiyalar (Bot Ulash)
// ==========================================

window.openAddBotModal = function() {
    document.getElementById('addBotModal').style.display = 'flex';
};

window.closeAddBotModal = function() {
    document.getElementById('addBotModal').style.display = 'none';
};

window.submitNewBot = async function() {
    const name = document.getElementById('newBotName').value.trim();
    const token = document.getElementById('newBotToken').value.trim();
    const groupId = parseInt(document.getElementById('newBotGroupId').value.trim(), 10);

    if (!name || !token || isNaN(groupId)) {
        Toast.show("Barcha maydonlarni to'g'ri to'ldiring", "error");
        return;
    }

    try {
        const res = await API.post('/api/bots', {
            name: name,
            token: token,
            group_id: groupId
        });
        
        if (res && res.success) {
            Toast.show("Bot muvaffaqiyatli qo'shildi va ishga tushirildi!", "success");
            closeAddBotModal();
            
            // Qayta yuklash
            await App.loadBots();
            
            // Start the bot using the API
            await API.post(`/api/bots/${res.bot_id}/start`, {});
            
            // Maydonlarni tozalash
            document.getElementById('newBotName').value = '';
            document.getElementById('newBotToken').value = '';
            document.getElementById('newBotGroupId').value = '';
        } else {
            Toast.show("Bot qo'shishda xatolik", "error");
        }
    } catch(e) {
        Toast.show("Bot qo'shishda xatolik", "error");
    }
};

window.switchBot = function(botId) {
    if (!botId) return;
    App.currentBotId = parseInt(botId, 10);
    localStorage.setItem('selectedBotId', botId);
    // Reload components if we are on chats page
    if (window.location.pathname === '/chats' && typeof App.loadChats === 'function') {
        App.currentChatUserId = null;
        const windowEl = document.getElementById('chatWindow');
        const emptyEl = document.getElementById('noChat');
        if (windowEl) windowEl.style.display = 'none';
        if (emptyEl) emptyEl.style.display = 'flex';
        App.loadChats();
    }
    // Reload stats if we are on dashboard page
    if (window.location.pathname === '/dashboard' && typeof App.loadStats === 'function') {
        App.loadStats();
    }
    // Update all select elements on the page (in case there are multiple)
    document.querySelectorAll('#botSelect').forEach(el => {
        el.value = botId;
    });
};

// Custom Confirm Modal
const ConfirmModal = {
    show(message) {
        return new Promise((resolve) => {
            const overlay = document.createElement('div');
            overlay.className = 'modal-overlay';
            overlay.style.display = 'flex';
            
            const modal = document.createElement('div');
            modal.className = 'modal glass-panel';
            modal.style.maxWidth = '400px';
            modal.style.textAlign = 'center';
            modal.style.padding = '24px';
            
            const text = document.createElement('h3');
            text.style.marginBottom = '24px';
            text.style.fontSize = '18px';
            text.style.color = 'var(--text-primary)';
            text.style.fontWeight = '500';
            text.textContent = message;
            
            const btnContainer = document.createElement('div');
            btnContainer.style.display = 'flex';
            btnContainer.style.justifyContent = 'center';
            btnContainer.style.gap = '12px';
            
            const cancelBtn = document.createElement('button');
            cancelBtn.className = 'btn btn-secondary';
            cancelBtn.textContent = 'No';
            cancelBtn.onclick = () => {
                overlay.remove();
                resolve(false);
            };
            
            const confirmBtn = document.createElement('button');
            confirmBtn.className = 'btn btn-danger';
            confirmBtn.textContent = 'Yes, continue';
            confirmBtn.onclick = () => {
                overlay.remove();
                resolve(true);
            };
            
            btnContainer.appendChild(cancelBtn);
            btnContainer.appendChild(confirmBtn);
            
            modal.appendChild(text);
            modal.appendChild(btnContainer);
            overlay.appendChild(modal);
            
            document.body.appendChild(overlay);
        });
    }
};
