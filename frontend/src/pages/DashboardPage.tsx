import { useState } from 'react';
import { AppShell } from '../components/AppShell';
import { BotSelect } from '../components/BotSelect';
import {
  ActivityIcon, AlertIcon, CheckCircleIcon, ClockIcon, MessageIcon, UserPlusIcon, UsersIcon,
} from '../components/icons';
import { showToast } from '../components/Toast';
import { api } from '../lib/api';
import { useProtectedPage } from '../lib/auth';
import type { Stats } from '../lib/types';
import { useBots } from '../lib/useBots';

const PRIMARY = { color: 'var(--primary)', background: 'var(--primary-light)' };
const SUCCESS = { color: 'var(--success)', background: 'var(--success-bg)' };
const DANGER = { color: 'var(--danger)', background: 'var(--danger-bg)' };
const INDIGO = { color: '#6366f1', background: 'rgba(99,102,241,0.1)' };

const CARDS = [
  { id: 'totalUsers', label: 'Total Users', field: 'total_users', Icon: UsersIcon, colors: PRIMARY },
  { id: 'todayNewUsers', label: 'New Today', field: 'today_new_users', Icon: UserPlusIcon, colors: SUCCESS },
  { id: 'totalMessages', label: 'Total Messages', field: 'total_messages', Icon: MessageIcon, colors: INDIGO },
  { id: 'todayMessages', label: 'Messages Today', field: 'today_messages', Icon: ActivityIcon, colors: INDIGO },
  { id: 'unansweredChats', label: 'Unanswered', field: 'unanswered_chats', Icon: AlertIcon, colors: DANGER },
  { id: 'activeChats', label: 'Active Chats', field: 'active_chats', Icon: CheckCircleIcon, colors: SUCCESS },
] as const;

export function DashboardPage() {
  const { bots, currentBotId, currentBotIdRef, loadBots, switchBot } = useBots();
  const [stats, setStats] = useState<Stats | null>(null);

  const loadStats = async () => {
    try {
      const data = await api.get<Stats>(`/api/stats?bot_id=${currentBotIdRef.current}`);
      if (data) setStats(data);
    } catch {
      showToast('Failed to load statistics', 'error');
    }
  };

  const user = useProtectedPage('Support Platform — Dashboard', async () => {
    await loadBots();
    await loadStats();
  });

  return (
    <AppShell user={user}>
      <div className="page-content">
        <header style={{ marginBottom: 32, display: 'flex', justifyContent: 'space-between', alignItems: 'flex-end' }}>
          <div>
            <p className="text-muted" style={{ marginBottom: 4 }}>Good afternoon</p>
            <h1 style={{ marginBottom: 0 }}>Overview Dashboard</h1>
          </div>

          <BotSelect
            bots={bots}
            value={currentBotId}
            onChange={(botId) => {
              switchBot(botId);
              loadStats();
            }}
            style={{ width: 'auto', minWidth: 160 }}
          />
        </header>

        <div className="stats-grid">
          {CARDS.map(({ id, label, field, Icon, colors }) => (
            <div key={id} className="stat-card glass-panel">
              <div className="stat-card-header">
                <div className="stat-label">{label}</div>
                <div className="stat-icon" style={colors}>
                  <Icon />
                </div>
              </div>
              <div className="stat-value" id={id}>{stats ? (stats[field] ?? 0) : '—'}</div>
            </div>
          ))}
        </div>

        <h2 style={{ marginTop: 48 }}>Recent Activity</h2>
        <div className="glass-panel" style={{ padding: 24 }}>
          <div className="empty-state" style={{ padding: '40px 0' }}>
            <div className="empty-icon">
              <ClockIcon size={24} />
            </div>
            <h3>Activity Feed Ready</h3>
            <p>Real-time updates will appear here when connected to the backend.</p>
          </div>
        </div>
      </div>
    </AppShell>
  );
}
