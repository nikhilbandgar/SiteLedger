import { useCallback, useEffect, useState } from 'react';
import { RotateCcw, Save } from 'lucide-react';
import { apiRequest } from '../api';

interface RoleOption {
  value: number;
  name: string;
}

interface ModuleOption {
  key: string;
  label: string;
}

interface PermissionRow {
  role: string;
  roleValue: number;
  moduleKey: string;
  canCreate: boolean;
  canRead: boolean;
  canUpdate: boolean;
  canDelete: boolean;
}

interface EditablePerm {
  canCreate: boolean;
  canRead: boolean;
  canUpdate: boolean;
  canDelete: boolean;
}

const ROLE_LABELS: Record<string, string> = {
  Storekeeper: 'Store Manager',
  ProjectManager: 'Project Manager',
  SiteEngineer: 'Site Engineer',
  PurchaseManager: 'Purchase Manager',
  HrAdmin: 'HR / Admin',
  SuperAdmin: 'Super Admin',
  ClientViewer: 'Client Viewer'
};

export function AccessMatrixView() {
  const [roles, setRoles] = useState<RoleOption[]>([]);
  const [modules, setModules] = useState<ModuleOption[]>([]);
  const [selectedRole, setSelectedRole] = useState<number | null>(null);
  const [savedRows, setSavedRows] = useState<PermissionRow[]>([]);
  const [draft, setDraft] = useState<Record<string, EditablePerm>>({});
  const [dirty, setDirty] = useState(false);

  const [loading, setLoading] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  const hydrateDraft = useCallback((roleVal: number, modList: ModuleOption[], rows: PermissionRow[]) => {
    const map: Record<string, EditablePerm> = {};
    for (const m of modList) {
      const hit = rows.find((r) => r.roleValue === roleVal && r.moduleKey.toLowerCase() === m.key.toLowerCase());
      map[m.key] = {
        canCreate: hit?.canCreate ?? false,
        canRead: hit?.canRead ?? false,
        canUpdate: hit?.canUpdate ?? false,
        canDelete: hit?.canDelete ?? false
      };
    }
    setDraft(map);
    setDirty(false);
  }, []);

  const loadAll = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const [roleList, modList, permList] = await Promise.all([
        apiRequest<RoleOption[]>('/api/rbac/roles'),
        apiRequest<ModuleOption[]>('/api/rbac/modules'),
        apiRequest<PermissionRow[]>('/api/rbac/permissions')
      ]);
      setRoles(roleList);
      setModules(modList);
      setSavedRows(permList);
      const nextRole = selectedRole ?? roleList[0]?.value ?? null;
      setSelectedRole(nextRole);
      if (nextRole !== null) hydrateDraft(nextRole, modList, permList);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load permissions.');
    } finally {
      setLoading(false);
    }
  }, [hydrateDraft, selectedRole]);

  useEffect(() => {
    void loadAll();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  function handleRoleChange(roleVal: number) {
    setSelectedRole(roleVal);
    hydrateDraft(roleVal, modules, savedRows);
    setNotice(null);
  }

  function toggleCell(moduleKey: string, field: keyof EditablePerm) {
    setDraft((prev) => ({
      ...prev,
      [moduleKey]: {
        ...prev[moduleKey],
        [field]: !prev[moduleKey][field]
      }
    }));
    setDirty(true);
  }

  async function handleSave() {
    if (selectedRole === null) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const items = modules.map((m) => ({
        role: selectedRole,
        moduleKey: m.key,
        ...draft[m.key]
      }));
      await apiRequest('/api/rbac/permissions', {
        method: 'PUT',
        body: JSON.stringify({ items })
      });
      const refreshed = await apiRequest<PermissionRow[]>('/api/rbac/permissions');
      setSavedRows(refreshed);
      hydrateDraft(selectedRole, modules, refreshed);
      setNotice('Saved role permissions to database.');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to save permissions.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      <div className="page-header">
        <div>
          <h1>Role Permissions Matrix</h1>
          <p>Configure database-backed Create, Read, Update & Delete permissions per role</p>
        </div>
        <div className="btn-group">
          <button type="button" className="btn" disabled={busy || loading} onClick={() => void loadAll()}>
            <RotateCcw size={14} /> Refresh
          </button>
          <button type="button" className="btn btn-primary" disabled={busy || !dirty || selectedRole === null} onClick={() => void handleSave()}>
            <Save size={14} /> Save Permissions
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

      <div className="card">
        <div style={{ display: 'flex', gap: 10, alignItems: 'center', marginBottom: 14, flexWrap: 'wrap' }}>
          <label><strong>Select Role:</strong></label>
          <select
            className="select"
            style={{ width: 220 }}
            value={selectedRole ?? ''}
            onChange={(e) => handleRoleChange(Number(e.target.value))}
          >
            {roles.map((r) => (
              <option key={r.value} value={r.value}>{ROLE_LABELS[r.name] ?? r.name}</option>
            ))}
          </select>
          {dirty && <span className="badge badge-neutral">Unsaved changes</span>}
        </div>

        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th>Module</th>
                <th style={{ textAlign: 'center' }}>Create</th>
                <th style={{ textAlign: 'center' }}>Read</th>
                <th style={{ textAlign: 'center' }}>Update</th>
                <th style={{ textAlign: 'center' }}>Delete</th>
              </tr>
            </thead>
            <tbody>
              {loading ? (
                <tr><td colSpan={5} className="empty-state">Loading permission matrix...</td></tr>
              ) : modules.map((m) => {
                const perm = draft[m.key] ?? { canCreate: false, canRead: false, canUpdate: false, canDelete: false };
                return (
                  <tr key={m.key}>
                    <td>
                      <strong>{m.label}</strong>
                      <div className="kpi-sub mono">{m.key}</div>
                    </td>
                    {(['canCreate', 'canRead', 'canUpdate', 'canDelete'] as const).map((field) => (
                      <td key={field} style={{ textAlign: 'center' }}>
                        <input
                          type="checkbox"
                          checked={perm[field]}
                          onChange={() => toggleCell(m.key, field)}
                        />
                      </td>
                    ))}
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
        <div className="kpi-sub" style={{ marginTop: 10 }}>
          Permissions are persisted in PostgreSQL (<code>module_permissions</code>) and served via <code>GET /api/rbac/my-permissions</code>. Dynamic endpoint-level enforcement will plug into this matrix across upcoming phases.
        </div>
      </div>
    </>
  );
}