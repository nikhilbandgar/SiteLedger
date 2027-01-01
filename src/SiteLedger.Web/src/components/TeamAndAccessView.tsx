import { useCallback, useEffect, useState, type FormEvent } from 'react';
import {
  Building2,
  KeyRound,
  Plus,
  RefreshCw,
  Save,
  Shield,
  Trash2,
  UserPlus,
  Users,
  X
} from 'lucide-react';
import { apiRequest } from '../api';
import { useAuth } from '../AuthContext';
import { shortDateTime, statusBadgeClass } from '../format';
import {
  USER_ROLES,
  type CompanySettings,
  type SiteDetailItem,
  type UserAccountItem
} from '../types';

// Align these paths with your AuthEndpoints.cs / UserEndpoints.cs if they differ.
// Site assignments (/api/sites/{id}/assignments) and /api/company/settings are already built in SiteEndpoints.cs.
const USER_ADMIN_API = {
  list: '/api/auth/users',
  create: '/api/auth/users',
  setStatus: (userId: string) => `/api/auth/users/${userId}/status`,
  resetPassword: (userId: string) => `/api/auth/users/${userId}/reset-password`
} as const;

type AdminTab = 'team' | 'sites' | 'settings';

function isAllSiteRole(roleKey: string): boolean {
  return roleKey === 'Owner' || roleKey === 'Accountant';
}

function roleLabel(roleKey: string): string {
  return USER_ROLES.find((r) => r.key === roleKey)?.label ?? roleKey;
}

export function TeamAndAccessView() {
  const { session, sites } = useAuth();
  const currentUserId = session?.user.id;
  const isOwner = session?.user.role === 'Owner';

  const [tab, setTab] = useState<AdminTab>('team');
  const [users, setUsers] = useState<UserAccountItem[]>([]);
  const [usersApiError, setUsersApiError] = useState<string | null>(null);
  const [siteDetails, setSiteDetails] = useState<Record<string, SiteDetailItem>>({});
  const [selectedMatrixSiteId, setSelectedMatrixSiteId] = useState('');
  const [search, setSearch] = useState('');
  const [roleFilter, setRoleFilter] = useState('ALL');
  const [loading, setLoading] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // Create User modal
  const [showCreateUser, setShowCreateUser] = useState(false);
  const [uEmpCode, setUEmpCode] = useState('');
  const [uFullName, setUFullName] = useState('');
  const [uEmail, setUEmail] = useState('');
  const [uPhone, setUPhone] = useState('');
  const [uRole, setURole] = useState<number>(3); // Default: SiteEngineer
  const [uPassword, setUPassword] = useState('');
  const [uConfirmPassword, setUConfirmPassword] = useState('');
  const [uSiteIds, setUSiteIds] = useState<string[]>([]);

  // Manage User's Sites modal
  const [assignTargetUser, setAssignTargetUser] = useState<UserAccountItem | null>(null);
  const [targetSiteIds, setTargetSiteIds] = useState<string[]>([]);

  // Reset Password modal
  const [resetTargetUser, setResetTargetUser] = useState<UserAccountItem | null>(null);
  const [newPassword, setNewPassword] = useState('');
  const [confirmNewPassword, setConfirmNewPassword] = useState('');

  // Quick assign on Site Assignments tab
  const [quickAssignUserId, setQuickAssignUserId] = useState('');
  const [manualUserId, setManualUserId] = useState('');

  // Company Settings form
  const [csDisplayName, setCsDisplayName] = useState('');
  const [csTaxNo, setCsTaxNo] = useState('');
  const [csAddress, setCsAddress] = useState('');
  const [csPhone, setCsPhone] = useState('');
  const [csCurrency, setCsCurrency] = useState('INR');
  const [csRetention, setCsRetention] = useState('5');
  const [csTds, setCsTds] = useState('1');
  const [csUpdatedAt, setCsUpdatedAt] = useState<string | null>(null);
  const [csLoaded, setCsLoaded] = useState(false);

  const loadSiteDetails = useCallback(async () => {
    if (sites.length === 0) {
      setSiteDetails({});
      return;
    }
    const results = await Promise.all(
      sites.map((s) => apiRequest<SiteDetailItem>(`/api/sites/${s.id}`))
    );
    const map: Record<string, SiteDetailItem> = {};
    for (const detail of results) {
      map[detail.id] = detail;
    }
    setSiteDetails(map);
    setSelectedMatrixSiteId((prev) => (prev && map[prev] ? prev : sites[0].id));
  }, [sites]);

  const loadUsers = useCallback(async () => {
    try {
      const list = await apiRequest<UserAccountItem[]>(USER_ADMIN_API.list);
      setUsers(list);
      setUsersApiError(null);
    } catch (err) {
      setUsers([]);
      setUsersApiError(
        err instanceof Error
          ? err.message
          : `Could not reach ${USER_ADMIN_API.list}. Wire your user-management endpoints to enable user listing and creation.`
      );
    }
  }, []);

  const loadSettings = useCallback(async () => {
    try {
      const settings = await apiRequest<CompanySettings>('/api/company/settings');
      setCsDisplayName(settings.displayName ?? '');
      setCsTaxNo(settings.taxRegistrationNumber ?? '');
      setCsAddress(settings.address ?? '');
      setCsPhone(settings.contactPhone ?? '');
      setCsCurrency(settings.currencyCode ?? 'INR');
      setCsRetention(String(settings.defaultRetentionPercent ?? 5));
      setCsTds(String(settings.defaultTdsPercent ?? 1));
      setCsUpdatedAt(settings.updatedAtUtc ?? null);
      setCsLoaded(true);
    } catch (err) {
      setCsLoaded(false);
      setError(err instanceof Error ? err.message : 'Failed to load company settings.');
    }
  }, []);

  const loadAll = useCallback(async () => {
    if (!isOwner) return;
    setLoading(true);
    setError(null);
    try {
      await Promise.all([loadSiteDetails(), loadUsers(), loadSettings()]);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load admin data.');
    } finally {
      setLoading(false);
    }
  }, [isOwner, loadSiteDetails, loadUsers, loadSettings]);

  useEffect(() => {
    void loadAll();
  }, [loadAll]);

  if (!isOwner) {
    return (
      <div className="alert alert-error">
        <Shield size={16} />
        <span>Owner access is required to manage users, site assignments, and company settings.</span>
      </div>
    );
  }

  function getUserSiteIds(userId: string): string[] {
    return Object.values(siteDetails)
      .filter((s) => s.assignedUsers.some((u) => u.userId === userId))
      .map((s) => s.id);
  }

  function toggleId(list: string[], id: string): string[] {
    return list.includes(id) ? list.filter((x) => x !== id) : [...list, id];
  }

  function openCreateUserModal() {
    setError(null);
    setNotice(null);
    setUEmpCode('');
    setUFullName('');
    setUEmail('');
    setUPhone('');
    setURole(3);
    setUPassword('');
    setUConfirmPassword('');
    setUSiteIds(selectedMatrixSiteId ? [selectedMatrixSiteId] : []);
    setShowCreateUser(true);
  }

  async function handleCreateUser(e: FormEvent) {
    e.preventDefault();
    if (uPassword.length < 8) {
      setError('Password must be at least 8 characters.');
      return;
    }
    if (uPassword !== uConfirmPassword) {
      setError('Password and Confirm Password do not match.');
      return;
    }

    const selectedRole = USER_ROLES.find((r) => r.value === uRole);
    const assignSites = selectedRole && isAllSiteRole(selectedRole.key) ? [] : uSiteIds;

    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const created = await apiRequest<{ id: string; employeeCode?: string }>(
        USER_ADMIN_API.create,
        {
          method: 'POST',
          body: JSON.stringify({
            employeeCode: uEmpCode.trim().toUpperCase(),
            fullName: uFullName.trim(),
            email: uEmail.trim() || null,
            mobile: uPhone.trim() || null,
            role: uRole,
            password: uPassword
          })
        }
      );

      const failedSites: string[] = [];
      for (const siteId of assignSites) {
        try {
          await apiRequest(`/api/sites/${siteId}/assignments`, {
            method: 'POST',
            body: JSON.stringify({ userId: created.id })
          });
        } catch {
          failedSites.push(siteDetails[siteId]?.siteCode ?? siteId);
        }
      }

      setShowCreateUser(false);
      await Promise.all([loadUsers(), loadSiteDetails()]);

      if (failedSites.length > 0) {
        setError(
          `Created ${created.employeeCode ?? uEmpCode.trim().toUpperCase()}, but failed to assign: ${failedSites.join(', ')}. Assign them under Site Assignments.`
        );
      } else {
        const siteMsg = assignSites.length > 0 ? ` and assigned to ${assignSites.length} site(s)` : '';
        setNotice(`Created ${created.employeeCode ?? uEmpCode.trim().toUpperCase()}${siteMsg}.`);
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to create user.');
    } finally {
      setBusy(false);
    }
  }

  async function handleToggleUserStatus(user: UserAccountItem) {
    const nextState = !user.isActive;
    const actionLabel = nextState ? 'reactivate' : 'deactivate';
    if (!window.confirm(`${nextState ? 'Reactivate' : 'Deactivate'} ${user.fullName} (${user.employeeCode})?`)) {
      return;
    }

    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      await apiRequest(USER_ADMIN_API.setStatus(user.id), {
        method: 'PATCH',
        body: JSON.stringify({ isActive: nextState })
      });
      await loadUsers();
      setNotice(`Account ${user.employeeCode} ${nextState ? 'activated' : 'deactivated'}.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : `Could not ${actionLabel} user.`);
    } finally {
      setBusy(false);
    }
  }

  async function handleResetPassword(e: FormEvent) {
    e.preventDefault();
    if (!resetTargetUser) return;
    if (newPassword.length < 8) {
      setError('New password must be at least 8 characters.');
      return;
    }
    if (newPassword !== confirmNewPassword) {
      setError('Passwords do not match.');
      return;
    }

    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      await apiRequest(USER_ADMIN_API.resetPassword(resetTargetUser.id), {
        method: 'POST',
        body: JSON.stringify({ newPassword })
      });
      setNotice(`Password reset for ${resetTargetUser.employeeCode}.`);
      setResetTargetUser(null);
      setNewPassword('');
      setConfirmNewPassword('');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not reset password.');
    } finally {
      setBusy(false);
    }
  }

  function openAssignSitesModal(user: UserAccountItem) {
    setError(null);
    setNotice(null);
    setTargetSiteIds(getUserSiteIds(user.id));
    setAssignTargetUser(user);
  }

  async function handleSaveUserSites(e: FormEvent) {
    e.preventDefault();
    if (!assignTargetUser) return;

    const currentIds = getUserSiteIds(assignTargetUser.id);
    const toAdd = targetSiteIds.filter((id) => !currentIds.includes(id));
    const toRemove = currentIds.filter((id) => !targetSiteIds.includes(id));

    if (toAdd.length === 0 && toRemove.length === 0) {
      setAssignTargetUser(null);
      return;
    }

    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      await Promise.all([
        ...toAdd.map((siteId) =>
          apiRequest(`/api/sites/${siteId}/assignments`, {
            method: 'POST',
            body: JSON.stringify({ userId: assignTargetUser.id })
          })
        ),
        ...toRemove.map((siteId) =>
          apiRequest(`/api/sites/${siteId}/assignments/${assignTargetUser.id}`, {
            method: 'DELETE'
          })
        )
      ]);
      await loadSiteDetails();
      setAssignTargetUser(null);
      setNotice(`Updated site access for ${assignTargetUser.employeeCode} (+${toAdd.length} / -${toRemove.length}).`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to update site assignments.');
    } finally {
      setBusy(false);
    }
  }

  async function handleQuickAssign(e: FormEvent) {
    e.preventDefault();
    const userIdToAssign = (quickAssignUserId || manualUserId).trim();
    if (!selectedMatrixSiteId || !userIdToAssign) return;

    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      await apiRequest(`/api/sites/${selectedMatrixSiteId}/assignments`, {
        method: 'POST',
        body: JSON.stringify({ userId: userIdToAssign })
      });
      setQuickAssignUserId('');
      setManualUserId('');
      await loadSiteDetails();
      setNotice(`Assigned user to ${siteDetails[selectedMatrixSiteId]?.siteCode ?? 'site'}.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to assign user to site.');
    } finally {
      setBusy(false);
    }
  }

  async function handleUnassign(siteId: string, userId: string, empCode: string) {
    const code = siteDetails[siteId]?.siteCode ?? 'site';
    if (!window.confirm(`Remove ${empCode} from ${code}?`)) return;

    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      await apiRequest(`/api/sites/${siteId}/assignments/${userId}`, {
        method: 'DELETE'
      });
      await loadSiteDetails();
      setNotice(`Removed ${empCode} from ${code}.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to remove assignment.');
    } finally {
      setBusy(false);
    }
  }

  async function handleSaveSettings(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const updated = await apiRequest<CompanySettings>('/api/company/settings', {
        method: 'PUT',
        body: JSON.stringify({
          displayName: csDisplayName.trim(),
          taxRegistrationNumber: csTaxNo.trim() || null,
          address: csAddress.trim() || null,
          contactPhone: csPhone.trim() || null,
          currencyCode: csCurrency.trim().toUpperCase() || 'INR',
          defaultRetentionPercent: Math.min(25, Math.max(0, Number(csRetention || 0))),
          defaultTdsPercent: Math.min(20, Math.max(0, Number(csTds || 0)))
        })
      });
      setCsCurrency(updated.currencyCode);
      setCsRetention(String(updated.defaultRetentionPercent));
      setCsTds(String(updated.defaultTdsPercent));
      setCsUpdatedAt(updated.updatedAtUtc ?? null);
      setNotice('Company settings saved.');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to save company settings.');
    } finally {
      setBusy(false);
    }
  }

  const selectedSiteDetail = selectedMatrixSiteId ? siteDetails[selectedMatrixSiteId] : undefined;
  const activeModalRole = USER_ROLES.find((r) => r.value === uRole);

  const unassignedActiveUsers = users.filter(
    (u) =>
      u.isActive &&
      !isAllSiteRole(u.role) &&
      !(selectedSiteDetail?.assignedUsers.some((a) => a.userId === u.id) ?? false)
  );

  const filteredUsers = users.filter((u) => {
    if (roleFilter !== 'ALL' && u.role !== roleFilter) return false;
    const q = search.trim().toLowerCase();
    if (!q) return true;
    return (
      u.employeeCode.toLowerCase().includes(q) ||
      u.fullName.toLowerCase().includes(q) ||
      (u.email ?? '').toLowerCase().includes(q) ||
      (u.mobile ?? '').toLowerCase().includes(q)
    );
  });

  const totalAssignments = Object.values(siteDetails).reduce(
    (sum, s) => sum + s.assignedUsers.length,
    0
  );

  return (
    <>
      <div className="page-header">
        <div>
          <h1>Team, Site Access & Settings</h1>
          <p>{session?.company.name} ({session?.company.companyCode}) · Create users, assign site access & configure defaults</p>
        </div>
        <div className="btn-group">
          <button type="button" className="btn" disabled={loading || busy} onClick={() => void loadAll()}>
            <RefreshCw size={15} /> Refresh
          </button>
          <button type="button" className="btn btn-primary" disabled={busy} onClick={openCreateUserModal}>
            <UserPlus size={15} /> New User
          </button>
        </div>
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

      <div className="kpi-grid">
        <div className="kpi-card">
          <div className="kpi-label">Active Users</div>
          <div className="kpi-value">{usersApiError ? '—' : users.filter((u) => u.isActive).length}</div>
          <div className="kpi-sub">{usersApiError ? 'User list API pending' : `${users.length} total accounts`}</div>
        </div>
        <div className="kpi-card">
          <div className="kpi-label">Active Sites</div>
          <div className="kpi-value">{sites.length}</div>
          <div className="kpi-sub">Manage via + Sites in top bar</div>
        </div>
        <div className="kpi-card">
          <div className="kpi-label">User–Site Assignments</div>
          <div className="kpi-value">{totalAssignments}</div>
          <div className="kpi-sub">Owners & Accountants see all sites</div>
        </div>
        <div className="kpi-card">
          <div className="kpi-label">Default Ret / TDS</div>
          <div className="kpi-value">{csLoaded ? `${csRetention}% / ${csTds}%` : '—'}</div>
          <div className="kpi-sub">Currency: {csCurrency}</div>
        </div>
      </div>

      <div className="card">
        <div className="tabs" style={{ marginBottom: 14 }}>
          <button type="button" className={`tab-btn ${tab === 'team' ? 'active' : ''}`} onClick={() => setTab('team')}>
            <Users size={14} style={{ marginRight: 6, verticalAlign: 'middle' }} />
            Team & Users ({users.length})
          </button>
          <button type="button" className={`tab-btn ${tab === 'sites' ? 'active' : ''}`} onClick={() => setTab('sites')}>
            <Building2 size={14} style={{ marginRight: 6, verticalAlign: 'middle' }} />
            Site Assignments ({totalAssignments})
          </button>
          <button type="button" className={`tab-btn ${tab === 'settings' ? 'active' : ''}`} onClick={() => setTab('settings')}>
            <Shield size={14} style={{ marginRight: 6, verticalAlign: 'middle' }} />
            Company Settings
          </button>
        </div>

        {/* TAB 1: TEAM & USERS */}
        {tab === 'team' && (
          <>
            {usersApiError && (
              <div className="alert alert-warn" style={{ marginBottom: 12 }}>
                <div>
                  <strong>User management endpoint needed:</strong> {usersApiError}
                  <div className="kpi-sub" style={{ marginTop: 4 }}>
                    Map <code>GET/POST /api/users</code>, <code>PATCH /api/users/&#123;id&#125;/status</code>, and{' '}
                    <code>POST /api/users/&#123;id&#125;/reset-password</code> (or update <code>USER_ADMIN_API</code> in{' '}
                    <code>TeamAndAccessView.tsx</code>). Meanwhile, <strong>Site Assignments</strong> and{' '}
                    <strong>Company Settings</strong> already work live.
                  </div>
                </div>
              </div>
            )}

            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 10, marginBottom: 12, flexWrap: 'wrap' }}>
              <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', flex: 1 }}>
                <input
                  className="input"
                  style={{ maxWidth: 260 }}
                  value={search}
                  onChange={(e) => setSearch(e.target.value)}
                  placeholder="Search code, name, email, phone..."
                />
                <select
                  className="select"
                  style={{ maxWidth: 220 }}
                  value={roleFilter}
                  onChange={(e) => setRoleFilter(e.target.value)}
                >
                  <option value="ALL">All Roles</option>
                  {USER_ROLES.map((r) => (
                    <option key={r.key} value={r.key}>{r.label}</option>
                  ))}
                </select>
              </div>
              <button type="button" className="btn btn-primary btn-sm" onClick={openCreateUserModal} disabled={busy}>
                <Plus size={14} /> New User
              </button>
            </div>

            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th>Employee Code</th>
                    <th>Name & Contact</th>
                    <th>Role</th>
                    <th>Assigned Sites</th>
                    <th>Status</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {loading ? (
                    <tr><td colSpan={6} className="empty-state">Loading users...</td></tr>
                  ) : filteredUsers.length === 0 ? (
                    <tr>
                      <td colSpan={6} className="empty-state">
                        {usersApiError ? 'No users loaded until the /api/users endpoint is wired.' : 'No matching users found.'}
                      </td>
                    </tr>
                  ) : (
                    filteredUsers.map((u) => {
                      const assignedCodes = getUserSiteIds(u.id)
                        .map((id) => siteDetails[id]?.siteCode)
                        .filter(Boolean);
                      const allSites = isAllSiteRole(u.role);
                      const isSelf = u.id === currentUserId;
                      return (
                        <tr key={u.id}>
                          <td className="mono">{u.employeeCode}</td>
                          <td>
                            <strong>{u.fullName}</strong>
                            <div className="kpi-sub">
                              {[u.email, u.mobile].filter(Boolean).join(' · ') || '—'}
                            </div>
                          </td>
                          <td><span className="badge badge-neutral">{roleLabel(u.role)}</span></td>
                          <td>
                            {allSites ? (
                              <span className="kpi-sub">All sites (role default)</span>
                            ) : assignedCodes.length > 0 ? (
                              <div style={{ display: 'flex', gap: 4, flexWrap: 'wrap' }}>
                                {assignedCodes.map((code) => (
                                  <span key={code} className="badge badge-neutral mono">{code}</span>
                                ))}
                              </div>
                            ) : (
                              <span className="kpi-sub">Unassigned</span>
                            )}
                          </td>
                          <td>
                            <span className={u.isActive ? 'badge badge-ok' : 'badge badge-neutral'}>
                              {u.isActive ? 'Active' : 'Inactive'}
                            </span>
                          </td>
                          <td>
                            <div className="btn-group">
                              {!allSites && (
                                <button type="button" className="btn btn-sm" disabled={busy} onClick={() => openAssignSitesModal(u)}>
                                  <Building2 size={13} /> Sites
                                </button>
                              )}
                              <button
                                type="button"
                                className="btn btn-sm"
                                disabled={busy}
                                title="Reset password"
                                onClick={() => {
                                  setError(null);
                                  setNewPassword('');
                                  setConfirmNewPassword('');
                                  setResetTargetUser(u);
                                }}
                              >
                                <KeyRound size={13} />
                              </button>
                              <button
                                type="button"
                                className={u.isActive ? 'btn btn-sm btn-danger' : 'btn btn-sm btn-success'}
                                disabled={busy || isSelf}
                                title={isSelf ? 'Cannot deactivate your own account' : undefined}
                                onClick={() => void handleToggleUserStatus(u)}
                              >
                                {u.isActive ? 'Deactivate' : 'Activate'}
                              </button>
                            </div>
                          </td>
                        </tr>
                      );
                    })
                  )}
                </tbody>
              </table>
            </div>
          </>
        )}

        {/* TAB 2: SITE ASSIGNMENTS (100% live via SiteEndpoints.cs) */}
        {tab === 'sites' && (
          <>
            {sites.length === 0 ? (
              <div className="empty-state">No sites exist yet. Click <strong>+ Sites</strong> in the top bar to create one.</div>
            ) : (
              <>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 12, marginBottom: 14, flexWrap: 'wrap' }}>
                  <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                    <label htmlFor="matrix-site" style={{ fontSize: 13, fontWeight: 600 }}>Site:</label>
                    <select
                      id="matrix-site"
                      className="select"
                      style={{ minWidth: 280 }}
                      value={selectedMatrixSiteId}
                      onChange={(e) => {
                        setSelectedMatrixSiteId(e.target.value);
                        setQuickAssignUserId('');
                      }}
                    >
                      {sites.map((s) => (
                        <option key={s.id} value={s.id}>
                          {s.siteCode} — {s.name}
                        </option>
                      ))}
                    </select>
                    {selectedSiteDetail && (
                      <span className={statusBadgeClass(selectedSiteDetail.status)}>
                        {selectedSiteDetail.status}
                      </span>
                    )}
                  </div>
                  <span className="kpi-sub">
                    <strong>Owner</strong> and <strong>Accountant</strong> automatically see all sites.
                  </span>
                </div>

                <form
                  onSubmit={handleQuickAssign}
                  style={{
                    border: '1px solid var(--border-light)',
                    borderRadius: 8,
                    padding: 12,
                    marginBottom: 14,
                    display: 'flex',
                    gap: 10,
                    alignItems: 'flex-end',
                    flexWrap: 'wrap'
                  }}
                >
                  {users.length > 0 ? (
                    <div className="field" style={{ flex: 1, minWidth: 260, marginBottom: 0 }}>
                      <label>Assign User to {selectedSiteDetail?.siteCode}</label>
                      <select
                        className="select"
                        value={quickAssignUserId}
                        onChange={(e) => setQuickAssignUserId(e.target.value)}
                        required
                      >
                        <option value="">Select user...</option>
                        {unassignedActiveUsers.map((u) => (
                          <option key={u.id} value={u.id}>
                            {u.employeeCode} — {u.fullName} ({roleLabel(u.role)})
                          </option>
                        ))}
                      </select>
                    </div>
                  ) : (
                    <div className="field" style={{ flex: 1, minWidth: 280, marginBottom: 0 }}>
                      <label>Assign by User ID (GUID)</label>
                      <input
                        className="input mono"
                        value={manualUserId}
                        onChange={(e) => setManualUserId(e.target.value)}
                        placeholder="Paste user GUID from PostgreSQL users table"
                        required
                      />
                    </div>
                  )}
                  <button
                    type="submit"
                    className="btn btn-primary"
                    disabled={busy || !(quickAssignUserId || manualUserId.trim())}
                  >
                    <Plus size={14} /> Assign to Site
                  </button>
                </form>

                <div className="table-wrap">
                  <table className="table">
                    <thead>
                      <tr>
                        <th>Employee Code</th>
                        <th>Full Name</th>
                        <th>Role</th>
                        <th>Action</th>
                      </tr>
                    </thead>
                    <tbody>
                      {!selectedSiteDetail || selectedSiteDetail.assignedUsers.length === 0 ? (
                        <tr>
                          <td colSpan={4} className="empty-state">
                            No users explicitly assigned to this site yet.
                          </td>
                        </tr>
                      ) : (
                        selectedSiteDetail.assignedUsers.map((a) => (
                          <tr key={a.userId}>
                            <td className="mono">{a.employeeCode}</td>
                            <td><strong>{a.fullName}</strong></td>
                            <td><span className="badge badge-neutral">{roleLabel(a.role)}</span></td>
                            <td>
                              <button
                                type="button"
                                className="btn btn-sm btn-danger"
                                disabled={busy}
                                onClick={() => void handleUnassign(selectedSiteDetail.id, a.userId, a.employeeCode)}
                              >
                                <Trash2 size={13} /> Unassign
                              </button>
                            </td>
                          </tr>
                        ))
                      )}
                    </tbody>
                  </table>
                </div>
              </>
            )}
          </>
        )}

        {/* TAB 3: COMPANY SETTINGS (100% live via SiteEndpoints.cs) */}
        {tab === 'settings' && (
          <form onSubmit={handleSaveSettings} style={{ maxWidth: 720 }}>
            <div className="form-grid">
              <div className="field">
                <label>Display Name *</label>
                <input
                  className="input"
                  value={csDisplayName}
                  onChange={(e) => setCsDisplayName(e.target.value)}
                  required
                />
              </div>
              <div className="field">
                <label>Currency Code *</label>
                <input
                  className="input mono"
                  maxLength={3}
                  value={csCurrency}
                  onChange={(e) => setCsCurrency(e.target.value.toUpperCase())}
                  placeholder="INR"
                  required
                />
              </div>
              <div className="field">
                <label>GST / Tax Registration #</label>
                <input
                  className="input mono"
                  value={csTaxNo}
                  onChange={(e) => setCsTaxNo(e.target.value)}
                />
              </div>
              <div className="field">
                <label>Contact Phone</label>
                <input
                  className="input"
                  value={csPhone}
                  onChange={(e) => setCsPhone(e.target.value)}
                />
              </div>
              <div className="field">
                <label>Default Retention % (0–25) *</label>
                <input
                  className="input"
                  type="number"
                  step="0.01"
                  min="0"
                  max="25"
                  value={csRetention}
                  onChange={(e) => setCsRetention(e.target.value)}
                  required
                />
              </div>
              <div className="field">
                <label>Default TDS % (0–20) *</label>
                <input
                  className="input"
                  type="number"
                  step="0.01"
                  min="0"
                  max="20"
                  value={csTds}
                  onChange={(e) => setCsTds(e.target.value)}
                  required
                />
              </div>
            </div>
            <div className="field">
              <label>Registered Office Address</label>
              <textarea
                className="textarea"
                value={csAddress}
                onChange={(e) => setCsAddress(e.target.value)}
              />
            </div>
            {csUpdatedAt && (
              <div className="kpi-sub" style={{ marginBottom: 10 }}>
                Last updated: {shortDateTime(csUpdatedAt)}
              </div>
            )}
            <div className="form-actions" style={{ justifyContent: 'flex-start' }}>
              <button type="submit" className="btn btn-primary" disabled={busy || !csLoaded}>
                <Save size={15} /> {busy ? 'Saving...' : 'Save Company Settings'}
              </button>
            </div>
          </form>
        )}
      </div>

      {/* Create User Modal */}
      {showCreateUser && (
        <div className="modal-backdrop">
          <div className="modal-card" style={{ maxWidth: 680 }}>
            <div className="card-header">
              <h3>Create Team Member</h3>
              <button type="button" className="btn btn-sm" disabled={busy} onClick={() => setShowCreateUser(false)}>
                <X size={15} />
              </button>
            </div>
            <form onSubmit={handleCreateUser}>
              <div className="form-grid">
                <div className="field">
                  <label>Full Name *</label>
                  <input
                    className="input"
                    value={uFullName}
                    onChange={(e) => setUFullName(e.target.value)}
                    placeholder="Suresh Patil"
                    required
                  />
                </div>
                <div className="field">
                  <label>Employee Code *</label>
                  <input
                    className="input mono"
                    value={uEmpCode}
                    onChange={(e) => setUEmpCode(e.target.value)}
                    placeholder="ENG-102"
                    required
                  />
                </div>
                <div className="field">
                  <label>Email</label>
                  <input
                    type="email"
                    className="input"
                    value={uEmail}
                    onChange={(e) => setUEmail(e.target.value)}
                    placeholder="suresh@company.com"
                  />
                </div>
                <div className="field">
                  <label>Mobile / Phone</label>
                  <input
                    className="input"
                    value={uPhone}
                    onChange={(e) => setUPhone(e.target.value)}
                    placeholder="98XXXXXXXX"
                  />
                </div>
                <div className="field">
                  <label>Role *</label>
                  <select className="select" value={uRole} onChange={(e) => setURole(Number(e.target.value))}>
                    {USER_ROLES.map((r) => (
                      <option key={r.value} value={r.value}>{r.label}</option>
                    ))}
                  </select>
                  {activeModalRole && <div className="kpi-sub">{activeModalRole.scopeNote}</div>}
                </div>
              </div>

              <div className="form-grid">
                <div className="field">
                  <label>Initial Password *</label>
                  <input
                    type="password"
                    className="input"
                    minLength={8}
                    value={uPassword}
                    onChange={(e) => setUPassword(e.target.value)}
                    placeholder="Minimum 8 characters"
                    required
                  />
                </div>
                <div className="field">
                  <label>Confirm Password *</label>
                  <input
                    type="password"
                    className="input"
                    minLength={8}
                    value={uConfirmPassword}
                    onChange={(e) => setUConfirmPassword(e.target.value)}
                    required
                  />
                </div>
              </div>

              {activeModalRole && !isAllSiteRole(activeModalRole.key) ? (
                <div className="field">
                  <label>Assign to Sites</label>
                  {sites.length === 0 ? (
                    <div className="kpi-sub">No sites yet. You can assign sites later under Site Assignments.</div>
                  ) : (
                    <div
                      style={{
                        border: '1px solid var(--border-light)',
                        borderRadius: 8,
                        padding: 10,
                        display: 'grid',
                        gridTemplateColumns: 'repeat(auto-fill, minmax(240px, 1fr))',
                        gap: 8
                      }}
                    >
                      {sites.map((s) => (
                        <label key={s.id} style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 13, cursor: 'pointer' }}>
                          <input
                            type="checkbox"
                            checked={uSiteIds.includes(s.id)}
                            onChange={() => setUSiteIds((prev) => toggleId(prev, s.id))}
                          />
                          <span>
                            <strong className="mono">{s.siteCode}</strong> — {s.name}
                          </span>
                        </label>
                      ))}
                    </div>
                  )}
                </div>
              ) : (
                <div className="kpi-sub" style={{ marginBottom: 10 }}>
                  {activeModalRole?.label} accounts automatically get access to every site in this company.
                </div>
              )}

              <div className="form-actions">
                <button type="button" className="btn" disabled={busy} onClick={() => setShowCreateUser(false)}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>
                  <UserPlus size={15} /> {busy ? 'Creating...' : 'Create User'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Manage User's Site Assignments Modal */}
      {assignTargetUser && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>Site Access — {assignTargetUser.fullName} ({assignTargetUser.employeeCode})</h3>
              <button type="button" className="btn btn-sm" disabled={busy} onClick={() => setAssignTargetUser(null)}>
                <X size={15} />
              </button>
            </div>
            <form onSubmit={handleSaveUserSites}>
              <div className="field">
                <label>{roleLabel(assignTargetUser.role)} · Select assigned sites</label>
                {sites.length === 0 ? (
                  <div className="kpi-sub">No sites available.</div>
                ) : (
                  <div style={{ border: '1px solid var(--border-light)', borderRadius: 8, padding: 10, display: 'grid', gap: 8 }}>
                    {sites.map((s) => (
                      <label key={s.id} style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 13, cursor: 'pointer' }}>
                        <input
                          type="checkbox"
                          checked={targetSiteIds.includes(s.id)}
                          onChange={() => setTargetSiteIds((prev) => toggleId(prev, s.id))}
                        />
                        <span>
                          <strong className="mono">{s.siteCode}</strong> — {s.name}
                        </span>
                      </label>
                    ))}
                  </div>
                )}
              </div>
              <div className="form-actions">
                <button type="button" className="btn" disabled={busy} onClick={() => setAssignTargetUser(null)}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>
                  {busy ? 'Saving...' : 'Save Site Access'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Reset Password Modal */}
      {resetTargetUser && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>Reset Password — {resetTargetUser.employeeCode}</h3>
              <button type="button" className="btn btn-sm" disabled={busy} onClick={() => setResetTargetUser(null)}>
                <X size={15} />
              </button>
            </div>
            <form onSubmit={handleResetPassword}>
              <div className="field">
                <label>New Password *</label>
                <input
                  type="password"
                  className="input"
                  minLength={8}
                  value={newPassword}
                  onChange={(e) => setNewPassword(e.target.value)}
                  placeholder="Minimum 8 characters"
                  required
                />
              </div>
              <div className="field">
                <label>Confirm New Password *</label>
                <input
                  type="password"
                  className="input"
                  minLength={8}
                  value={confirmNewPassword}
                  onChange={(e) => setConfirmNewPassword(e.target.value)}
                  required
                />
              </div>
              <div className="form-actions">
                <button type="button" className="btn" disabled={busy} onClick={() => setResetTargetUser(null)}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>
                  <KeyRound size={14} /> Reset Password
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </>
  );
}