import { useEffect, useLayoutEffect, useRef, useState } from 'react';
import { AppShell } from '../components/AppShell';
import { BotSelect } from '../components/BotSelect';
import { CannedModal } from '../components/CannedModal';
import { ChatList, type ChatFilter } from '../components/ChatList';
import { confirmAction } from '../components/ConfirmModal';
import { BackIcon, BoltIcon, MessageIcon, SendIcon } from '../components/icons';
import { MessageView } from '../components/MessageView';
import { showToast } from '../components/Toast';
import { api, errorMessage } from '../lib/api';
import { useProtectedPage } from '../lib/auth';
import { playNotificationSound } from '../lib/sound';
import type { CannedResponse, Chat, ChatMessage, WsEvent } from '../lib/types';
import { useBots } from '../lib/useBots';
import { connectWebSocket } from '../lib/websocket';

const FILTERS: { value: ChatFilter; label: string }[] = [
  { value: 'all', label: 'All' },
  { value: 'active', label: 'Active' },
  { value: 'closed', label: 'Closed' },
];

/** Ochilgan chat sarlavhasi va o'ng paneldagi mijoz ma'lumotlari. */
interface Contact {
  name: string;
  initial: string;
  username: string;
  id: string;
  status: string;
}

const EMPTY_CONTACT: Contact = {
  name: 'Select a chat', initial: '?', username: '@username', id: '12345', status: '',
};

/** Hozirgi vaqt server formatida (UTC, 'Z' siz). */
const nowUtc = () => new Date().toISOString().replace('Z', '');

export function ChatsPage() {
  const { bots, currentBotId, currentBotIdRef, loadBots, switchBot } = useBots();

  const [chats, setChats] = useState<Chat[] | null>(null);
  const [messages, setMessages] = useState<ChatMessage[] | null>(null);
  const [selectedUserId, setSelectedUserId] = useState<number | null>(null);
  const [contact, setContact] = useState(EMPTY_CONTACT);
  const [canResolve, setCanResolve] = useState(true);

  // Panellar ko'rinishi; `windowOpen` mobil ekranda chat oynasini suradi
  const [windowVisible, setWindowVisible] = useState(false);
  const [windowOpen, setWindowOpen] = useState(false);
  const [contextVisible, setContextVisible] = useState(false);

  // Ro'yxat har yangilanganda filtr va qidiruv natijasi "hammasi" ga qaytadi,
  // tanlangan tugma va qidiruv matni esa joyida qoladi.
  const [activeFilterButton, setActiveFilterButton] = useState<ChatFilter>('all');
  const [listFilter, setListFilter] = useState<ChatFilter>('all');
  const [listQuery, setListQuery] = useState('');

  const [cannedResponses, setCannedResponses] = useState<CannedResponse[]>([]);
  const [cannedOpen, setCannedOpen] = useState(false);
  const [sending, setSending] = useState(false);

  const selectedUserIdRef = useRef<number | null>(null);
  const messagesEnd = useRef<HTMLDivElement>(null);
  const messageInput = useRef<HTMLTextAreaElement>(null);
  const disconnect = useRef<(() => void) | null>(null);

  const refreshList = (filter: ChatFilter = 'all') => {
    setListFilter(filter);
    setListQuery('');
  };

  const selectUser = (userId: number | null) => {
    selectedUserIdRef.current = userId;
    setSelectedUserId(userId);
  };

  const loadChats = async () => {
    try {
      const data = await api.get<{ chats: Chat[] }>(`/api/chats?bot_id=${currentBotIdRef.current}`);
      if (!data) return;

      const list = data.chats || [];
      setChats(list);
      refreshList();
      if (selectedUserIdRef.current) {
        const current = list.find((chat) => chat.user_id === selectedUserIdRef.current);
        setCanResolve(current?.state === 'connected');
      }
    } catch {
      showToast('Failed to load chats', 'error');
    }
  };

  const loadMessages = async (userId: number) => {
    try {
      const data = await api.get<{ messages: ChatMessage[] }>(
        `/api/chats/${userId}/messages?bot_id=${currentBotIdRef.current}`,
      );
      if (data) setMessages(data.messages || []);
    } catch {
      showToast('Failed to load messages', 'error');
    }
  };

  const handleWsEvent = (event: WsEvent) => {
    if (!event) return;
    // Boshqa botga tegishli xabarlar e'tiborga olinmaydi
    if (event.bot_id && event.bot_id !== currentBotIdRef.current) return;

    if (event.type === 'new_message') {
      const { id, user_id, direction, content_type, content } = event.data;
      if (user_id === selectedUserIdRef.current) {
        setMessages((previous) => {
          const list = previous ?? [];
          return list.some((message) => message.id === id)
            ? list
            : [...list, { id, direction, content_type, content, created_at: nowUtc() }];
        });
      }
      loadChats();
      if (direction === 'incoming') playNotificationSound();
    } else if (event.type === 'chat_update') {
      loadChats();
    }
  };

  const user = useProtectedPage('Support Platform — Chatlar', async (_user, isActive) => {
    await loadBots();
    await loadChats();
    if (isActive()) disconnect.current = connectWebSocket(handleWsEvent);
  });

  useEffect(() => () => disconnect.current?.(), []);

  // Yangi xabarlar chizilgach pastga tushirish
  useLayoutEffect(() => {
    const container = messagesEnd.current;
    if (container && messages?.length) container.scrollTop = container.scrollHeight;
  }, [messages]);

  const selectChat = (chat: Chat) => {
    selectUser(chat.user_id);
    refreshList();
    setWindowVisible(true);
    setWindowOpen(true);
    setContextVisible(true);

    const name = chat.full_name || chat.username || `ID: ${chat.user_id}`;
    setContact({
      name,
      initial: name.charAt(0).toUpperCase(),
      username: chat.username ? `@${chat.username}` : '-',
      id: String(chat.user_id),
      status: chat.state === 'connected' ? '🟢 Active' : '⚪ Inactive',
    });
    setCanResolve(chat.state === 'connected');

    loadMessages(chat.user_id);
  };

  /** Mobil ekranda ro'yxatga qaytish. */
  const closeChatWindow = () => {
    setWindowOpen(false);
    selectUser(null);
    refreshList();
  };

  const changeBot = (botId: number) => {
    switchBot(botId);
    selectUser(null);
    setWindowVisible(false);
    loadChats();
  };

  const sendMessage = async () => {
    const input = messageInput.current!;
    const text = input.value.trim();
    const userId = selectedUserIdRef.current;
    if (!text || !userId) return;

    setSending(true);
    try {
      await api.post(`/api/chats/${userId}/messages?bot_id=${currentBotIdRef.current}`, { text });
      input.value = '';
      setMessages((previous) => [
        ...(previous ?? []),
        { direction: 'outgoing', content_type: 'text', content: text, created_at: nowUtc() },
      ]);
    } catch (error) {
      showToast(errorMessage(error, 'Failed to send message'), 'error');
    }
    setSending(false);
    input.focus();
  };

  const resolveChat = async () => {
    const userId = selectedUserIdRef.current;
    if (!userId) return;
    if (!(await confirmAction('Murojaatni yopishni xohlaysizmi?'))) return;

    try {
      await api.post(`/api/chats/${userId}/close?bot_id=${currentBotIdRef.current}`);
      showToast('Conversation resolved', 'success');
      await loadChats();
    } catch {
      showToast('An error occurred', 'error');
    }
  };

  const openCannedModal = async () => {
    if (cannedResponses.length === 0) {
      try {
        const data = await api.get<{ responses: CannedResponse[] }>('/api/settings/canned-responses');
        setCannedResponses(data?.responses || []);
      } catch {
        // Ro'yxat yuklanmasa oyna bo'sh ochiladi
      }
    }
    setCannedOpen(true);
  };

  const applyCannedResponse = (text: string) => {
    messageInput.current!.value = text;
    messageInput.current!.focus();
    setCannedOpen(false);
  };

  return (
    <>
      <AppShell user={user}>
        <div className="chat-layout">
          {/* Chap panel: chatlar ro'yxati */}
          <div className="chat-list-panel">
            <div className="chat-list-header">
              <div
                style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 16 }}
              >
                <h1 style={{ margin: 0, fontSize: 20 }}>Inbox</h1>
                <BotSelect
                  bots={bots}
                  value={currentBotId}
                  onChange={changeBot}
                  style={{ width: 'auto', padding: '4px 8px', fontSize: 13 }}
                />
              </div>

              <div className="input-group" style={{ marginBottom: 0 }}>
                <input
                  type="text"
                  id="searchInput"
                  className="input"
                  placeholder="Search conversations..."
                  onChange={(event) => setListQuery(event.target.value.toLowerCase())}
                />
              </div>
            </div>

            <div className="chat-list-filters">
              {FILTERS.map(({ value, label }) => (
                <button
                  key={value}
                  className={`filter-btn${activeFilterButton === value ? ' active' : ''}`}
                  onClick={() => {
                    setActiveFilterButton(value);
                    refreshList(value);
                  }}
                >
                  {label}
                </button>
              ))}
            </div>

            <div className="chat-list" id="chatList">
              <ChatList
                chats={chats}
                filter={listFilter}
                query={listQuery}
                selectedUserId={selectedUserId}
                onSelect={selectChat}
              />
            </div>
          </div>

          {/* Markaz: chat oynasi */}
          <div
            className={`chat-window${windowOpen ? ' open' : ''}`}
            id="chatWindow"
            style={{ display: windowVisible ? 'flex' : 'none' }}
          >
            <div className="chat-header">
              <div className="chat-header-info">
                <button className="btn-icon btn-back-mobile" onClick={closeChatWindow}>
                  <BackIcon size={24} />
                </button>
                <div className="avatar" id="chatHeaderAvatar">{contact.initial}</div>
                <div>
                  <div className="chat-header-name" id="chatHeaderName">{contact.name}</div>
                  <div className="chat-header-status" id="chatHeaderStatus">{contact.status}</div>
                </div>
              </div>
              <div style={{ display: 'flex', gap: 8 }}>
                <button
                  className="btn btn-secondary"
                  id="resolveBtn"
                  onClick={resolveChat}
                  style={{ display: canResolve ? undefined : 'none' }}
                >
                  Resolve
                </button>
              </div>
            </div>

            <div className="chat-messages" id="chatMessages" ref={messagesEnd}>
              {messages?.length === 0 && (
                <div style={{ textAlign: 'center', color: 'var(--text-muted)', padding: 40 }}>Xabarlar yo'q</div>
              )}
              {messages?.map((message, index) => (
                <MessageView key={index} message={message} botId={currentBotId} />
              ))}
            </div>

            <div className="chat-composer">
              <button className="btn-icon" onClick={openCannedModal} title="Canned Responses">
                <BoltIcon />
              </button>
              <textarea
                className="composer-input"
                id="messageInput"
                placeholder="Write a message..."
                rows={1}
                ref={messageInput}
                onKeyDown={(event) => {
                  if (event.key === 'Enter' && !event.shiftKey) {
                    event.preventDefault();
                    sendMessage();
                  }
                }}
              />
              <button className="btn-send" id="sendBtn" onClick={sendMessage} disabled={sending}>
                <SendIcon style={{ marginRight: -2 }} />
              </button>
            </div>
          </div>

          {/* O'ng panel: mijoz ma'lumotlari */}
          <div className="context-panel" id="contextPanel" style={{ display: contextVisible ? 'flex' : 'none' }}>
            <div className="context-header">
              <div className="avatar avatar-lg" id="contextAvatar" style={{ margin: '0 auto 16px' }}>
                {contact.initial}
              </div>
              <div className="context-name" id="contextName">{contact.name}</div>
              <div className="context-username" id="contextUsername">{contact.username}</div>
            </div>

            <div className="context-section">
              <h3>Details</h3>
              <div style={{ fontSize: 14, marginBottom: 8 }}>
                <span className="text-muted">ID:</span> <span id="contextId">{contact.id}</span>
              </div>
              <div style={{ fontSize: 14, marginBottom: 8 }}>
                <span className="text-muted">Status:</span> <span className="badge badge-primary">Active</span>
              </div>
            </div>
          </div>

          {/* Chat tanlanmagan holat */}
          <div
            className="empty-state"
            id="noChat"
            style={{ flex: 1, background: 'var(--bg-app)', display: windowVisible ? 'none' : undefined }}
          >
            <div className="empty-icon">
              <MessageIcon size={32} />
            </div>
            <h3>Your Inbox</h3>
            <p>Select a conversation from the list to start messaging.</p>
          </div>
        </div>
      </AppShell>

      <CannedModal
        open={cannedOpen}
        responses={cannedResponses}
        onClose={() => setCannedOpen(false)}
        onSelect={applyCannedResponse}
      />
    </>
  );
}
