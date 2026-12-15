import { isLocalhost } from './api';
import type { WsEvent } from './types';

const INITIAL_RECONNECT_DELAY = 2000;
const MAX_RECONNECT_DELAY = 30000;

/**
 * Real-time xabarlar uchun WebSocket; uzilsa avtomatik qayta ulanadi.
 * Ulanishni yopadigan funksiya qaytaradi.
 */
export function connectWebSocket(onEvent: (event: WsEvent) => void): () => void {
  const url = isLocalhost ? 'ws://localhost:8000/ws' : `wss://${window.location.host}/ws`;

  let socket: WebSocket | null = null;
  let reconnectTimer: number | undefined;
  let reconnectDelay = INITIAL_RECONNECT_DELAY;
  let closed = false;

  const connect = () => {
    socket = new WebSocket(url);

    socket.onopen = () => {
      console.log('WebSocket connected');
      reconnectDelay = INITIAL_RECONNECT_DELAY;
    };

    socket.onmessage = (message) => {
      try {
        onEvent(JSON.parse(message.data));
      } catch (error) {
        console.error('WS message error:', error);
      }
    };

    socket.onclose = (event) => {
      console.log('WebSocket disconnected:', event.code);
      if (closed) return;
      reconnectTimer = window.setTimeout(() => {
        console.log('WebSocket reconnecting...');
        connect();
        reconnectDelay = Math.min(reconnectDelay * 1.5, MAX_RECONNECT_DELAY);
      }, reconnectDelay);
    };

    socket.onerror = (error) => console.error('WebSocket error:', error);
  };

  connect();

  return () => {
    closed = true;
    window.clearTimeout(reconnectTimer);
    socket?.close();
  };
}
