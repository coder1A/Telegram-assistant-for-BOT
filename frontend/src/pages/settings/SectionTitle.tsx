import type { ReactNode } from 'react';

export function SectionTitle({ icon, children }: { icon: ReactNode; children: ReactNode }) {
  return (
    <h3 style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
      {icon}
      {children}
    </h3>
  );
}

export function FormTitle({ children }: { children: ReactNode }) {
  return <h4 style={{ marginBottom: 16, fontSize: 14, color: 'var(--text-primary)' }}>{children}</h4>;
}

export function DeleteButton({ onClick }: { onClick: () => void }) {
  return (
    <button className="btn btn-danger" style={{ padding: '6px 12px', fontSize: 13 }} onClick={onClick}>
      O'chirish
    </button>
  );
}
