import type { CannedResponse } from '../lib/types';
import { BoltIcon, CloseIcon } from './icons';

interface Props {
  open: boolean;
  responses: CannedResponse[];
  onClose: () => void;
  onSelect: (text: string) => void;
}

/** Tayyor javobni tanlash oynasi. */
export function CannedModal({ open, responses, onClose, onSelect }: Props) {
  return (
    <div className={`modal-overlay${open ? ' active' : ''}`} id="cannedModal" onClick={onClose}>
      <div
        className="modal glass-panel"
        onClick={(event) => event.stopPropagation()}
        style={{ maxWidth: 500, margin: 'auto', padding: 24 }}
      >
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 16 }}>
          <h2 style={{ margin: 0, display: 'flex', alignItems: 'center', gap: 8 }}>
            <BoltIcon />
            Canned Responses
          </h2>
          <button className="btn-icon" onClick={onClose}>
            <CloseIcon />
          </button>
        </div>
        <div id="cannedModalList" style={{ maxHeight: 400, overflowY: 'auto' }}>
          {responses.map((response) => (
            <div key={response.id} className="canned-item" onClick={() => onSelect(response.text)}>
              <div className="canned-title">{response.title}</div>
              <div className="canned-preview">{response.text}</div>
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}
