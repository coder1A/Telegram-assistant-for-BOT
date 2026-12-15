import { DocumentIcon } from '../../components/icons';
import { showToast } from '../../components/Toast';
import { api, errorMessage } from '../../lib/api';
import { SectionTitle } from './SectionTitle';

export function FaqSection({ text, onChange }: { text: string; onChange: (text: string) => void }) {
  const save = async () => {
    try {
      await api.put('/api/settings/faq', { text });
      showToast('FAQ updated', 'success');
    } catch (error) {
      showToast(errorMessage(error, 'Error'), 'error');
    }
  };

  return (
    <div className="settings-section">
      <SectionTitle icon={<DocumentIcon size={18} />}>FAQ Text</SectionTitle>
      <div className="glass-panel" style={{ padding: 24, display: 'flex', flexDirection: 'column', gap: 16 }}>
        <div className="input-group" style={{ marginBottom: 0 }}>
          <label className="input-label">Text shown when a user clicks the "FAQ" button</label>
          <textarea
            id="faqText"
            className="input"
            placeholder="Enter FAQ text..."
            style={{ minHeight: 150, fontFamily: 'monospace', lineHeight: 1.6 }}
            value={text}
            onChange={(event) => onChange(event.target.value)}
          />
          <span className="text-small" style={{ marginTop: 8 }}>
            {'You can use HTML tags here (e.g., <b>bold</b>, <i>italic</i>, <a href="...">link</a>).'}
          </span>
        </div>
        <div style={{ textAlign: 'right' }}>
          <button className="btn btn-primary" onClick={save}>Save</button>
        </div>
      </div>
    </div>
  );
}
