import { useState, type FormEvent } from 'react';
import { HardHat, LogIn } from 'lucide-react';
import { useAuth } from '../AuthContext';

// const DEMO_USERS = [
//   { id: 'ADM-001', label: 'Owner', desc: 'All sites · Seal audit · Pay' },
//   { id: 'PM-001', label: 'Project Manager', desc: 'Site A · Verify DPR · Approve PR' },
//   { id: 'ACC-001', label: 'Accountant', desc: 'All sites · Approve & Pay Bills' },
//   { id: 'ENG-101', label: 'Site Engineer', desc: 'Site A · DPR · GRN · Snags' }
// ] as const;

export function LoginPage() {
  const { login } = useAuth();
  const [companyCode, setCompanyCode] = useState('APEX-BUILD');
  const [identifier, setIdentifier] = useState('');
  const [password, setPassword] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setBusy(true);
    try {
      await login(companyCode.trim(), identifier.trim(), password);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Sign-in failed.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="login-shell">
      <div className="login-card">
        <div className="login-brand">
          <HardHat size={28} />
          <h1>SiteLedger</h1>
        </div>
        <p className="login-sub">
          Sign in with your company code plus email, mobile number, or employee code.
        </p>

        {error && <div className="alert alert-error" style={{ marginBottom: 14 }}>{error}</div>}

        <form onSubmit={handleSubmit} autoComplete="off">
          <div className="field">
            <label htmlFor="companyCode">Company Code</label>
            <input
              id="companyCode"
              className="input"
              value={companyCode}
              onChange={(e) => setCompanyCode(e.target.value)}
              placeholder="APEX-BUILD"
              required
            />
          </div>
          <div className="field">
            <label htmlFor="identifier">Employee Code / Email / Mobile</label>
            <input
              id="identifier"
              className="input"
              value={identifier}
              onChange={(e) => setIdentifier(e.target.value)}
              placeholder="Enter employee code, email, or mobile"
              required
              autoComplete="off"
            />
          </div>
          <div className="field">
            <label htmlFor="password">Password</label>
            <input
              id="password"
              type="password"
              className="input"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              placeholder="Enter your password"
              required 
              autoComplete="off"
              
            />
          </div>

          <button type="submit" className="btn btn-primary" style={{ width: '100%', padding: 10 }} disabled={busy}>
            <LogIn size={16} />
            {busy ? 'Signing in...' : 'Sign In'}
          </button>
        </form>

        {/* <div className="demo-grid">
          {DEMO_USERS.map((u) => (
            <button
              key={u.id}
              type="button"
              className="demo-chip"
              onClick={() => {
                setCompanyCode('APEX-BUILD');
                setIdentifier(u.id);
                setPassword('SiteDemo@2026');
              }}
            >
              <strong>{u.label} ({u.id})</strong>
              <span>{u.desc}</span>
            </button>
          ))}
        </div> */}
      </div>
    </div>
  );
}