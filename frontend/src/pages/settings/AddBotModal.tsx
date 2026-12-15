import { useState } from 'react';
import { showToast } from '../../components/Toast';
import { api } from '../../lib/api';

const FAILED = "Bot qo'shishda xatolik";

interface Props {
  open: boolean;
  onClose: () => void;
  reloadBots: () => Promise<void>;
}

/** Yangi bot ulash oynasi: botni saqlaydi va darhol ishga tushiradi. */
export function AddBotModal({ open, onClose, reloadBots }: Props) {
  const [name, setName] = useState('');
  const [token, setToken] = useState('');
  const [groupId, setGroupId] = useState('');

  const submit = async () => {
    const bot = { name: name.trim(), token: token.trim(), group_id: parseInt(groupId.trim(), 10) };
    if (!bot.name || !bot.token || isNaN(bot.group_id)) {
      showToast("Barcha maydonlarni to'g'ri to'ldiring", 'error');
      return;
    }

    try {
      const result = await api.post<{ success: boolean; bot_id: number }>('/api/bots', bot);
      if (!result?.success) {
        showToast(FAILED, 'error');
        return;
      }

      showToast("Bot muvaffaqiyatli qo'shildi va ishga tushirildi!", 'success');
      onClose();
      await reloadBots();
      await api.post(`/api/bots/${result.bot_id}/start`, {});

      setName('');
      setToken('');
      setGroupId('');
    } catch {
      showToast(FAILED, 'error');
    }
  };

  return (
    <div className="modal-overlay" id="addBotModal" onClick={onClose} style={{ display: open ? 'flex' : 'none' }}>
      <div
        className="modal glass-panel"
        onClick={(event) => event.stopPropagation()}
        style={{ maxWidth: 500, margin: 'auto', padding: 24 }}
      >
        <h2 style={{ marginBottom: 24 }}>Add New Bot</h2>
        <div>
          <div className="input-group">
            <label className="input-label">Bot Name</label>
            <input
              type="text"
              id="newBotName"
              className="input"
              placeholder="Customer Support Bot"
              value={name}
              onChange={(event) => setName(event.target.value)}
            />
          </div>
          <div className="input-group">
            <label className="input-label">API Token</label>
            <input
              type="text"
              id="newBotToken"
              className="input"
              placeholder="123456789:ABCDefgh..."
              value={token}
              onChange={(event) => setToken(event.target.value)}
            />
          </div>
          <div className="input-group">
            <label className="input-label">Group ID (For Logs)</label>
            <input
              type="number"
              id="newBotGroupId"
              className="input"
              placeholder="-100123456789"
              value={groupId}
              onChange={(event) => setGroupId(event.target.value)}
            />
          </div>
        </div>
        <div style={{ marginTop: 32, display: 'flex', gap: 12, justifyContent: 'flex-end' }}>
          <button className="btn btn-secondary" onClick={onClose}>Cancel</button>
          <button className="btn btn-primary" onClick={submit}>Connect Bot</button>
        </div>
      </div>
    </div>
  );
}
