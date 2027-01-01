import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { CheckCircle2, Pencil, Plus, Search, Trash2, X } from 'lucide-react';
import { apiRequest } from '../api';
import { useAuth } from '../AuthContext';
import { formatMoney, statusBadgeClass } from '../format';

interface ProjectListItem {
  id: string;
  projectCode: string;
  name: string;
  description: string | null;
  clientName: string | null;
  clientContactPhone: string | null;
  clientEmail: string | null;
  location: string | null;
  address: string | null;
  status: string;
  approvedBudget: number;
  completionPercent: number;
  startDate: string | null;
  targetEndDate: string | null;
  siteCount: number;
  milestoneCount: number;
  completedMilestoneCount: number;
  assignedCount: number;
}

interface ProjectMilestoneItem {
  id: string;
  title: string;
  description: string | null;
  dueDate: string | null;
  weightPercent: number;
  completionPercent: number;
  isCompleted: boolean;
  completedAtUtc: string | null;
}

interface ProjectDetail {
  id: string;
  projectCode: string;
  name: string;
  description: string | null;
  clientName: string | null;
  clientContactPhone: string | null;
  clientEmail: string | null;
  location: string | null;
  address: string | null;
  status: string;
  approvedBudget: number;
  completionPercent: number;
  startDate: string | null;
  targetEndDate: string | null;
  sites: { id: string; siteCode: string; name: string; status: string; approvedBudget: number }[];
  milestones: ProjectMilestoneItem[];
  assignments: { userId: string; fullName: string; employeeCode: string; role: string }[];
}

interface AssignableUser {
  id: string;
  fullName: string;
  employeeCode: string;
  role: string;
}

const PROJECT_STATUSES = [
  { value: 0, label: 'Planned' },
  { value: 1, label: 'InProgress' },
  { value: 2, label: 'OnHold' },
  { value: 3, label: 'Completed' },
  { value: 4, label: 'Cancelled' }
];

const STATUS_VALUE_MAP: Record<string, number> = {
  Planned: 0,
  InProgress: 1,
  OnHold: 2,
  Completed: 3,
  Cancelled: 4
};

export function ProjectsView() {
  const { session, sites, refreshSites } = useAuth();
  const role = session?.user.role;
  const isOwner = role === 'Owner' || role === 'SuperAdmin';
  const isManagement = isOwner || role === 'ProjectManager';

  const [projects, setProjects] = useState<ProjectListItem[]>([]);
  const [users, setUsers] = useState<AssignableUser[]>([]);
  const [selectedDetail, setSelectedDetail] = useState<ProjectDetail | null>(null);
  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState('');

  const [loading, setLoading] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // Create / Edit Project modal
  const [editing, setEditing] = useState<ProjectListItem | 'new' | null>(null);
  const [projectCode, setProjectCode] = useState('');
  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const [clientName, setClientName] = useState('');
  const [clientContactPhone, setClientContactPhone] = useState('');
  const [clientEmail, setClientEmail] = useState('');
  const [location, setLocation] = useState('');
  const [address, setAddress] = useState('');
  const [status, setStatus] = useState(0);
  const [approvedBudget, setApprovedBudget] = useState('0');
  const [completionPercent, setCompletionPercent] = useState('0');
  const [startDate, setStartDate] = useState('');
  const [targetEndDate, setTargetEndDate] = useState('');

  // Milestone form
  const [msTitle, setMsTitle] = useState('');
  const [msDueDate, setMsDueDate] = useState('');
  const [msWeight, setMsWeight] = useState('');

  // Link site & assign user selectors
  const [linkSiteId, setLinkSiteId] = useState('');
  const [assignUserId, setAssignUserId] = useState('');

  const loadProjects = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const qs = new URLSearchParams();
      if (statusFilter !== '') qs.set('status', statusFilter);
      if (search.trim()) qs.set('search', search.trim());
      const query = qs.toString() ? `?${qs.toString()}` : '';
      const list = await apiRequest<ProjectListItem[]>(`/api/projects${query}`);
      setProjects(list);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load projects.');
    } finally {
      setLoading(false);
    }
  }, [search, statusFilter]);

  const loadDetail = useCallback(async (id: string) => {
    setError(null);
    try {
      const detail = await apiRequest<ProjectDetail>(`/api/projects/${id}`);
      setSelectedDetail(detail);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load project details.');
    }
  }, []);

  useEffect(() => {
    void loadProjects();
  }, [loadProjects]);

  useEffect(() => {
    if (!isManagement) return;
    apiRequest<AssignableUser[]>('/api/projects/assignable-users')
      .then(setUsers)
      .catch(() => setUsers([]));
  }, [isManagement]);

  function openNew() {
    setProjectCode('');
    setName('');
    setDescription('');
    setClientName('');
    setClientContactPhone('');
    setClientEmail('');
    setLocation('');
    setAddress('');
    setStatus(0);
    setApprovedBudget('0');
    setCompletionPercent('0');
    setStartDate('');
    setTargetEndDate('');
    setEditing('new');
  }

  function openEdit(p: ProjectListItem) {
    setProjectCode(p.projectCode);
    setName(p.name);
    setDescription(p.description ?? '');
    setClientName(p.clientName ?? '');
    setClientContactPhone(p.clientContactPhone ?? '');
    setClientEmail(p.clientEmail ?? '');
    setLocation(p.location ?? '');
    setAddress(p.address ?? '');
    setStatus(STATUS_VALUE_MAP[p.status] ?? 0);
    setApprovedBudget(String(p.approvedBudget));
    setCompletionPercent(String(p.completionPercent));
    setStartDate(p.startDate ?? '');
    setTargetEndDate(p.targetEndDate ?? '');
    setEditing(p);
  }

  async function handleSaveProject(e: FormEvent) {
    e.preventDefault();
    if (!editing) return;
    setBusy(true);
    setError(null);
    setNotice(null);

    const payload = {
      projectCode: projectCode.trim() || null,
      name: name.trim(),
      description: description.trim() || null,
      clientName: clientName.trim() || null,
      clientContactPhone: clientContactPhone.trim() || null,
      clientEmail: clientEmail.trim() || null,
      location: location.trim() || null,
      address: address.trim() || null,
      status,
      approvedBudget: Number(approvedBudget || 0),
      completionPercent: Number(completionPercent || 0),
      startDate: startDate || null,
      targetEndDate: targetEndDate || null
    };

    try {
      if (editing === 'new') {
        const created = await apiRequest<{ id: string; projectCode: string }>('/api/projects', {
          method: 'POST',
          body: JSON.stringify(payload)
        });
        setNotice(`Created project ${created.projectCode}.`);
        await loadProjects();
        await loadDetail(created.id);
      } else {
        await apiRequest(`/api/projects/${editing.id}`, {
          method: 'PUT',
          body: JSON.stringify(payload)
        });
        setNotice(`Updated project ${payload.projectCode ?? editing.projectCode}.`);
        await loadProjects();
        if (selectedDetail?.id === editing.id) await loadDetail(editing.id);
      }
      setEditing(null);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to save project.');
    } finally {
      setBusy(false);
    }
  }

  async function handleDeleteProject(p: ProjectListItem) {
    if (!window.confirm(`Archive project ${p.projectCode} — ${p.name}?`)) return;
    setBusy(true);
    setError(null);
    try {
      await apiRequest(`/api/projects/${p.id}`, { method: 'DELETE' });
      if (selectedDetail?.id === p.id) setSelectedDetail(null);
      setNotice(`Archived project ${p.projectCode}.`);
      await loadProjects();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to archive project.');
    } finally {
      setBusy(false);
    }
  }

  async function handleAddMilestone(e: FormEvent) {
    e.preventDefault();
    if (!selectedDetail || !msTitle.trim()) return;
    setBusy(true);
    setError(null);
    try {
      await apiRequest(`/api/projects/${selectedDetail.id}/milestones`, {
        method: 'POST',
        body: JSON.stringify({
          title: msTitle.trim(),
          description: null,
          dueDate: msDueDate || null,
          weightPercent: Number(msWeight || 0),
          completionPercent: 0,
          isCompleted: false
        })
      });
      setMsTitle('');
      setMsDueDate('');
      setMsWeight('');
      await Promise.all([loadDetail(selectedDetail.id), loadProjects()]);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to add milestone.');
    } finally {
      setBusy(false);
    }
  }

  async function handleToggleMilestone(m: ProjectMilestoneItem) {
    if (!selectedDetail) return;
    setBusy(true);
    setError(null);
    try {
      await apiRequest(`/api/projects/${selectedDetail.id}/milestones/${m.id}`, {
        method: 'PUT',
        body: JSON.stringify({
          title: m.title,
          description: m.description,
          dueDate: m.dueDate,
          weightPercent: m.weightPercent,
          completionPercent: !m.isCompleted ? 100 : 0,
          isCompleted: !m.isCompleted
        })
      });
      await Promise.all([loadDetail(selectedDetail.id), loadProjects()]);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to update milestone.');
    } finally {
      setBusy(false);
    }
  }

  async function handleDeleteMilestone(milestoneId: string) {
    if (!selectedDetail) return;
    setBusy(true);
    setError(null);
    try {
      await apiRequest(`/api/projects/${selectedDetail.id}/milestones/${milestoneId}`, { method: 'DELETE' });
      await Promise.all([loadDetail(selectedDetail.id), loadProjects()]);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to delete milestone.');
    } finally {
      setBusy(false);
    }
  }

  async function handleLinkSite() {
    if (!selectedDetail || !linkSiteId) return;
    setBusy(true);
    setError(null);
    try {
      await apiRequest(`/api/projects/${selectedDetail.id}/sites/${linkSiteId}`, { method: 'POST' });
      setLinkSiteId('');
      await Promise.all([loadDetail(selectedDetail.id), loadProjects(), refreshSites()]);
      setNotice('Site linked to project.');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to link site.');
    } finally {
      setBusy(false);
    }
  }

  async function handleAssignUser() {
    if (!selectedDetail || !assignUserId) return;
    setBusy(true);
    setError(null);
    try {
      await apiRequest(`/api/projects/${selectedDetail.id}/assignments`, {
        method: 'POST',
        body: JSON.stringify({ userId: assignUserId })
      });
      setAssignUserId('');
      await Promise.all([loadDetail(selectedDetail.id), loadProjects()]);
      setNotice('User assigned to project.');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to assign user.');
    } finally {
      setBusy(false);
    }
  }

  async function handleRemoveUser(userId: string) {
    if (!selectedDetail) return;
    setBusy(true);
    setError(null);
    try {
      await apiRequest(`/api/projects/${selectedDetail.id}/assignments/${userId}`, { method: 'DELETE' });
      await Promise.all([loadDetail(selectedDetail.id), loadProjects()]);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to remove user.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      <div className="page-header">
        <div>
          <h1>Projects</h1>
          <p>Create projects, track budgets, milestones, linked construction sites & team assignments</p>
        </div>
        {isManagement && (
          <button type="button" className="btn btn-primary" disabled={busy} onClick={openNew}>
            <Plus size={15} /> New Project
          </button>
        )}
      </div>

      {error && (
        <div className="alert alert-error">
          <span>{error}</span>
          <button type="button" className="btn btn-sm" onClick={() => setError(null)}>Dismiss</button>
        </div>
      )}
      {notice && (
        <div className="alert alert-ok">
          <span>{notice}</span>
          <button type="button" className="btn btn-sm" onClick={() => setNotice(null)}>OK</button>
        </div>
      )}

      <div className="card">
        <div style={{ display: 'flex', gap: 10, marginBottom: 14, flexWrap: 'wrap' }}>
          <div style={{ position: 'relative', flex: '1 1 240px' }}>
            <Search size={14} style={{ position: 'absolute', left: 10, top: 11, opacity: 0.5 }} />
            <input
              className="input"
              style={{ paddingLeft: 30 }}
              placeholder="Search code, name, or client..."
              value={search}
              onChange={(e) => setSearch(e.target.value)}
            />
          </div>
          <select className="select" style={{ width: 180 }} value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
            <option value="">All Statuses</option>
            {PROJECT_STATUSES.map((s) => (
              <option key={s.value} value={s.value}>{s.label}</option>
            ))}
          </select>
        </div>

        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th>Code</th>
                <th>Project / Client</th>
                <th>Status</th>
                <th className="num">Budget</th>
                <th className="num">Progress</th>
                <th className="num">Sites / Milestones</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              {loading ? (
                <tr><td colSpan={7} className="empty-state">Loading projects...</td></tr>
              ) : projects.length === 0 ? (
                <tr><td colSpan={7} className="empty-state">No projects yet. Click New Project to create one.</td></tr>
              ) : projects.map((p) => (
                <tr key={p.id}>
                  <td className="mono">{p.projectCode}</td>
                  <td>
                    <strong>{p.name}</strong>
                    <div className="kpi-sub">{[p.clientName, p.location].filter(Boolean).join(' · ') || '—'}</div>
                  </td>
                  <td><span className={statusBadgeClass(p.status)}>{p.status}</span></td>
                  <td className="num">{formatMoney(p.approvedBudget)}</td>
                  <td className="num">{p.completionPercent}%</td>
                  <td className="num">
                    {p.siteCount} site{p.siteCount === 1 ? '' : 's'} · {p.completedMilestoneCount}/{p.milestoneCount} ms
                  </td>
                  <td>
                    <div className="btn-group">
                      <button type="button" className="btn btn-sm" onClick={() => void loadDetail(p.id)}>
                        Manage
                      </button>
                      {isManagement && (
                        <button type="button" className="btn btn-sm" onClick={() => openEdit(p)}>
                          <Pencil size={13} /> Edit
                        </button>
                      )}
                      {isOwner && (
                        <button type="button" className="btn btn-sm btn-danger" onClick={() => void handleDeleteProject(p)}>
                          <Trash2 size={13} />
                        </button>
                      )}
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {selectedDetail && (
        <div className="card">
          <div className="card-header">
            <div>
              <h3>{selectedDetail.projectCode} — {selectedDetail.name}</h3>
              <div className="kpi-sub">
                {selectedDetail.address || selectedDetail.location || 'No address recorded'} · Client: {selectedDetail.clientName || '—'} {selectedDetail.clientContactPhone ? `(${selectedDetail.clientContactPhone})` : ''} · Progress: <strong>{selectedDetail.completionPercent}%</strong>
              </div>
            </div>
            <button type="button" className="btn btn-sm" onClick={() => setSelectedDetail(null)}>
              <X size={14} /> Close
            </button>
          </div>

          <div className="two-col">
            <div>
              <h4>Milestones ({selectedDetail.milestones.length})</h4>
              {selectedDetail.milestones.length === 0 ? (
                <div className="kpi-sub" style={{ marginBottom: 10 }}>No milestones added yet.</div>
              ) : (
                <div className="table-wrap" style={{ marginBottom: 10 }}>
                  <table className="table">
                    <thead>
                      <tr>
                        <th>Milestone</th>
                        <th>Due</th>
                        <th className="num">Wt %</th>
                        <th>Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      {selectedDetail.milestones.map((m) => (
                        <tr key={m.id}>
                          <td>
                            <span style={{ textDecoration: m.isCompleted ? 'line-through' : 'none' }}>{m.title}</span>
                          </td>
                          <td>{m.dueDate ?? '—'}</td>
                          <td className="num">{m.weightPercent}%</td>
                          <td>
                            {isManagement && (
                              <div className="btn-group">
                                <button
                                  type="button"
                                  className={`btn btn-sm ${m.isCompleted ? '' : 'btn-success'}`}
                                  disabled={busy}
                                  onClick={() => void handleToggleMilestone(m)}
                                >
                                  <CheckCircle2 size={13} /> {m.isCompleted ? 'Reopen' : 'Done'}
                                </button>
                                <button
                                  type="button"
                                  className="btn btn-sm btn-danger"
                                  disabled={busy}
                                  onClick={() => void handleDeleteMilestone(m.id)}
                                >
                                  <Trash2 size={13} />
                                </button>
                              </div>
                            )}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}

              {isManagement && (
                <form onSubmit={handleAddMilestone} style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                  <input className="input" style={{ flex: '1 1 160px' }} placeholder="Milestone title" value={msTitle} onChange={(e) => setMsTitle(e.target.value)} required />
                  <input type="date" className="input" style={{ width: 145 }} value={msDueDate} onChange={(e) => setMsDueDate(e.target.value)} />
                  <input
                    type="number"
                    step="0.01"
                    min="0"
                    max="100"
                    className="input"
                    style={{ width: 90 }}
                    placeholder="Wt %"
                    title="Milestone weight % (0–100)"
                    value={msWeight}
                    onChange={(e) => setMsWeight(e.target.value)}
                  />
                  <button type="submit" className="btn btn-primary btn-sm" disabled={busy}>
                    <Plus size={13} /> Add
                  </button>
                </form>
              )}
            </div>

            <div>
              <h4>Linked Sites ({selectedDetail.sites.length})</h4>
              <div style={{ marginBottom: 12 }}>
                {selectedDetail.sites.length === 0 ? (
                  <div className="kpi-sub">No sites linked yet.</div>
                ) : (
                  <div className="btn-group" style={{ flexWrap: 'wrap', marginBottom: 8 }}>
                    {selectedDetail.sites.map((s) => (
                      <span className="badge badge-neutral" key={s.id}>{s.siteCode} — {s.name}</span>
                    ))}
                  </div>
                )}
                {isManagement && sites.length > 0 && (
                  <div style={{ display: 'flex', gap: 8, marginTop: 10 }}>
                    <select className="select" value={linkSiteId} onChange={(e) => setLinkSiteId(e.target.value)}>
                      <option value="">Select site to link...</option>
                      {sites
                        .filter((s) => !selectedDetail.sites.some((ls) => ls.id === s.id))
                        .map((s) => (
                          <option key={s.id} value={s.id}>{s.siteCode} — {s.name}</option>
                        ))}
                    </select>
                    <button type="button" className="btn btn-sm btn-primary" disabled={busy || !linkSiteId} onClick={() => void handleLinkSite()}>
                      Link
                    </button>
                  </div>
                )}
              </div>

              <h4>Assigned Team ({selectedDetail.assignments.length})</h4>
              {selectedDetail.assignments.length === 0 ? (
                <div className="kpi-sub">No users assigned yet.</div>
              ) : (
                <div className="table-wrap" style={{ marginBottom: 8 }}>
                  <table className="table">
                    <tbody>
                      {selectedDetail.assignments.map((a) => (
                        <tr key={a.userId}>
                          <td><strong>{a.fullName}</strong> ({a.employeeCode})</td>
                          <td><span className="badge badge-neutral">{a.role}</span></td>
                          <td>
                            {isOwner && (
                              <button type="button" className="btn btn-sm btn-danger" disabled={busy} onClick={() => void handleRemoveUser(a.userId)}>
                                Remove
                              </button>
                            )}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
              {isOwner && users.length > 0 && (
                <div style={{ display: 'flex', gap: 8, marginTop: 10 }}>
                  <select className="select" value={assignUserId} onChange={(e) => setAssignUserId(e.target.value)}>
                    <option value="">Select user to assign...</option>
                    {users
                      .filter((u) => !selectedDetail.assignments.some((a) => a.userId === u.id))
                      .map((u) => (
                        <option key={u.id} value={u.id}>{u.fullName} ({u.role})</option>
                      ))}
                  </select>
                  <button type="button" className="btn btn-sm btn-primary" disabled={busy || !assignUserId} onClick={() => void handleAssignUser()}>
                    Assign
                  </button>
                </div>
              )}
            </div>
          </div>
        </div>
      )}

      {editing && (
        <div className="modal-backdrop">
          <div className="modal-card" style={{ maxWidth: 820 }}>
            <div className="card-header">
              <h3>{editing === 'new' ? 'Create Project' : `Edit Project — ${editing.projectCode}`}</h3>
              <button type="button" className="btn btn-sm" onClick={() => setEditing(null)} disabled={busy}>
                <X size={15} />
              </button>
            </div>
            <form onSubmit={handleSaveProject}>
              <div className="form-grid">
                <div className="field">
                  <label>Project Code (blank = auto PRJ-YYYY-NNN)</label>
                  <input className="input" maxLength={32} value={projectCode} onChange={(e) => setProjectCode(e.target.value)} placeholder="Auto-generated" />
                </div>
                <div className="field">
                  <label>Project Name *</label>
                  <input className="input" maxLength={160} value={name} onChange={(e) => setName(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Status</label>
                  <select className="select" value={status} onChange={(e) => setStatus(Number(e.target.value))}>
                    {PROJECT_STATUSES.map((s) => (
                      <option key={s.value} value={s.value}>{s.label}</option>
                    ))}
                  </select>
                </div>
                <div className="field">
                  <label>Approved Budget *</label>
                  <input className="input" type="number" step="0.01" min="0" value={approvedBudget} onChange={(e) => setApprovedBudget(e.target.value)} required />
                </div>
                <div className="field">
                  <label>
                    Completion %{' '}
                    {editing !== 'new' && editing.milestoneCount > 0
                      ? '(auto-calculated from milestones)'
                      : '(0–100)'}
                  </label>
                  <input
                    className="input"
                    type="number"
                    step="0.01"
                    min="0"
                    max="100"
                    value={completionPercent}
                    onChange={(e) => setCompletionPercent(e.target.value)}
                    disabled={editing !== 'new' && editing.milestoneCount > 0}
                  />
                </div>
                <div className="field">
                  <label>Client Name</label>
                  <input className="input" value={clientName} onChange={(e) => setClientName(e.target.value)} />
                </div>
                <div className="field">
                  <label>Client Contact / WhatsApp No.</label>
                  <input className="input" type="tel" maxLength={25} value={clientContactPhone} onChange={(e) => setClientContactPhone(e.target.value)} />
                </div>
                <div className="field">
                  <label>Client Email</label>
                  <input className="input" type="email" value={clientEmail} onChange={(e) => setClientEmail(e.target.value)} />
                </div>
                <div className="field">
                  <label>Location / City</label>
                  <input className="input" value={location} onChange={(e) => setLocation(e.target.value)} />
                </div>
                <div className="field">
                  <label>Start Date</label>
                  <input className="input" type="date" value={startDate} onChange={(e) => setStartDate(e.target.value)} />
                </div>
                <div className="field">
                  <label>Target End Date</label>
                  <input className="input" type="date" value={targetEndDate} onChange={(e) => setTargetEndDate(e.target.value)} />
                </div>
              </div>
              <div className="field">
                <label>Full Address</label>
                <input className="input" maxLength={400} value={address} onChange={(e) => setAddress(e.target.value)} />
              </div>
              <div className="field">
                <label>Description</label>
                <textarea className="textarea" maxLength={1000} value={description} onChange={(e) => setDescription(e.target.value)} />
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setEditing(null)} disabled={busy}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>
                  {busy ? 'Saving...' : editing === 'new' ? 'Create Project' : 'Save Changes'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </>
  );
}