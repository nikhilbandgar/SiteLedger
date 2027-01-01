import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { Archive, Pencil, Plus, RotateCcw, X } from 'lucide-react';
import { apiRequest } from '../api';
import { useAuth } from '../AuthContext';
import { formatMoney, shortDateTime, statusBadgeClass } from '../format';
import { SITE_STATUSES, SITE_STATUS_VALUES, type ArchivedSiteItem, type SiteItem } from '../types';

interface SitesModalProps {
  onClose: () => void;
}

export function SitesModal({ onClose }: SitesModalProps) {
  const { session, sites, refreshSites, setSelectedSiteId } = useAuth();
  const isOwner = session?.user.role === 'Owner';

  const [tab, setTab] = useState<'active' | 'archived'>('active');
  const [archived, setArchived] = useState<ArchivedSiteItem[]>([]);
  const [editing, setEditing] = useState<SiteItem | 'new' | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // Form fields
  const [siteCode, setSiteCode] = useState('');
  const [name, setName] = useState('');
  const [clientName, setClientName] = useState('');
  const [clientContactPhone, setClientContactPhone] = useState('');
  const [location, setLocation] = useState('');
  const [status, setStatus] = useState(1);
  const [approvedBudget, setApprovedBudget] = useState('0');
  const [startDate, setStartDate] = useState('');
  const [targetEndDate, setTargetEndDate] = useState('');

  const loadArchived = useCallback(async () => {
    if (!isOwner) return;
    try {
      const list = await apiRequest<ArchivedSiteItem[]>('/api/sites/archived');
      setArchived(list);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load archived sites.');
    }
  }, [isOwner]);

  useEffect(() => {
    void loadArchived();
  }, [loadArchived]);

  function openNewForm() {
    setError(null);
    setNotice(null);
    setSiteCode('');
    setName('');
    setClientName('');
    setClientContactPhone('');
    setLocation('');
    setStatus(1);
    setApprovedBudget('0');
    setStartDate('');
    setTargetEndDate('');
    setEditing('new');
  }

  function openEditForm(site: SiteItem) {
    setError(null);
    setNotice(null);
    setSiteCode(site.siteCode);
    setName(site.name);
    setClientName(site.clientName ?? '');
    setClientContactPhone(site.clientContactPhone ?? '');
    setLocation(site.location ?? '');
    setStatus(SITE_STATUS_VALUES[site.status] ?? 1);
    setApprovedBudget(String(site.approvedBudget));
    setStartDate(site.startDate ?? '');
    setTargetEndDate(site.targetEndDate ?? '');
    setEditing(site);
  }

  async function handleSave(e: FormEvent) {
    e.preventDefault();
    if (!editing) return;
    if (startDate && targetEndDate && targetEndDate < startDate) {
      setError('Target end date must be on or after the start date.');
      return;
    }

    setBusy(true);
    setError(null);
    setNotice(null);

    const payload = {
      siteCode: siteCode.trim().toUpperCase(),
      name: name.trim(),
      clientName: clientName.trim() || null,
      clientContactPhone: clientContactPhone.trim() || null,
      location: location.trim() || null,
      status,
      approvedBudget: Number(approvedBudget || 0),
      startDate: startDate || null,
      targetEndDate: targetEndDate || null
    };

    try {
      if (editing === 'new') {
        const created = await apiRequest<{ id: string; siteCode: string }>('/api/sites', {
          method: 'POST',
          body: JSON.stringify(payload)
        });
        await refreshSites();
        setSelectedSiteId(created.id);
        setNotice(`Created site ${created.siteCode} and switched to it.`);
      } else {
        await apiRequest(`/api/sites/${editing.id}`, {
          method: 'PUT',
          body: JSON.stringify(payload)
        });
        await refreshSites();
        setNotice(`Updated site ${payload.siteCode}.`);
      }
      setEditing(null);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not save site.');
    } finally {
      setBusy(false);
    }
  }

  async function handleArchive(site: SiteItem) {
    if (!window.confirm(`Archive site "${site.siteCode} — ${site.name}"? You can restore it later from the Archived tab.`)) {
      return;
    }
    setError(null);
    setNotice(null);
    try {
      await apiRequest(`/api/sites/${site.id}`, { method: 'DELETE' });
      await Promise.all([refreshSites(), loadArchived()]);
      setNotice(`Archived ${site.siteCode}.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not archive site.');
    }
  }

  async function handleRestore(site: ArchivedSiteItem) {
    setError(null);
    setNotice(null);
    try {
      await apiRequest(`/api/sites/${site.id}/restore`, { method: 'POST' });
      await Promise.all([refreshSites(), loadArchived()]);
      setNotice(`Restored ${site.siteCode}.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not restore site.');
    }
  }

  return (
    <div className="modal-backdrop">
      <div className="modal-card" style={{ maxWidth: 820 }}>
        <div className="card-header">
          <h3>{editing === 'new' ? 'Create Construction Site' : editing ? `Edit Site — ${editing.siteCode}` : 'Manage Sites'}</h3>
          <button type="button" className="btn btn-sm" onClick={onClose} disabled={busy}>
            <X size={15} />
          </button>
        </div>

        {error && <div className="alert alert-error" style={{ marginBottom: 12 }}>{error}</div>}
        {notice && <div className="alert alert-ok" style={{ marginBottom: 12 }}>{notice}</div>}

        {editing ? (
          <form onSubmit={handleSave}>
            <div className="form-grid">
              <div className="field">
                <label>Site Code *</label>
                <input
                  className="input"
                  maxLength={32}
                  value={siteCode}
                  onChange={(e) => setSiteCode(e.target.value)}
                  placeholder="SITE-MUM-02"
                  required
                />
              </div>
              <div className="field">
                <label>Site Name *</label>
                <input
                  className="input"
                  maxLength={160}
                  value={name}
                  onChange={(e) => setName(e.target.value)}
                  placeholder="Greenview Residency — Tower B"
                  required
                />
              </div>
              <div className="field">
                <label>Status</label>
                <select className="select" value={status} onChange={(e) => setStatus(Number(e.target.value))}>
                  {SITE_STATUSES.map((s) => (
                    <option key={s.value} value={s.value}>{s.label}</option>
                  ))}
                </select>
              </div>
              <div className="field">
                <label>Approved Budget *</label>
                <input
                  className="input"
                  type="number"
                  step="0.01"
                  min="0"
                  value={approvedBudget}
                  onChange={(e) => setApprovedBudget(e.target.value)}
                  required
                />
              </div>
              <div className="field">
                <label>Client Name</label>
                <input className="input" value={clientName} onChange={(e) => setClientName(e.target.value)} />
              </div>
              <div className="field">
                <label>Client Contact / WhatsApp No.</label>
                <input
                  className="input"
                  type="tel"
                  maxLength={25}
                  value={clientContactPhone}
                  onChange={(e) => setClientContactPhone(e.target.value)}
                  placeholder="e.g. 9876543210"
                />
              </div>
              <div className="field">
                <label>Location</label>
                <input className="input" value={location} onChange={(e) => setLocation(e.target.value)} />
              </div>
              <div className="field">
                <label>Start Date</label>
                <input type="date" className="input" value={startDate} onChange={(e) => setStartDate(e.target.value)} />
              </div>
              <div className="field">
                <label>Target End Date</label>
                <input type="date" className="input" value={targetEndDate} onChange={(e) => setTargetEndDate(e.target.value)} />
              </div>
            </div>
            <div className="form-actions">
              <button type="button" className="btn" onClick={() => setEditing(null)} disabled={busy}>Back</button>
              <button type="submit" className="btn btn-primary" disabled={busy}>
                {busy ? 'Saving...' : editing === 'new' ? 'Create Site' : 'Save Changes'}
              </button>
            </div>
          </form>
        ) : (
          <>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 10, marginBottom: 12, flexWrap: 'wrap' }}>
              <div className="tabs" style={{ borderBottom: 0, paddingBottom: 0 }}>
                <button type="button" className={`tab-btn ${tab === 'active' ? 'active' : ''}`} onClick={() => setTab('active')}>
                  Active Sites ({sites.length})
                </button>
                {isOwner && (
                  <button type="button" className={`tab-btn ${tab === 'archived' ? 'active' : ''}`} onClick={() => setTab('archived')}>
                    Archived ({archived.length})
                  </button>
                )}
              </div>
              <button type="button" className="btn btn-primary btn-sm" onClick={openNewForm}>
                <Plus size={14} /> New Site
              </button>
            </div>

            {tab === 'active' && (
              <div className="table-wrap">
                <table className="table">
                  <thead>
                    <tr>
                      <th>Code</th>
                      <th>Name / Client</th>
                      <th>Status</th>
                      <th className="num">Budget</th>
                      <th className="num">BOQ</th>
                      <th>Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    {sites.length === 0 ? (
                      <tr><td colSpan={6} className="empty-state">No sites yet. Click New Site to create one.</td></tr>
                    ) : sites.map((s) => (
                      <tr key={s.id}>
                        <td className="mono">{s.siteCode}</td>
                        <td>
                          <strong>{s.name}</strong>
                          <div className="kpi-sub">
                            {[s.clientName, s.clientContactPhone, s.location].filter(Boolean).join(' · ') || '—'}
                          </div>
                        </td>
                        <td><span className={statusBadgeClass(s.status)}>{s.status}</span></td>
                        <td className="num">{formatMoney(s.approvedBudget)}</td>
                        <td className="num">{s.boqItemCount}</td>
                        <td>
                          <div className="btn-group">
                            <button type="button" className="btn btn-sm" onClick={() => openEditForm(s)}>
                              <Pencil size={13} /> Edit
                            </button>
                            {isOwner && (
                              <button type="button" className="btn btn-sm btn-danger" onClick={() => void handleArchive(s)}>
                                <Archive size={13} /> Archive
                              </button>
                            )}
                          </div>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}

            {tab === 'archived' && isOwner && (
              <div className="table-wrap">
                <table className="table">
                  <thead>
                    <tr>
                      <th>Code</th>
                      <th>Name</th>
                      <th>Archived At</th>
                      <th>Action</th>
                    </tr>
                  </thead>
                  <tbody>
                    {archived.length === 0 ? (
                      <tr><td colSpan={4} className="empty-state">No archived sites.</td></tr>
                    ) : archived.map((s) => (
                      <tr key={s.id}>
                        <td className="mono">{s.siteCode}</td>
                        <td>{s.name}</td>
                        <td>{shortDateTime(s.deletedAtUtc)}</td>
                        <td>
                          <button type="button" className="btn btn-sm btn-success" onClick={() => void handleRestore(s)}>
                            <RotateCcw size={13} /> Restore
                          </button>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </>
        )}
      </div>
    </div>
  );
}