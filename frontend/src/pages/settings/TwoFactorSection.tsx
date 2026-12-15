import { useState } from 'react';
import { LockIcon } from '../../components/icons';
import { showToast } from '../../components/Toast';
import { api, errorMessage } from '../../lib/api';
import { SectionTitle } from './SectionTitle';

const WRONG_CODE = "Kod noto'g'ri";

interface Setup {
  secret: string;
  qr_code_base64: string;
}

interface Props {
  /** null - holat hali yuklanmagan. */
  enabled: boolean | null;
  onChange: (enabled: boolean) => void;
}

export function TwoFactorSection({ enabled, onChange }: Props) {
  const [setup, setSetup] = useState<Setup | null>(null);
  const [code, setCode] = useState('');

  const start = async () => {
    try {
      setSetup(await api.get<Setup>('/api/auth/2fa/generate'));
    } catch (error) {
      showToast(errorMessage(error, 'Xatolik yuz berdi'), 'error');
    }
  };

  const confirm = async () => {
    if (!code || !setup) return;
    try {
      await api.post('/api/auth/2fa/enable', { secret: setup.secret, code });
      showToast('2FA muvaffaqiyatli yoqildi!', 'success');
      setCode('');
      setSetup(null);
      onChange(true);
    } catch (error) {
      showToast(errorMessage(error, WRONG_CODE), 'error');
    }
  };

  const disable = async () => {
    const currentCode = prompt("2FA ni o'chirish uchun joriy Authenticator kodini kiriting:");
    if (!currentCode) return;
    try {
      await api.post('/api/auth/2fa/disable', { code: currentCode });
      showToast("2FA o'chirildi", 'success');
      onChange(false);
    } catch (error) {
      showToast(errorMessage(error, WRONG_CODE), 'error');
    }
  };

  const status = enabled === null ? 'Checking...' : enabled ? 'Enabled' : 'Disabled';

  return (
    <div className="settings-section">
      <SectionTitle icon={<LockIcon size={18} />}>Security (2FA)</SectionTitle>
      <p style={{ color: 'var(--text-secondary)', marginBottom: 16, fontSize: 13 }}>
        Protect your account with Two-Factor Authentication using Google Authenticator or similar apps.
      </p>

      <div className="glass-panel" style={{ padding: 24 }}>
        <div id="2faStatus" style={{ display: 'flex', alignItems: 'center', gap: 12, marginBottom: 16 }}>
          <span
            className={`badge ${enabled ? 'primary' : 'secondary'}`}
            id="2faBadge"
            style={{ fontSize: 14, padding: '4px 8px' }}
          >
            {`Status: ${status}`}
          </span>
        </div>

        <div id="2faActions">
          {enabled === false && (
            <button className="btn btn-primary" id="enable2FABtn" onClick={start} style={{ display: 'inline-block' }}>
              Enable 2FA
            </button>
          )}
          {enabled && (
            <button className="btn btn-danger" id="disable2FABtn" onClick={disable} style={{ display: 'inline-block' }}>
              Disable 2FA
            </button>
          )}
        </div>

        {setup && (
          <div
            id="2faSetupContainer"
            style={{ marginTop: 24, paddingTop: 24, borderTop: '1px solid var(--border)' }}
          >
            <h4 style={{ marginBottom: 12, color: 'var(--text-primary)' }}>Scan this QR Code</h4>
            <p style={{ color: 'var(--text-secondary)', fontSize: 13, marginBottom: 16 }}>
              Open Google Authenticator on your phone, tap "+", and scan the QR code below. Then enter the 6-digit code.
            </p>
            <img
              id="2faQrImage"
              src={setup.qr_code_base64}
              alt="QR Code"
              style={{ maxWidth: 200, borderRadius: 8, marginBottom: 16, background: 'white', padding: 10 }}
            />

            <div style={{ display: 'flex', gap: 12, maxWidth: 300 }}>
              <input
                type="text"
                id="2faVerifyCode"
                className="input"
                placeholder="6-digit code"
                maxLength={6}
                style={{ flex: 1 }}
                value={code}
                onChange={(event) => setCode(event.target.value)}
              />
              <button className="btn btn-primary" onClick={confirm}>Verify & Save</button>
            </div>
          </div>
        )}
      </div>
    </div>
  );
}
