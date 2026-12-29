import { useCallback, useEffect, useState } from 'react';
import { Lock, RefreshCw, ShieldAlert, ShieldCheck } from 'lucide-react';
import { apiRequest } from '../api';
import { useAuth } from '../AuthContext';
import { shortDateTime } from '../format';
import type { AuditTrailItem, AuditVerifyResponse } from '../types';

export function AuditView() {
  const { session, selectedSiteId, selectedSite } = useAuth();
  const isOwner = session?.user.role === 'Owner';

  const [verify, setVerify] = useState<AuditVerifyResponse | null>(null);
  const [trail, setTrail] = useState<AuditTrailItem[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  const loadAll = useCallback(async () => {
    if (!selectedSiteId) return;
    setError(null);
    try {
      const [v, t] = await Promise.all([
        apiRequest<AuditVerifyResponse>(`/api/sites/${selectedSiteId}/audit/verify`),
        apiRequest<AuditTrailItem[]>(`/api/sites/${selectedSiteId}/audit/trail?take=60`)
      ]);
      setVerify(v);
      setTrail(t);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load audit data.');
    }
  }, [selectedSiteId]);

  useEffect(() => {
    void loadAll();
  }, [loadAll]);

  async function handleSeal() {
    if (!selectedSiteId) return;
    setError(null);
    setNotice(null);
    try {
      await apiRequest(`/api/sites/${selectedSiteId}/audit/seal`, { method: 'POST' });
      setNotice('New SHA-256 ledger checkpoints sealed.');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to seal checkpoint.');
    }
  }

  return (
    <>
      <div className="page-header">
        <div>
          <h1>Audit & Integrity</h1>
          <p>{selectedSite?.name} · SHA-256 ledger chain verification & Maker-Checker activity trail</p>
        </div>
        <div className="btn-group">
          <button type="button" className="btn" onClick={() => void loadAll()}>
            <RefreshCw size={15} /> Re-Verify
          </button>
          {isOwner && (
            <button type="button" className="btn btn-primary" onClick={() => void handleSeal()}>
              <Lock size={15} /> Seal Checkpoint
            </button>
          )}
        </div>
      </div>

      {error && <div className="alert alert-error">{error}</div>}
      {notice && <div className="alert alert-ok">{notice}</div>}

      {verify && (
        <div className="two-col">
          {verify.scopes.map((s) => (
            <div className="card" key={s.scope}>
              <div className="card-header">
                <h3>{s.scope}</h3>
                <span className={s.isValid ? 'badge badge-ok' : 'badge badge-bad'}>
                  {s.isValid ? <><ShieldCheck size={12} style={{ marginRight: 4 }} /> VALID</> : <><ShieldAlert size={12} style={{ marginRight: 4 }} /> TAMPERED</>}
                </span>
              </div>
              <div className="kpi-sub">
                Checkpoints: <strong>{s.checkpointCount}</strong> · Sealed: <strong>{s.sealedEntryCount}</strong> · Current: <strong>{s.currentEntryCount}</strong>
              </div>
              <div className="mono" style={{ marginTop: 8, wordBreak: 'break-all', color: '#475569' }}>
                HEAD: {s.currentHeadHash}
              </div>
              {s.failureReason && (
                <div className="alert alert-error" style={{ marginTop: 10 }}>{s.failureReason}</div>
              )}
            </div>
          ))}
        </div>
      )}

      <div className="card">
        <div className="card-header"><h2>Recent Workflow Activity Trail</h2></div>
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th>Time</th>
                <th>Module</th>
                <th>Ref #</th>
                <th>Action</th>
                <th>Actor</th>
                <th>Detail</th>
              </tr>
            </thead>
            <tbody>
              {trail.length === 0 ? (
                <tr><td colSpan={6} className="empty-state">No workflow activity recorded yet.</td></tr>
              ) : trail.map((t, i) => (
                <tr key={`${t.referenceNumber}-${t.action}-${i}`}>
                  <td>{shortDateTime(t.occurredAtUtc)}</td>
                  <td><span className="badge badge-neutral">{t.module}</span></td>
                  <td className="mono">{t.referenceNumber}</td>
                  <td><strong>{t.action}</strong></td>
                  <td>{t.actor}</td>
                  <td>{t.detail}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </>
  );
}