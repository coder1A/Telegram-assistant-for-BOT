import type { Chat } from '../lib/types';

export type ChatFilter = 'all' | 'active' | 'closed';

interface Props {
  chats: Chat[] | null;
  filter: ChatFilter;
  query: string;
  selectedUserId: number | null;
  onSelect: (chat: Chat) => void;
}

const formatTime = (timestamp: string) =>
  new Date(timestamp + 'Z').toLocaleTimeString('uz', { hour: '2-digit', minute: '2-digit' });

export function ChatList({ chats, filter, query, selectedUserId, onSelect }: Props) {
  if (chats === null) {
    return (
      <div className="empty-state" style={{ padding: '40px 16px' }}>
        <div className="skeleton" style={{ height: 60, marginBottom: 8 }} />
        <div className="skeleton" style={{ height: 60, marginBottom: 8 }} />
        <div className="skeleton" style={{ height: 60 }} />
      </div>
    );
  }

  const filtered =
    filter === 'all' ? chats : chats.filter((chat) => (chat.state === 'connected') === (filter === 'active'));

  if (filtered.length === 0) {
    return (
      <div style={{ padding: '40px 16px', textAlign: 'center', color: 'var(--text-muted)' }}>
        <div style={{ fontSize: 40, marginBottom: 12 }}>💬</div>
        <p>Chatlar yo'q</p>
      </div>
    );
  }

  return filtered.map((chat) => {
    const name = chat.full_name || chat.username || `ID: ${chat.user_id}`;
    const initial = (chat.full_name || chat.username || '?').charAt(0).toUpperCase();
    const preview =
      chat.last_message_type !== 'text' ? `📎 ${chat.last_message_type}` : chat.last_message || '';

    return (
      <div
        key={chat.user_id}
        className={`chat-item${chat.user_id === selectedUserId ? ' active' : ''}`}
        onClick={() => onSelect(chat)}
        style={{ display: name.toLowerCase().includes(query) ? undefined : 'none' }}
      >
        <div className="avatar avatar-sm">{initial}</div>
        <div className="chat-item-content">
          <div className="chat-item-top">
            <span className="chat-item-name">{name}</span>
            <span className="chat-item-time">
              {chat.last_message_time ? formatTime(chat.last_message_time) : ''}
            </span>
          </div>
          <div className="chat-item-bottom">
            <span className="chat-item-msg">{preview}</span>
            {chat.unread_count > 0 && <div className="chat-badge">{chat.unread_count}</div>}
          </div>
        </div>
      </div>
    );
  });
}
