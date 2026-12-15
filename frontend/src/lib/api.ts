import { showToast } from '../components/Toast';

export const isLocalhost =
  window.location.hostname === 'localhost' || window.location.hostname === '127.0.0.1';

const baseUrl = isLocalhost ? 'http://localhost:8000' : '/api';

/** Login 2FA kodini talab qilganda tashlanadi. */
export class TwoFactorRequiredError extends Error {}

/**
 * API so'rovi. Cookie har doim yuboriladi; 401 da login sahifasiga yo'naltiradi,
 * 403 da ogohlantirish ko'rsatib null qaytaradi.
 */
async function request<T>(method: string, url: string, body?: unknown): Promise<T | null> {
  try {
    const response = await fetch(`${baseUrl}${url}`, {
      method,
      credentials: 'include',
      headers: { 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body),
    });

    const data = await response.json().catch(() => null);

    if (response.status === 401) {
      if (data?.require_2fa) throw new TwoFactorRequiredError(data.detail);
      if (window.location.pathname !== '/') window.location.href = '/';
      throw new Error(data?.detail || 'Not authenticated');
    }

    if (response.status === 403) {
      showToast("Sizda bu amalni bajarish huquqi yo'q", 'error');
      return null;
    }

    if (!response.ok) throw new Error(data?.detail || `Xatolik: ${response.status}`);

    return data;
  } catch (error) {
    if (!(error instanceof TypeError)) console.error('API error:', error);
    throw error;
  }
}

export const api = {
  get: <T>(url: string) => request<T>('GET', url),
  post: <T>(url: string, body?: unknown) => request<T>('POST', url, body),
  put: <T>(url: string, body?: unknown) => request<T>('PUT', url, body),
  delete: <T>(url: string) => request<T>('DELETE', url),
};

/** Xatolik matni; bo'sh bo'lsa `fallback`. */
export function errorMessage(error: unknown, fallback: string): string {
  return (error instanceof Error && error.message) || fallback;
}
