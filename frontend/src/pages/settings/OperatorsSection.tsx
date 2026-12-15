import { useState } from 'react';
import { confirmAction } from '../../components/ConfirmModal';
import { PlusIcon, UsersIcon } from '../../components/icons';
import { showToast } from '../../components/Toast';
import { api, errorMessage } from '../../lib/api';
import type { Bot, Operator, OperatorBotMapping } from '../../lib/types';
import { FormTitle, SectionTitle } from './SectionTitle';

const FAILED = 'Xatolik yuz berdi';

interface Props {
  operators: Operator[];
  mappings: OperatorBotMapping[];
  bots: Bot[];
  reload: () => Promise<void>;
}

export function OperatorsSection({ operators, mappings, bots, reload }: Props) {
  const [username, setUsername] = useState('');
  const [fullName, setFullName] = useState('');

  const addOperator = async () => {
    if (!username.trim()) {
      showToast('Username kiritilishi shart', 'error');
      return;
    }
    try {
      const result = await api.post('/api/auth/operators', {
        username: username.trim(),
        full_name: fullName.trim(),
        platform_role: 'operator',
      });
      if (result) {
        showToast("Operator qo'shildi", 'success');
        setUsername('');
        setFullName('');
        await reload();
      }
    } catch (error) {
      showToast(errorMessage(error, FAILED), 'error');
    }
  };

  const assignBot = async (operatorId: number, botId: number) => {
    try {
      const result = await api.post<{ success: boolean }>('/api/operator-bots', {
        operator_id: operatorId,
        bot_id: botId,
      });
      if (result?.success) {
        showToast('Bot biriktirildi', 'success');
        await reload();
      }
    } catch (error) {
      showToast(errorMessage(error, FAILED), 'error');
    }
  };

  const unassignBot = async (operatorId: number, botId: number) => {
    if (!(await confirmAction("Rostdan ham o'chirmoqchimisiz?"))) return;
    try {
      const result = await api.delete<{ success: boolean }>(`/api/operator-bots/${operatorId}/${botId}`);
      if (result?.success) {
        showToast("O'chirildi", 'success');
        await reload();
      }
    } catch (error) {
      showToast(errorMessage(error, FAILED), 'error');
    }
  };

  return (
    <div className="settings-section">
      <SectionTitle icon={<UsersIcon size={18} />}>Operators & Bot Assignments</SectionTitle>
      <p style={{ color: 'var(--text-secondary)', marginBottom: 16, fontSize: 13 }}>
        Manage operators and assign specific bots to them. First-time login requires them to set their password.
      </p>

      <div className="glass-panel" style={{ padding: 24, marginBottom: 24 }}>
        <FormTitle>Add new operator</FormTitle>
        <div style={{ display: 'flex', gap: 16, alignItems: 'flex-end' }}>
          <div className="input-group" style={{ marginBottom: 0, flex: 1 }}>
            <label className="input-label">Username</label>
            <input
              type="text"
              id="newOperatorUsername"
              className="input"
              placeholder="e.g., john_doe"
              value={username}
              onChange={(event) => setUsername(event.target.value)}
            />
          </div>
          <div className="input-group" style={{ marginBottom: 0, flex: 1 }}>
            <label className="input-label">Full Name</label>
            <input
              type="text"
              id="newOperatorName"
              className="input"
              placeholder="e.g., John Doe"
              value={fullName}
              onChange={(event) => setFullName(event.target.value)}
            />
          </div>
          <button className="btn btn-primary" onClick={addOperator}>
            <PlusIcon size={16} />
            Add Operator
          </button>
        </div>
      </div>

      <div className="glass-panel" style={{ overflow: 'visible' }}>
        <table className="settings-table" style={{ overflow: 'visible' }}>
          <thead>
            <tr>
              <th>Operator</th>
              <th>Name</th>
              <th>Role</th>
              <th>Last login</th>
              <th>Assigned Bots</th>
            </tr>
          </thead>
          <tbody id="operatorsList">
            {operators.map((operator) => (
              <tr key={operator.id}>
                <td>{operator.username}</td>
                <td>{operator.full_name}</td>
                <td>{operator.platform_role}</td>
                <td>{operator.last_login || 'Hech qachon'}</td>
                <td>
                  <div style={{ display: 'flex', flexWrap: 'wrap', gap: 4, alignItems: 'center' }}>
                    {mappings
                      .filter((mapping) => mapping.operator_id === operator.id)
                      .map((mapping) => (
                        <span
                          key={mapping.bot_id}
                          className="badge primary"
                          style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}
                        >
                          {mapping.bot_name}
                          <button
                            onClick={() => unassignBot(operator.id, mapping.bot_id)}
                            style={{
                              background: 'none',
                              border: 'none',
                              color: 'inherit',
                              cursor: 'pointer',
                              padding: '0 2px',
                              fontSize: 14,
                              display: 'flex',
                              alignItems: 'center',
                              justifyContent: 'center',
                            }}
                          >
                            &times;
                          </button>
                        </span>
                      ))}
                    {/* Tanlov amalga oshgach ro'yxat yana "+ Add Bot..." ga qaytadi */}
                    <select
                      value=""
                      onChange={(event) => assignBot(operator.id, parseInt(event.target.value, 10))}
                      style={{
                        border: '1px solid var(--border)',
                        background: 'var(--bg-surface-solid)',
                        color: 'var(--text-primary)',
                        borderRadius: 4,
                        padding: '2px 4px',
                        fontSize: 12,
                        outline: 'none',
                        cursor: 'pointer',
                      }}
                    >
                      <option value="">+ Add Bot...</option>
                      {bots.map((bot) => (
                        <option key={bot.id} value={bot.id}>{bot.name}</option>
                      ))}
                    </select>
                  </div>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
