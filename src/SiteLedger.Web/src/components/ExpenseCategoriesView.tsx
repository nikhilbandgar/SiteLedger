import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { Pencil, Plus, Trash2, X } from 'lucide-react';
import { apiRequest } from '../api';
import { useAuth } from '../AuthContext';

interface ExpenseCategoryItem {
  id: string;
  name: string;
  description: string | null;
  isActive: boolean;
  createdAtUtc: string;
}

export function ExpenseCategoriesView() {
  const { session } = useAuth();
  const role = session?.user.role;
  const isOwner = role === 'Owner' || role === 'SuperAdmin';
  const canManage = isOwner || role === 'Accountant';

  const [items, setItems] = useState<ExpenseCategoryItem[]>([]);
  const [loading, setLoading] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  const [editing, setEditing] = useState<ExpenseCategoryItem | 'new' | null>(null);
  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const [isActive, setIsActive] = useState(true);

  const load = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const list = await apiRequest<ExpenseCategoryItem[]>('/api/expense-categories');
      setItems(list);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load expense categories.');
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void load();
  }, [load]);

  function openNew() {
    setName('');
    setDescription('');
    setIsActive(true);
    setEditing('new');
  }

  function openEdit(item: ExpenseCategoryItem) {
    setName(item.name);
    setDescription(item.description ?? '');
    setIsActive(item.isActive);
    setEditing(item);
  }

  async function handleSave(e: FormEvent) {
    e.preventDefault();
    if (!editing) return;
    setBusy(true);
    setError(null);
    setNotice(null);

    const payload = {
      name: name.trim(),
      description: description.trim() || null,
      isActive
    };

    try {
      if (editing === 'new') {
        await apiRequest('/api/expense-categories', { method: 'POST', body: JSON.stringify(payload) });
        setNotice(`Added category "${payload.name}".`);
      } else {
        await apiRequest(`/api/expense-categories/${editing.id}`, { method: 'PUT', body: JSON.stringify(payload) });
        setNotice(`Updated category "${payload.name}".`);
      }
      setEditing(null);
      await load();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to save category.');
    } finally {
      setBusy(false);
    }
  }

  async function handleDelete(item: ExpenseCategoryItem) {
    if (!window.confirm(`Delete category "${item.name}"?`)) return;
    setBusy(true);
    setError(null);
    try {
      await apiRequest(`/api/expense-categories/${item.id}`, { method: 'DELETE' });
      setNotice(`Deleted category "${item.name}".`);
      await load();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to delete category.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      <div className="page-header">
        <div>
          <h1>Expense Categories</h1>
          <p>Manage master cost heads used for daily site expenses and reporting</p>
        </div>
        {canManage && (
          <button type="button" className="btn btn-primary" disabled={busy} onClick={openNew}>
            <Plus size={15} /> Add Category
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
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th>Category Name</th>
                <th>Description</th>
                <th>Status</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              {loading ? (
                <tr><td colSpan={4} className="empty-state">Loading categories...</td></tr>
              ) : items.length === 0 ? (
                <tr><td colSpan={4} className="empty-state">No expense categories configured yet. Click Add Category to create them in the database.</td></tr>
              ) : items.map((item) => (
                <tr key={item.id}>
                  <td><strong>{item.name}</strong></td>
                  <td>{item.description ?? '—'}</td>
                  <td>
                    <span className={`badge ${item.isActive ? 'badge-success' : 'badge-neutral'}`}>
                      {item.isActive ? 'Active' : 'Inactive'}
                    </span>
                  </td>
                  <td>
                    <div className="btn-group">
                      {canManage && (
                        <button type="button" className="btn btn-sm" disabled={busy} onClick={() => openEdit(item)}>
                          <Pencil size={13} /> Edit
                        </button>
                      )}
                      {isOwner && (
                        <button type="button" className="btn btn-sm btn-danger" disabled={busy} onClick={() => void handleDelete(item)}>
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

      {editing && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>{editing === 'new' ? 'Add Expense Category' : `Edit Category — ${editing.name}`}</h3>
              <button type="button" className="btn btn-sm" onClick={() => setEditing(null)} disabled={busy}>
                <X size={15} />
              </button>
            </div>
            <form onSubmit={handleSave}>
              <div className="field">
                <label>Category Name *</label>
                <input
                  className="input"
                  maxLength={100}
                  value={name}
                  onChange={(e) => setName(e.target.value)}
                  placeholder="e.g. Cement and steel"
                  required
                />
              </div>
              <div className="field">
                <label>Description</label>
                <textarea className="textarea" maxLength={300} value={description} onChange={(e) => setDescription(e.target.value)} />
              </div>
              <div className="field">
                <label style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                  <input type="checkbox" checked={isActive} onChange={(e) => setIsActive(e.target.checked)} />
                  Active
                </label>
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setEditing(null)} disabled={busy}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>
                  {busy ? 'Saving...' : 'Save Category'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </>
  );
}