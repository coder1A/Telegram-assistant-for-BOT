/**
 * Lokal Autentifikatsiya logikasi.
 */

const Auth = {
    currentUser: null,

    /** Joriy foydalanuvchini tekshirish */
    async checkAuth() {
        try {
            const data = await API.get('/api/auth/me');
            if (data) {
                this.currentUser = data;
                return data;
            }
        } catch (e) {
            console.log('Not authenticated');
        }
        return null;
    },

    /** Login formani yuborish */
    async login(username, password, totp_code) {
        try {
            const data = await API.post('/api/auth/login', { username, password, totp_code });
            if (data && data.access_token) {
                return true;
            }
        } catch (e) {
            let errorMsg = e.message;
            try {
                const parsed = JSON.parse(e.message);
                if (parsed.require_2fa) {
                    return 'REQUIRE_2FA';
                }
                errorMsg = parsed.detail || errorMsg;
            } catch (err) {
                // Not JSON, keep original message
            }
            throw new Error(errorMsg);
        }
        return false;
    },

    /** Login sahifasiga yo'naltirish */
    async redirectToLogin() {
        window.location.href = '/';
    },

    /** Logout */
    async logout() {
        try {
            await API.get('/api/auth/logout');
        } catch (e) {
            // Ignore error
        }
        window.location.href = '/';
    },

    /** Admin mi? */
    isAdmin() {
        return this.currentUser && this.currentUser.is_admin;
    },

    /** Sahifani himoyalash — auth tekshirish */
    async protectPage() {
        const user = await this.checkAuth();
        if (!user) {
            window.location.href = '/';
            return null;
        }
        this.updateUI();
        return user;
    },

    /** UI da foydalanuvchi ma'lumotlarini ko'rsatish */
    updateUI() {
        if (!this.currentUser) return;

        const nameEl = document.querySelector('.user-name');
        const roleEl = document.querySelector('.user-role');
        const avatarEl = document.querySelector('.user-avatar');

        if (nameEl) nameEl.textContent = this.currentUser.full_name || this.currentUser.username;
        if (roleEl) roleEl.textContent = this.currentUser.is_admin ? 'Admin' : 'Operator';
        if (avatarEl) {
            const name = this.currentUser.full_name || this.currentUser.username;
            avatarEl.textContent = name.charAt(0).toUpperCase();
        }

        // Admin-only elementlarni ko'rsatish/yashirish
        document.querySelectorAll('[data-admin-only]').forEach(el => {
            el.style.display = this.isAdmin() ? '' : 'none';
        });
    },
};
