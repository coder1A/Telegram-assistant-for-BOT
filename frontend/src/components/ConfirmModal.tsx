import { useSyncExternalStore } from 'react';
import { createPortal } from 'react-dom';

interface ConfirmRequest {
  message: string;
  resolve: (confirmed: boolean) => void;
}

let current: ConfirmRequest | null = null;
const listeners = new Set<() => void>();

function update(next: ConfirmRequest | null) {
  current = next;
  listeners.forEach((listener) => listener());
}

function subscribe(listener: () => void) {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

/** Tasdiqlash oynasi: "Yes" bosilsa true, "No" bosilsa false. */
export function confirmAction(message: string): Promise<boolean> {
  return new Promise((resolve) => update({ message, resolve }));
}

export function ConfirmHost() {
  const request = useSyncExternalStore(subscribe, () => current);
  if (!request) return null;

  const answer = (confirmed: boolean) => {
    update(null);
    request.resolve(confirmed);
  };

  return createPortal(
    <div className="modal-overlay" style={{ display: 'flex' }}>
      <div className="modal glass-panel" style={{ maxWidth: 400, textAlign: 'center', padding: 24 }}>
        <h3 style={{ marginBottom: 24, fontSize: 18, color: 'var(--text-primary)', fontWeight: 500 }}>
          {request.message}
        </h3>
        <div style={{ display: 'flex', justifyContent: 'center', gap: 12 }}>
          <button className="btn btn-secondary" onClick={() => answer(false)}>No</button>
          <button className="btn btn-danger" onClick={() => answer(true)}>Yes, continue</button>
        </div>
      </div>
    </div>,
    document.body,
  );
}
