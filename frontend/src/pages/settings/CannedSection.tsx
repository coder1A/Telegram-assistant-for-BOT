import { useState } from 'react';
import { BoltIcon, PlusIcon } from '../../components/icons';
import { showToast } from '../../components/Toast';
import { api, errorMessage } from '../../lib/api';
import type { CannedResponse } from '../../lib/types';
import { DeleteButton, FormTitle, SectionTitle } from './SectionTitle';

interface Props {
  responses: CannedResponse[];
  reload: () => Promise<void>;
}

export function CannedSection({ responses, reload }: Props) {
  const [title, setTitle] = useState('');
  const [category, setCategory] = useState('');
  const [text, setText] = useState('');

  const add = async () => {
    try {
      await api.post('/api/settings/canned-responses', { title, text, category });
      showToast('Canned response added', 'success');
      setTitle('');
      setText('');
      setCategory('');
      await reload();
    } catch (error) {
      showToast(errorMessage(error, 'Error'), 'error');
    }
  };

  const remove = async (id: number) => {
    try {
      await api.delete(`/api/settings/canned-responses/${id}`);
      await reload();
    } catch {
      showToast('Error', 'error');
    }
  };

  return (
    <div className="settings-section">
      <SectionTitle icon={<BoltIcon size={18} />}>Canned Responses</SectionTitle>
      <div className="glass-panel" style={{ marginBottom: 24, overflow: 'hidden' }}>
        <table className="settings-table">
          <thead>
            <tr>
              <th>Name</th>
              <th>Text</th>
              <th>Category</th>
              <th style={{ width: 80, textAlign: 'right' }}>Action</th>
            </tr>
          </thead>
          <tbody id="cannedList">
            {responses.map((response) => (
              <tr key={response.id}>
                <td>
                  <strong style={{ color: 'var(--text-primary)', fontWeight: 500 }}>{response.title}</strong>
                </td>
                <td style={{ color: 'var(--text-secondary)' }}>{`${response.text.substring(0, 60)}...`}</td>
                <td>
                  <span className={`badge ${response.category ? 'info' : 'secondary'}`}>
                    {response.category || 'Umumiy'}
                  </span>
                </td>
                <td style={{ textAlign: 'right' }}>
                  <DeleteButton onClick={() => remove(response.id)} />
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <div className="glass-panel" style={{ padding: 24 }}>
        <FormTitle>Add new response</FormTitle>
        <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 16 }}>
          <div className="input-group">
            <label className="input-label">Short name</label>
            <input
              type="text"
              id="cannedTitle"
              className="input"
              placeholder="e.g., Hello"
              value={title}
              onChange={(event) => setTitle(event.target.value)}
            />
          </div>
          <div className="input-group">
            <label className="input-label">Category</label>
            <input
              type="text"
              id="cannedCategory"
              className="input"
              placeholder="Optional"
              value={category}
              onChange={(event) => setCategory(event.target.value)}
            />
          </div>
        </div>
        <div className="input-group">
          <label className="input-label">Response text</label>
          <textarea
            id="cannedText"
            className="input"
            placeholder="Enter the full response text..."
            style={{ minHeight: 100, resize: 'vertical' }}
            value={text}
            onChange={(event) => setText(event.target.value)}
          />
        </div>
        <div style={{ textAlign: 'right', marginTop: 16 }}>
          <button className="btn btn-primary" onClick={add}>
            <PlusIcon size={16} />
            Add
          </button>
        </div>
      </div>
    </div>
  );
}
