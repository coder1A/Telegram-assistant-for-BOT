export interface CurrentUser {
  id: number;
  username: string;
  full_name: string | null;
  platform_role: string;
  is_admin: boolean;
  has_2fa: boolean;
  accessible_bot_ids: number[];
}

export interface Bot {
  id: number;
  name: string;
}

export interface Chat {
  user_id: number;
  username: string | null;
  full_name: string | null;
  is_active: number;
  state: string;
  last_message: string | null;
  last_message_type: string | null;
  last_message_time: string | null;
  unread_count: number;
}

export interface ChatMessage {
  /** Hozirgina yuborilgan (serverdan hali qaytmagan) xabarda bo'lmaydi. */
  id?: number;
  direction: 'incoming' | 'outgoing';
  content_type: string;
  content: string;
  caption?: string;
  created_at: string;
}

export interface Stats {
  total_users: number;
  today_new_users: number;
  total_messages: number;
  today_messages: number;
  unanswered_chats: number;
  active_chats: number;
}

export interface Holiday {
  id: number;
  date: string;
  name: string;
}

export interface CannedResponse {
  id: number;
  title: string;
  text: string;
  category: string;
}

export interface Operator {
  id: number;
  username: string;
  full_name: string | null;
  platform_role: string;
  last_login: string | null;
}

export interface OperatorBotMapping {
  operator_id: number;
  bot_id: number;
  bot_name: string;
}

export type WsEvent =
  | { type: 'new_message'; bot_id?: number; data: ChatMessage & { user_id: number } }
  | { type: 'chat_update'; bot_id?: number; data: { user_id: number; update_type: string } };
