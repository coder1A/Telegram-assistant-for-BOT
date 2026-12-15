import { useState } from 'react';
import { CalendarIcon, PlusIcon } from '../../components/icons';
import { showToast } from '../../components/Toast';
import { api, errorMessage } from '../../lib/api';
import type { Holiday } from '../../lib/types';
import { DeleteButton, FormTitle, SectionTitle } from './SectionTitle';

interface Props {
  holidays: Holiday[];
  reload: () => Promise<void>;
}

export function HolidaysSection({ holidays, reload }: Props) {
  const [date, setDate] = useState('');
  const [name, setName] = useState('');

  const add = async () => {
    try {
      await api.post('/api/settings/holidays', { date, name });
      showToast('Holiday added', 'success');
      setDate('');
      setName('');
      await reload();
    } catch (error) {
      showToast(errorMessage(error, 'Error'), 'error');
    }
  };

  const remove = async (holidayDate: string) => {
    try {
      await api.delete(`/api/settings/holidays/${holidayDate}`);
      await reload();
    } catch {
      showToast('Error', 'error');
    }
  };

  return (
    <div className="settings-section">
      <SectionTitle icon={<CalendarIcon size={18} />}>Holidays</SectionTitle>
      <div className="glass-panel" style={{ marginBottom: 24, overflow: 'hidden' }}>
        <table className="settings-table">
          <thead>
            <tr>
              <th>Date</th>
              <th>Name</th>
              <th style={{ width: 80, textAlign: 'right' }}>Action</th>
            </tr>
          </thead>
          <tbody id="holidaysList">
            {holidays.map((holiday) => (
              <tr key={holiday.id}>
                <td>{holiday.date}</td>
                <td>{holiday.name}</td>
                <td style={{ textAlign: 'right' }}>
                  <DeleteButton onClick={() => remove(holiday.date)} />
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <div className="glass-panel" style={{ padding: 24 }}>
        <FormTitle>Add new holiday</FormTitle>
        <div style={{ display: 'flex', gap: 16, alignItems: 'flex-end' }}>
          <div className="input-group" style={{ marginBottom: 0 }}>
            <label className="input-label">Date</label>
            <input
              type="date"
              id="holidayDate"
              className="input"
              value={date}
              onChange={(event) => setDate(event.target.value)}
            />
          </div>
          <div className="input-group" style={{ marginBottom: 0, flex: 1 }}>
            <label className="input-label">Holiday name</label>
            <input
              type="text"
              id="holidayName"
              className="input"
              placeholder="e.g., New Year"
              value={name}
              onChange={(event) => setName(event.target.value)}
            />
          </div>
          <button className="btn btn-primary" onClick={add}>
            <PlusIcon size={16} />
            Add
          </button>
        </div>
      </div>
    </div>
  );
}
