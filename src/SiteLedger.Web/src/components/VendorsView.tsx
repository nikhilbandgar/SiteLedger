import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { Pencil, Plus, Search, Trash2, X } from 'lucide-react';
import { apiRequest } from '../api';
import { useAuth } from '../AuthContext';
import { formatMoney } from '../format';

interface VendorListItem {
  id: string;
  vendorCode: string;
  name: string;
  contactPerson: string | null;
  phone: string | null;
  email: string | null;
  gstin: string | null;
  pan: string | null;
  address: string | null;
  city: string | null;
  state: string | null;
  pincode: string | null;
  bankName: string | null;
  bankAccountNumber: string | null;
  bankIfsc: string | null;
  paymentTermsDays: number;
  notes: string | null;
  isActive: boolean;
  invoiceCount: number;
  totalPayable: number;
  totalPaid: number;
  outstandingBalance: number;
}

export function VendorsView() {
  const { session } = useAuth();
  const role = session?.user.role;
  const isOwner = role === 'Owner' || role === 'SuperAdmin';
  const canWrite = isOwner || role === 'ProjectManager' || role === 'PurchaseManager';

  const [vendors, setVendors] = useState<VendorListItem[]>([]);
  const [search, setSearch] = useState('');
  const [loading, setLoading] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  const [editing, setEditing] = useState<VendorListItem | 'new' | null>(null);
  const [vendorCode, setVendorCode] = useState('');
  const [name, setName] = useState('');
  const [contactPerson, setContactPerson] = useState('');
  const [phone, setPhone] = useState('');
  const [email, setEmail] = useState('');
  const [gstin, setGstin] = useState('');
  const [pan, setPan] = useState('');
  const [address, setAddress] = useState('');
  const [city, setCity] = useState('');
  const [stateName, setStateName] = useState('');
  const [pincode, setPincode] = useState('');
  const [bankName, setBankName] = useState('');
  const [bankAccountNumber, setBankAccountNumber] = useState('');
  const [bankIfsc, setBankIfsc] = useState('');
  const [paymentTermsDays, setPaymentTermsDays] = useState('0');
  const [notes, setNotes] = useState('');
  const [isActive, setIsActive] = useState(true);

  const load = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const qs = search.trim() ? `?search=${encodeURIComponent(search.trim())}` : '';
      const list = await apiRequest<VendorListItem[]>(`/api/vendors${qs}`);
      setVendors(list);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load vendors.');
    } finally {
      setLoading(false);
    }
  }, [search]);

  useEffect(() => {
    void load();
  }, [load]);

  function openNew() {
    setVendorCode('');
    setName('');
    setContactPerson('');
    setPhone('');
    setEmail('');
    setGstin('');
    setPan('');
    setAddress('');
    setCity('');
    setStateName('');
    setPincode('');
    setBankName('');
    setBankAccountNumber('');
    setBankIfsc('');
    setPaymentTermsDays('30');
    setNotes('');
    setIsActive(true);
    setEditing('new');
  }

  function openEdit(v: VendorListItem) {
    setVendorCode(v.vendorCode);
    setName(v.name);
    setContactPerson(v.contactPerson ?? '');
    setPhone(v.phone ?? '');
    setEmail(v.email ?? '');
    setGstin(v.gstin ?? '');
    setPan(v.pan ?? '');
    setAddress(v.address ?? '');
    setCity(v.city ?? '');
    setStateName(v.state ?? '');
    setPincode(v.pincode ?? '');
    setBankName(v.bankName ?? '');
    setBankAccountNumber(v.bankAccountNumber ?? '');
    setBankIfsc(v.bankIfsc ?? '');
    setPaymentTermsDays(String(v.paymentTermsDays));
    setNotes(v.notes ?? '');
    setIsActive(v.isActive);
    setEditing(v);
  }

  async function handleSave(e: FormEvent) {
    e.preventDefault();
    if (!editing) return;
    setBusy(true);
    setError(null);
    setNotice(null);

    const payload = {
      vendorCode: vendorCode.trim() || null,
      name: name.trim(),
      contactPerson: contactPerson.trim() || null,
      phone: phone.trim() || null,
      email: email.trim() || null,
      gstin: gstin.trim().toUpperCase() || null,
      pan: pan.trim().toUpperCase() || null,
      address: address.trim() || null,
      city: city.trim() || null,
      state: stateName.trim() || null,
      pincode: pincode.trim() || null,
      bankName: bankName.trim() || null,
      bankAccountNumber: bankAccountNumber.trim() || null,
      bankIfsc: bankIfsc.trim().toUpperCase() || null,
      paymentTermsDays: Number(paymentTermsDays || 0),
      notes: notes.trim() || null,
      isActive
    };

    try {
      if (editing === 'new') {
        const res = await apiRequest<{ vendorCode: string }>('/api/vendors', {
          method: 'POST',
          body: JSON.stringify(payload)
        });
        setNotice(`Registered vendor ${res.vendorCode}.`);
      } else {
        await apiRequest(`/api/vendors/${editing.id}`, {
          method: 'PUT',
          body: JSON.stringify(payload)
        });
        setNotice(`Updated vendor ${payload.vendorCode ?? editing.vendorCode}.`);
      }
      setEditing(null);
      await load();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to save vendor.');
    } finally {
      setBusy(false);
    }
  }

  async function handleDelete(v: VendorListItem) {
    if (!window.confirm(`Archive vendor ${v.vendorCode} — ${v.name}?`)) return;
    setBusy(true);
    setError(null);
    try {
      await apiRequest(`/api/vendors/${v.id}`, { method: 'DELETE' });
      setNotice(`Archived vendor ${v.vendorCode}.`);
      await load();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to archive vendor.');
    } finally {
      setBusy(false);
    }
  }

  const totalOutstanding = vendors.reduce((s, v) => s + v.outstandingBalance, 0);

  return (
    <>
      <div className="page-header">
        <div>
          <h1>Vendors</h1>
          <p>Register material suppliers, GST & bank details, payment terms & outstanding balances</p>
        </div>
        {canWrite && (
          <button type="button" className="btn btn-primary" disabled={busy} onClick={openNew}>
            <Plus size={15} /> Register Vendor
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

      <div className="kpi-grid" style={{ marginBottom: 14 }}>
        <div className="kpi-card">
          <div className="kpi-label">Registered Vendors</div>
          <div className="kpi-value">{vendors.length}</div>
          <div className="kpi-sub">{vendors.filter((v) => v.isActive).length} active</div>
        </div>
        <div className="kpi-card">
          <div className="kpi-label">Total Outstanding Payables</div>
          <div className="kpi-value">{formatMoney(totalOutstanding)}</div>
          <div className="kpi-sub">Across all sites</div>
        </div>
      </div>

      <div className="card">
        <div style={{ position: 'relative', maxWidth: 360, marginBottom: 14 }}>
          <Search size={14} style={{ position: 'absolute', left: 10, top: 11, opacity: 0.5 }} />
          <input
            className="input"
            style={{ paddingLeft: 30 }}
            placeholder="Search vendor code, name, GSTIN, phone..."
            value={search}
            onChange={(e) => setSearch(e.target.value)}
          />
        </div>

        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th>Code</th>
                <th>Vendor / Contact</th>
                <th>GSTIN / City</th>
                <th className="num">Terms</th>
                <th className="num">Payable</th>
                <th className="num">Paid</th>
                <th className="num">Outstanding</th>
                <th>Status</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              {loading ? (
                <tr><td colSpan={9} className="empty-state">Loading vendors...</td></tr>
              ) : vendors.length === 0 ? (
                <tr><td colSpan={9} className="empty-state">No vendors registered yet. Click Register Vendor to add one.</td></tr>
              ) : vendors.map((v) => (
                <tr key={v.id}>
                  <td className="mono">{v.vendorCode}</td>
                  <td>
                    <strong>{v.name}</strong>
                    <div className="kpi-sub">{[v.contactPerson, v.phone].filter(Boolean).join(' · ') || '—'}</div>
                  </td>
                  <td>
                    <div className="mono">{v.gstin ?? '—'}</div>
                    <div className="kpi-sub">{v.city ?? '—'}</div>
                  </td>
                  <td className="num">{v.paymentTermsDays}d</td>
                  <td className="num">{formatMoney(v.totalPayable)}</td>
                  <td className="num">{formatMoney(v.totalPaid)}</td>
                  <td className="num"><strong>{formatMoney(v.outstandingBalance)}</strong></td>
                  <td>
                    <span className={`badge ${v.isActive ? 'badge-success' : 'badge-neutral'}`}>
                      {v.isActive ? 'Active' : 'Inactive'}
                    </span>
                  </td>
                  <td>
                    <div className="btn-group">
                      {canWrite && (
                        <button type="button" className="btn btn-sm" onClick={() => openEdit(v)}>
                          <Pencil size={13} /> Edit
                        </button>
                      )}
                      {isOwner && (
                        <button type="button" className="btn btn-sm btn-danger" onClick={() => void handleDelete(v)}>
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
          <div className="modal-card" style={{ maxWidth: 840 }}>
            <div className="card-header">
              <h3>{editing === 'new' ? 'Register Vendor' : `Edit Vendor — ${editing.vendorCode}`}</h3>
              <button type="button" className="btn btn-sm" onClick={() => setEditing(null)} disabled={busy}>
                <X size={15} />
              </button>
            </div>
            <form onSubmit={handleSave}>
              <div className="form-grid">
                <div className="field">
                  <label>Vendor Code (blank = auto VND-YYYY-NNN)</label>
                  <input className="input" maxLength={32} value={vendorCode} onChange={(e) => setVendorCode(e.target.value)} placeholder="Auto-generated" />
                </div>
                <div className="field">
                  <label>Vendor Name *</label>
                  <input className="input" maxLength={160} value={name} onChange={(e) => setName(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Contact Person</label>
                  <input className="input" maxLength={120} value={contactPerson} onChange={(e) => setContactPerson(e.target.value)} />
                </div>
                <div className="field">
                  <label>Phone (10–15 digits)</label>
                  <input className="input" type="tel" maxLength={25} value={phone} onChange={(e) => setPhone(e.target.value)} />
                </div>
                <div className="field">
                  <label>Email</label>
                  <input className="input" type="email" maxLength={160} value={email} onChange={(e) => setEmail(e.target.value)} />
                </div>
                <div className="field">
                  <label>GSTIN (15 chars)</label>
                  <input className="input mono" maxLength={15} value={gstin} onChange={(e) => setGstin(e.target.value)} />
                </div>
                <div className="field">
                  <label>PAN (10 chars)</label>
                  <input className="input mono" maxLength={10} value={pan} onChange={(e) => setPan(e.target.value)} />
                </div>
                <div className="field">
                  <label>Payment Terms (days)</label>
                  <input className="input" type="number" min="0" max="365" value={paymentTermsDays} onChange={(e) => setPaymentTermsDays(e.target.value)} />
                </div>
                <div className="field">
                  <label>City</label>
                  <input className="input" value={city} onChange={(e) => setCity(e.target.value)} />
                </div>
                <div className="field">
                  <label>State</label>
                  <input className="input" value={stateName} onChange={(e) => setStateName(e.target.value)} />
                </div>
                <div className="field">
                  <label>Pincode</label>
                  <input className="input" maxLength={12} value={pincode} onChange={(e) => setPincode(e.target.value)} />
                </div>
                <div className="field">
                  <label>Bank Name</label>
                  <input className="input" value={bankName} onChange={(e) => setBankName(e.target.value)} />
                </div>
                <div className="field">
                  <label>Bank Account No.</label>
                  <input className="input" value={bankAccountNumber} onChange={(e) => setBankAccountNumber(e.target.value)} />
                </div>
                <div className="field">
                  <label>Bank IFSC</label>
                  <input className="input mono" value={bankIfsc} onChange={(e) => setBankIfsc(e.target.value)} />
                </div>
              </div>
              <div className="field">
                <label>Address</label>
                <input className="input" maxLength={400} value={address} onChange={(e) => setAddress(e.target.value)} />
              </div>
              <div className="field">
                <label>Notes</label>
                <textarea className="textarea" maxLength={1000} value={notes} onChange={(e) => setNotes(e.target.value)} />
              </div>
              <div className="field">
                <label style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                  <input type="checkbox" checked={isActive} onChange={(e) => setIsActive(e.target.checked)} />
                  Active Vendor
                </label>
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setEditing(null)} disabled={busy}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>
                  {busy ? 'Saving...' : editing === 'new' ? 'Register Vendor' : 'Save Changes'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </>
  );
}