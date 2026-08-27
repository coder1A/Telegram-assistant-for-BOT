/**
 * API bilan ishlash moduli.
 * Barcha fetch chaqiruvlari credentials: 'include' bilan yuboriladi.
 * 401 da login sahifasiga yo'naltiriladi.
 */

const API = {
    baseUrl: window.location.hostname === 'localhost' || window.location.hostname === '127.0.0.1' ? 'http://localhost:8000' : '/api',

    async request(url, options = {}) {
        const config = {
            credentials: 'include',
            headers: {
                'Content-Type': 'application/json',
                ...options.headers,
            },
            ...options,
        };

        if (config.body && typeof config.body === 'object') {
            config.body = JSON.stringify(config.body);
        }

        try {
            const response = await fetch(`${this.baseUrl}${url}`, config);

            const data = await response.json().catch(() => null);

            if (response.status === 401) {
                if (data && data.require_2fa) {
                    throw new Error(JSON.stringify(data));
                }
                if (window.location.pathname !== '/') {
                    Auth.redirectToLogin();
                }
                throw new Error((data && data.detail) || "Not authenticated");
            }

            if (response.status === 403) {
                Toast.show('Sizda bu amalni bajarish huquqi yo\'q', 'error');
                return null;
            }

            if (!response.ok) {
                throw new Error(data?.detail || `Xatolik: ${response.status}`);
            }

            return data;
        } catch (error) {
            if (error.name !== 'TypeError') {
                console.error('API error:', error);
            }
            throw error;
        }
    },

    get(url) {
        return this.request(url, { method: 'GET' });
    },

    post(url, body) {
        return this.request(url, { method: 'POST', body });
    },

    put(url, body) {
        return this.request(url, { method: 'PUT', body });
    },

    delete(url) {
        return this.request(url, { method: 'DELETE' });
    },
};
