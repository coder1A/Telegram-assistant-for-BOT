import { useEffect, useRef, useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { RoundLogoIcon } from '../components/icons';
import { errorMessage } from '../lib/api';
import { checkAuth, login } from '../lib/auth';

const groupStyle = { textAlign: 'left', marginBottom: 0 } as const;

export function LoginPage() {
  const navigate = useNavigate();
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [totpCode, setTotpCode] = useState('');
  const [needsTotp, setNeedsTotp] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState('');
  const totpInput = useRef<HTMLInputElement>(null);

  // Allaqachon kirilgan bo'lsa - dashboard'ga o'tish
  useEffect(() => {
    document.title = 'Support Platform — Login';
    let active = true;
    checkAuth().then((user) => {
      if (active && user) navigate('/dashboard');
    });
    return () => {
      active = false;
    };
  }, [navigate]);

  useEffect(() => {
    if (needsTotp) totpInput.current?.focus();
  }, [needsTotp]);

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault();
    setSubmitting(true);
    setError('');
    try {
      const result = await login(username, password, totpCode);
      if (result === 'require_2fa') setNeedsTotp(true);
      else if (result === 'ok') navigate('/dashboard');
    } catch (e) {
      setError(errorMessage(e, 'Login failed'));
    } finally {
      setSubmitting(false);
    }
  };

  const credentialsStyle = { ...groupStyle, display: needsTotp ? 'none' : undefined };

  return (
    <div className="login-container">
      <div className="login-card">
        <div className="logo">
          <RoundLogoIcon size={32} />
        </div>
        <h1>Welcome Back</h1>
        <p>Sign in to manage your Telegram support operations</p>

        <form
          id="loginForm"
          onSubmit={handleSubmit}
          style={{ display: 'flex', flexDirection: 'column', gap: 16, width: '100%', marginTop: 16 }}
        >
          <div className="input-group" id="usernameGroup" style={credentialsStyle}>
            <label className="input-label" htmlFor="username">Username</label>
            <input
              type="text"
              id="username"
              className="input"
              placeholder="Enter username"
              required
              value={username}
              onChange={(e) => setUsername(e.target.value)}
            />
          </div>
          <div className="input-group" id="passwordGroup" style={credentialsStyle}>
            <label className="input-label" htmlFor="password">Password</label>
            <input
              type="password"
              id="password"
              className="input"
              placeholder="Enter password"
              required
              value={password}
              onChange={(e) => setPassword(e.target.value)}
            />
          </div>

          <div
            className="input-group"
            id="totpGroup"
            style={{ ...groupStyle, display: needsTotp ? 'block' : 'none' }}
          >
            <label className="input-label" htmlFor="totp_code">Authenticator Code (2FA)</label>
            <input
              type="text"
              id="totp_code"
              className="input"
              placeholder="Enter 6-digit code"
              ref={totpInput}
              value={totpCode}
              onChange={(e) => setTotpCode(e.target.value)}
            />
          </div>

          <p
            id="firstTimeHint"
            style={{
              fontSize: 12,
              color: 'var(--text-tertiary)',
              textAlign: 'left',
              margin: 0,
              lineHeight: 1.4,
              display: needsTotp ? 'none' : undefined,
            }}
          >
            * First time logging in? The password you enter will be saved securely as your permanent password.
          </p>

          <div className="login-error" id="loginError" style={{ marginTop: 8, display: error ? 'block' : 'none' }}>
            {error}
          </div>

          <button
            type="submit"
            className="btn btn-primary"
            id="loginBtn"
            style={{ width: '100%', justifyContent: 'center' }}
            disabled={submitting}
          >
            {submitting ? 'Signing in...' : 'Sign In'}
          </button>
        </form>
      </div>
    </div>
  );
}
