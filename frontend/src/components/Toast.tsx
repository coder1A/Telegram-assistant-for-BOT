import { useSyncExternalStore } from 'react';
import { createPortal } from 'react-dom';

type ToastType = 'info' | 'success' | 'error';

interface ToastItem {
  id: number;
  message: string;
  type: ToastType;
  leaving: boolean;
}

const DURATION = 4000;
const LEAVE_DURATION = 300;

let nextId = 1;
let toasts: ToastItem[] = [];
const listeners = new Set<() => void>();

function update(next: ToastItem[]) {
  toasts = next;
  listeners.forEach((listener) => listener());
}

function subscribe(listener: () => void) {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

/** Bildirishnoma ko'rsatish (istalgan joydan chaqirish mumkin). */
export function showToast(message: string, type: ToastType = 'info') {
  const id = nextId++;
  update([...toasts, { id, message, type, leaving: false }]);

  setTimeout(() => {
    update(toasts.map((toast) => (toast.id === id ? { ...toast, leaving: true } : toast)));
    setTimeout(() => update(toasts.filter((toast) => toast.id !== id)), LEAVE_DURATION);
  }, DURATION);
}

export function ToastHost() {
  const items = useSyncExternalStore(subscribe, () => toasts);

  return createPortal(
    <div className="toast-container">
      {items.map((toast) => (
        <div
          key={toast.id}
          className={`toast ${toast.type}`}
          style={toast.leaving ? { opacity: 0, transform: 'translateX(40px)' } : undefined}
        >
          {toast.message}
        </div>
      ))}
    </div>,
    document.body,
  );
}
