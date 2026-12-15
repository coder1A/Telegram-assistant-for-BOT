import { useRef, useState } from 'react';
import { api } from './api';
import type { Bot } from './types';

const STORAGE_KEY = 'selectedBotId';

/** Botlar ro'yxati va tanlangan bot (tanlov localStorage da saqlanadi). */
export function useBots() {
  const [bots, setBots] = useState<Bot[] | null>(null);
  const [currentBotId, setCurrentBotId] = useState(1);
  // Asinxron kod (WebSocket, yuklashlar) doim eng oxirgi tanlovni ko'rishi uchun
  const currentBotIdRef = useRef(1);

  const select = (id: number) => {
    currentBotIdRef.current = id;
    setCurrentBotId(id);
  };

  const loadBots = async () => {
    try {
      const data = await api.get<{ bots: Bot[] }>('/api/bots');
      if (!data?.bots) return;

      setBots(data.bots);
      if (data.bots.length > 0) {
        const savedId = parseInt(localStorage.getItem(STORAGE_KEY) ?? '', 10);
        select(data.bots.some((bot) => bot.id === savedId) ? savedId : data.bots[0].id);
      }
    } catch (error) {
      console.error('Botlarni yuklashda xatolik', error);
    }
  };

  const switchBot = (id: number) => {
    localStorage.setItem(STORAGE_KEY, String(id));
    select(id);
  };

  return { bots, currentBotId, currentBotIdRef, loadBots, switchBot };
}
