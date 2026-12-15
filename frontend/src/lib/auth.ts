import { useEffect, useState } from 'react';
import { api, TwoFactorRequiredError } from './api';
import type { CurrentUser } from './types';

/** Joriy foydalanuvchi; tizimga kirilmagan bo'lsa null. */
export async function checkAuth(): Promise<CurrentUser | null> {
  try {
    return await api.get<CurrentUser>('/api/auth/me');
  } catch {
    console.log('Not authenticated');
    return null;
  }
}

export async function login(
  username: string,
  password: string,
  totpCode: string,
): Promise<'ok' | 'require_2fa' | 'failed'> {
  try {
    const data = await api.post<{ access_token: string }>('/api/auth/login', {
      username,
      password,
      totp_code: totpCode,
    });
    return data?.access_token ? 'ok' : 'failed';
  } catch (error) {
    if (error instanceof TwoFactorRequiredError) return 'require_2fa';
    throw error;
  }
}

export async function logout() {
  try {
    await api.get('/api/auth/logout');
  } catch {
    // Server javob bermasa ham login sahifasiga o'tamiz
  }
  window.location.href = '/';
}

/**
 * Himoyalangan sahifa: sarlavhani qo'yadi, foydalanuvchini tekshiradi (kirmagan bo'lsa login'ga
 * yo'naltiradi), keyin sahifa ma'lumotlarini `load` orqali yuklaydi.
 *
 * `load` ga beriladigan `isActive` sahifadan chiqilgach false qaytaradi.
 */
export function useProtectedPage(
  title: string,
  load: (user: CurrentUser, isActive: () => boolean) => Promise<void>,
): CurrentUser | null {
  const [user, setUser] = useState<CurrentUser | null>(null);

  useEffect(() => {
    document.title = title;
    let active = true;

    (async () => {
      const currentUser = await checkAuth();
      if (!active) return;
      if (!currentUser) {
        window.location.href = '/';
        return;
      }
      setUser(currentUser);
      await load(currentUser, () => active);
    })();

    return () => {
      active = false;
    };
    // Sahifa ochilganda faqat bir marta yuklanadi
  }, []);

  return user;
}
