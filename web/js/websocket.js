/**
 * WebSocket client — real-time xabarlar.
 * Auto-reconnect bilan.
 */

const WS = {
    socket: null,
    reconnectTimer: null,
    reconnectDelay: 2000,
    maxReconnectDelay: 30000,
    listeners: [],

    /** WebSocket ga ulanish */
    connect() {
        const isProd = window.location.hostname !== 'localhost' && window.location.hostname !== '127.0.0.1';
        const protocol = isProd ? 'wss:' : 'ws:';
        const host = isProd ? window.location.host : 'localhost:8000';
        const url = `${protocol}//${host}/ws`;

        try {
            this.socket = new WebSocket(url);

            this.socket.onopen = () => {
                console.log('WebSocket connected');
                this.reconnectDelay = 2000;
            };

            this.socket.onmessage = (event) => {
                try {
                    const data = JSON.parse(event.data);
                    this.handleMessage(data);
                } catch (e) {
                    console.error('WS parse error:', e);
                }
            };

            this.socket.onclose = (event) => {
                console.log('WebSocket disconnected:', event.code);
                this.scheduleReconnect();
            };

            this.socket.onerror = (error) => {
                console.error('WebSocket error:', error);
            };
        } catch (e) {
            console.error('WebSocket connect failed:', e);
            this.scheduleReconnect();
        }
    },

    /** Qayta ulanishni rejalashtirish */
    scheduleReconnect() {
        if (this.reconnectTimer) return;

        this.reconnectTimer = setTimeout(() => {
            this.reconnectTimer = null;
            console.log('WebSocket reconnecting...');
            this.connect();
            this.reconnectDelay = Math.min(
                this.reconnectDelay * 1.5,
                this.maxReconnectDelay
            );
        }, this.reconnectDelay);
    },

    /** Xabarni qayta ishlash */
    handleMessage(data) {
        this.listeners.forEach(listener => {
            try {
                listener(data);
            } catch (e) {
                console.error('WS listener error:', e);
            }
        });
    },

    /** Listener qo'shish */
    onMessage(callback) {
        this.listeners.push(callback);
    },

    /** Uzish */
    disconnect() {
        if (this.reconnectTimer) {
            clearTimeout(this.reconnectTimer);
            this.reconnectTimer = null;
        }
        if (this.socket) {
            this.socket.close();
            this.socket = null;
        }
    },
};


/**
 * Toast notifications
 */
const Toast = {
    container: null,

    init() {
        this.container = document.createElement('div');
        this.container.className = 'toast-container';
        document.body.appendChild(this.container);
    },

    show(message, type = 'info', duration = 4000) {
        if (!this.container) this.init();

        const toast = document.createElement('div');
        toast.className = `toast ${type}`;
        toast.textContent = message;
        this.container.appendChild(toast);

        setTimeout(() => {
            toast.style.opacity = '0';
            toast.style.transform = 'translateX(40px)';
            setTimeout(() => toast.remove(), 300);
        }, duration);
    },
};
