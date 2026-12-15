import { useState, type ReactNode } from 'react';
import { NavLink } from 'react-router-dom';
import { logout } from '../lib/auth';
import type { CurrentUser } from '../lib/types';
import { DashboardIcon, LogoIcon, LogoutIcon, MessageIcon, MoonIcon, SettingsIcon, SunIcon } from './icons';

const NAV_ITEMS = [
  { to: '/dashboard', label: 'Dashboard', Icon: DashboardIcon },
  { to: '/chats', label: 'Inbox', Icon: MessageIcon },
  { to: '/settings', label: 'Settings', Icon: SettingsIcon },
];

function NavItems({ className, iconSize }: { className: string; iconSize: number }) {
  return NAV_ITEMS.map(({ to, label, Icon }) => (
    <NavLink key={to} to={to} className={({ isActive }) => (isActive ? `${className} active` : className)}>
      <Icon size={iconSize} />
      {label}
    </NavLink>
  ));
}

function ThemeToggle() {
  const [theme, setTheme] = useState(() => localStorage.getItem('theme') || 'light');

  const toggle = () => {
    const next = theme === 'dark' ? 'light' : 'dark';
    document.documentElement.setAttribute('data-theme', next);
    localStorage.setItem('theme', next);
    setTheme(next);
  };

  return (
    <button className="btn-icon" onClick={toggle} title="Toggle Theme" id="themeToggleBtn">
      {theme === 'dark' ? <SunIcon size={16} /> : <MoonIcon size={16} />}
    </button>
  );
}

/** Umumiy karkas: yon panel, asosiy maydon va mobil pastki menyu. */
export function AppShell({ user, children }: { user: CurrentUser | null; children: ReactNode }) {
  return (
    <div className="app-container">
      <aside className="sidebar">
        <div className="sidebar-header">
          <div className="logo">
            <LogoIcon strokeWidth={2.5} />
          </div>
          <span>SupportHQ</span>
        </div>

        <nav className="sidebar-nav">
          <NavItems className="nav-item" iconSize={18} />
        </nav>

        <div className="sidebar-footer">
          <div className="avatar avatar-sm">?</div>
          <div style={{ flex: 1, minWidth: 0 }}>
            <div
              className="user-name"
              style={{ fontSize: 13, fontWeight: 600, whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis' }}
            >
              {user ? user.full_name || user.username : 'Loading...'}
            </div>
            <div className="user-role" style={{ fontSize: 11, color: 'var(--text-tertiary)' }}>
              {user && (user.is_admin ? 'Admin' : 'Operator')}
            </div>
          </div>
          <ThemeToggle />
          <button className="btn-icon" onClick={logout} title="Logout">
            <LogoutIcon size={16} />
          </button>
        </div>
      </aside>

      <main className="main-workspace">{children}</main>

      <nav className="mobile-nav">
        <NavItems className="mobile-nav-item" iconSize={24} />
      </nav>
    </div>
  );
}
