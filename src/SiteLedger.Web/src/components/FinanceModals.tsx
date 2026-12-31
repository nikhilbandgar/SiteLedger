import { useState, type FormEvent } from 'react';
import { X } from 'lucide-react';
import { apiRequest } from '../api';
import { formatMoney, makeIdempotencyKey, makeRef, todayIso } from '../format';
import { PAYMENT_MODES, type ContractorItem, type SiteDocumentItem, type WorkOrderItem } from '../types';

const round2 = (n: number) => Math.round((n + Number.EPSILON) * 100) / 100;

interface CommonModalProps {
  siteId: string;
  onClose: () => void;
  onCreated: (message: string) => void;
}

export function CreateAdvanceModal({
  siteId,
  contractors,
  workOrders,
  onClose,
  onCreated
}: CommonModalProps & { contractors: ContractorItem[]; workOrders: WorkOrderItem[] }) {
  const activeContractors = contractors.filter((c) => c.isActive);
  const [contractorId, setContractorId] = useState(activeContractors[0]?.id ?? '');
  const [workOrderId, setWorkOrderId] = useState('');
  const [voucherNumber, setVoucherNumber] = useState(() => makeRef('ADV'));
  const [paidDate, setPaidDate] = useState(todayIso);
  const [amount, setAmount] = useState('');
  const [paymentMode, setPaymentMode] = useState<number>(PAYMENT_MODES[0].value);
  const [paymentReference, setPaymentReference] = useState('');
  const [notes, setNotes] = useState('');
  const [idempotencyKey] = useState(() => makeIdempotencyKey());
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const matchingWos = workOrders.filter((w) => w.contractorId === contractorId);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      const voucher = voucherNumber.trim().toUpperCase();
      await apiRequest(`/api/sites/${siteId}/advances`, {
        method: 'POST',
        body: JSON.stringify({
          contractorId,
          workOrderId: workOrderId || null,
          voucherNumber: voucher,
          paidDate,
          amount: Number(amount),
          paymentMode,
          paymentReference: paymentReference.trim() || null,
          notes: notes.trim() || null,
          idempotencyKey
        })
      });
      onCreated(`Recorded contractor advance ${voucher}.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to record advance.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop">
      <div className="modal-card">
        <div className="card-header">
          <h3>Pay Contractor Advance</h3>
          <button type="button" className="btn btn-sm" onClick={onClose} disabled={busy}><X size={15} /></button>
        </div>
        {error && <div className="alert alert-error" style={{ marginBottom: 12 }}>{error}</div>}
        <form onSubmit={handleSubmit}>
          <div className="form-grid">
            <div className="field">
              <label>Contractor *</label>
              <select
                className="select"
                value={contractorId}
                onChange={(e) => {
                  setContractorId(e.target.value);
                  setWorkOrderId('');
                }}
                required
              >
                {activeContractors.map((c) => (
                  <option key={c.id} value={c.id}>{c.contractorCode} — {c.name}</option>
                ))}
              </select>
            </div>
            <div className="field">
              <label>Work Order (optional)</label>
              <select className="select" value={workOrderId} onChange={(e) => setWorkOrderId(e.target.value)}>
                <option value="">General advance</option>
                {matchingWos.map((w) => (
                  <option key={w.id} value={w.id}>{w.workOrderNumber} ({w.status})</option>
                ))}
              </select>
            </div>
            <div className="field">
              <label>Voucher # *</label>
              <input className="input" maxLength={40} value={voucherNumber} onChange={(e) => setVoucherNumber(e.target.value)} required />
            </div>
            <div className="field">
              <label>Paid Date *</label>
              <input type="date" className="input" value={paidDate} onChange={(e) => setPaidDate(e.target.value)} required />
            </div>
            <div className="field">
              <label>Amount *</label>
              <input className="input" type="number" step="0.01" min="0.01" value={amount} onChange={(e) => setAmount(e.target.value)} required />
            </div>
            <div className="field">
              <label>Payment Mode *</label>
              <select className="select" value={paymentMode} onChange={(e) => setPaymentMode(Number(e.target.value))}>
                {PAYMENT_MODES.map((m) => (
                  <option key={m.value} value={m.value}>{m.label}</option>
                ))}
              </select>
            </div>
            <div className="field">
              <label>UTR / Cheque Ref</label>
              <input className="input" value={paymentReference} onChange={(e) => setPaymentReference(e.target.value)} />
            </div>
          </div>
          <div className="field">
            <label>Notes</label>
            <textarea className="textarea" value={notes} onChange={(e) => setNotes(e.target.value)} />
          </div>
          <div className="form-actions">
            <button type="button" className="btn" onClick={onClose} disabled={busy}>Cancel</button>
            <button type="submit" className="btn btn-primary" disabled={busy || !contractorId}>Record Advance</button>
          </div>
        </form>
      </div>
    </div>
  );
}

export function ReleaseRetentionModal({
  siteId,
  contractors,
  onClose,
  onCreated
}: CommonModalProps & { contractors: ContractorItem[] }) {
  const [contractorId, setContractorId] = useState(contractors[0]?.id ?? '');
  const [voucherNumber, setVoucherNumber] = useState(() => makeRef('RET'));
  const [paidDate, setPaidDate] = useState(todayIso);
  const [amount, setAmount] = useState('');
  const [paymentMode, setPaymentMode] = useState<number>(PAYMENT_MODES[0].value);
  const [paymentReference, setPaymentReference] = useState('');
  const [notes, setNotes] = useState('');
  const [idempotencyKey] = useState(() => makeIdempotencyKey());
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      const voucher = voucherNumber.trim().toUpperCase();
      await apiRequest(`/api/sites/${siteId}/retention-releases`, {
        method: 'POST',
        body: JSON.stringify({
          contractorId,
          voucherNumber: voucher,
          paidDate,
          amount: Number(amount),
          paymentMode,
          paymentReference: paymentReference.trim() || null,
          notes: notes.trim() || null,
          idempotencyKey
        })
      });
      onCreated(`Released retention voucher ${voucher}.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to release retention.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop">
      <div className="modal-card">
        <div className="card-header">
          <h3>Release Contractor Retention</h3>
          <button type="button" className="btn btn-sm" onClick={onClose} disabled={busy}><X size={15} /></button>
        </div>
        {error && <div className="alert alert-error" style={{ marginBottom: 12 }}>{error}</div>}
        <form onSubmit={handleSubmit}>
          <div className="form-grid">
            <div className="field">
              <label>Contractor *</label>
              <select className="select" value={contractorId} onChange={(e) => setContractorId(e.target.value)} required>
                {contractors.map((c) => (
                  <option key={c.id} value={c.id}>{c.contractorCode} — {c.name}</option>
                ))}
              </select>
            </div>
            <div className="field">
              <label>Voucher # *</label>
              <input className="input" maxLength={40} value={voucherNumber} onChange={(e) => setVoucherNumber(e.target.value)} required />
            </div>
            <div className="field">
              <label>Paid Date *</label>
              <input type="date" className="input" value={paidDate} onChange={(e) => setPaidDate(e.target.value)} required />
            </div>
            <div className="field">
              <label>Release Amount *</label>
              <input className="input" type="number" step="0.01" min="0.01" value={amount} onChange={(e) => setAmount(e.target.value)} required />
            </div>
            <div className="field">
              <label>Payment Mode *</label>
              <select className="select" value={paymentMode} onChange={(e) => setPaymentMode(Number(e.target.value))}>
                {PAYMENT_MODES.map((m) => (
                  <option key={m.value} value={m.value}>{m.label}</option>
                ))}
              </select>
            </div>
            <div className="field">
              <label>UTR / Cheque Ref</label>
              <input className="input" value={paymentReference} onChange={(e) => setPaymentReference(e.target.value)} />
            </div>
          </div>
          <div className="field">
            <label>Notes</label>
            <textarea className="textarea" value={notes} onChange={(e) => setNotes(e.target.value)} />
          </div>
          <div className="form-actions">
            <button type="button" className="btn" onClick={onClose} disabled={busy}>Cancel</button>
            <button type="submit" className="btn btn-primary" disabled={busy || !contractorId}>Release Retention</button>
          </div>
        </form>
      </div>
    </div>
  );
}

export function CreateRaBillModal({
  siteId,
  workOrders,
  docs,
  onClose,
  onCreated
}: CommonModalProps & { workOrders: WorkOrderItem[]; docs: SiteDocumentItem[] }) {
  const billableWos = workOrders.filter((w) => w.status === 'Active' || w.status === 'Completed');
  const [workOrderId, setWorkOrderId] = useState(billableWos[0]?.id ?? '');
  const [billNumber, setBillNumber] = useState(() => makeRef('RA'));
  const [billDate, setBillDate] = useState(todayIso);
  const [periodFrom, setPeriodFrom] = useState('');
  const [periodTo, setPeriodTo] = useState('');
  const [grossWorkAmount, setGrossWorkAmount] = useState('');
  const [retentionPercent, setRetentionPercent] = useState(() => String(billableWos[0]?.retentionPercent ?? ''));
  const [advanceRecoveryAmount, setAdvanceRecoveryAmount] = useState('0');
  const [otherDeductionsAmount, setOtherDeductionsAmount] = useState('0');
  const [deductionNotes, setDeductionNotes] = useState('');
  const [gstPercent, setGstPercent] = useState('18');
  const [tdsPercent, setTdsPercent] = useState('');
  const [supportingDocumentId, setSupportingDocumentId] = useState('');
  const [notes, setNotes] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const gross = Number(grossWorkAmount || 0);
  const estRet = round2((gross * Number(retentionPercent || 0)) / 100);
  const estGst = round2((gross * Number(gstPercent || 0)) / 100);
  const estTds = round2((gross * Number(tdsPercent || 0)) / 100);
  const estNet = round2(gross + estGst - estRet - Number(advanceRecoveryAmount || 0) - Number(otherDeductionsAmount || 0) - estTds);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    if (periodFrom && periodTo && periodTo < periodFrom) {
      setError('Period To must be on or after Period From.');
      return;
    }
    setBusy(true);
    setError(null);
    try {
      const billNo = billNumber.trim().toUpperCase();
      await apiRequest(`/api/sites/${siteId}/ra-bills`, {
        method: 'POST',
        body: JSON.stringify({
          workOrderId,
          billNumber: billNo,
          billDate,
          periodFrom: periodFrom || null,
          periodTo: periodTo || null,
          grossWorkAmount: gross,
          retentionPercent: retentionPercent.trim() === '' ? null : Number(retentionPercent),
          advanceRecoveryAmount: Number(advanceRecoveryAmount || 0),
          otherDeductionsAmount: Number(otherDeductionsAmount || 0),
          deductionNotes: deductionNotes.trim() || null,
          gstPercent: Number(gstPercent || 0),
          tdsPercent: tdsPercent.trim() === '' ? null : Number(tdsPercent),
          supportingDocumentId: supportingDocumentId || null,
          notes: notes.trim() || null
        })
      });
      onCreated(`Created draft RA bill ${billNo}.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to create RA bill.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop">
      <div className="modal-card" style={{ maxWidth: 780 }}>
        <div className="card-header">
          <h3>Create Draft RA Bill</h3>
          <button type="button" className="btn btn-sm" onClick={onClose} disabled={busy}><X size={15} /></button>
        </div>
        {error && <div className="alert alert-error" style={{ marginBottom: 12 }}>{error}</div>}
        <form onSubmit={handleSubmit}>
          <div className="form-grid">
            <div className="field">
              <label>Work Order (Active / Completed) *</label>
              <select
                className="select"
                value={workOrderId}
                onChange={(e) => {
                  const id = e.target.value;
                  setWorkOrderId(id);
                  const wo = billableWos.find((w) => w.id === id);
                  if (wo) setRetentionPercent(String(wo.retentionPercent));
                }}
                required
              >
                {billableWos.map((w) => (
                  <option key={w.id} value={w.id}>{w.workOrderNumber} — {w.contractorName} ({w.status})</option>
                ))}
              </select>
            </div>
            <div className="field">
              <label>Bill # *</label>
              <input className="input" maxLength={40} value={billNumber} onChange={(e) => setBillNumber(e.target.value)} required />
            </div>
            <div className="field">
              <label>Bill Date *</label>
              <input type="date" className="input" value={billDate} onChange={(e) => setBillDate(e.target.value)} required />
            </div>
            <div className="field">
              <label>Period From</label>
              <input type="date" className="input" value={periodFrom} onChange={(e) => setPeriodFrom(e.target.value)} />
            </div>
            <div className="field">
              <label>Period To</label>
              <input type="date" className="input" value={periodTo} onChange={(e) => setPeriodTo(e.target.value)} />
            </div>
            <div className="field">
              <label>Gross Work Amount *</label>
              <input className="input" type="number" step="0.01" min="0.01" value={grossWorkAmount} onChange={(e) => setGrossWorkAmount(e.target.value)} required />
            </div>
            <div className="field">
              <label>Retention % (blank = WO)</label>
              <input className="input" type="number" step="0.01" min="0" max="25" value={retentionPercent} onChange={(e) => setRetentionPercent(e.target.value)} />
            </div>
            <div className="field">
              <label>GST % (0–28) *</label>
              <input className="input" type="number" step="0.01" min="0" max="28" value={gstPercent} onChange={(e) => setGstPercent(e.target.value)} required />
            </div>
            <div className="field">
              <label>TDS % (blank = default)</label>
              <input className="input" type="number" step="0.01" min="0" max="20" value={tdsPercent} onChange={(e) => setTdsPercent(e.target.value)} placeholder="Company default" />
            </div>
            <div className="field">
              <label>Advance Recovery</label>
              <input className="input" type="number" step="0.01" min="0" value={advanceRecoveryAmount} onChange={(e) => setAdvanceRecoveryAmount(e.target.value)} />
            </div>
            <div className="field">
              <label>Other Deductions</label>
              <input className="input" type="number" step="0.01" min="0" value={otherDeductionsAmount} onChange={(e) => setOtherDeductionsAmount(e.target.value)} />
            </div>
            <div className="field">
              <label>Supporting Doc (optional)</label>
              <select className="select" value={supportingDocumentId} onChange={(e) => setSupportingDocumentId(e.target.value)}>
                <option value="">None</option>
                {docs.map((d) => (
                  <option key={d.id} value={d.id}>{d.fileName}</option>
                ))}
              </select>
            </div>
          </div>
          <div className="field">
            <label>Deduction Notes</label>
            <input className="input" value={deductionNotes} onChange={(e) => setDeductionNotes(e.target.value)} />
          </div>
          <div className="field">
            <label>Notes</label>
            <textarea className="textarea" value={notes} onChange={(e) => setNotes(e.target.value)} />
          </div>
          <div className="kpi-sub" style={{ marginBottom: 10 }}>
            Estimate only (server computes final certified amounts): Ret {formatMoney(estRet)} · GST {formatMoney(estGst)} · TDS {formatMoney(estTds)} · Est. Net Payable <strong>{formatMoney(estNet)}</strong>
          </div>
          <div className="form-actions">
            <button type="button" className="btn" onClick={onClose} disabled={busy}>Cancel</button>
            <button type="submit" className="btn btn-primary" disabled={busy || billableWos.length === 0}>Create Draft RA Bill</button>
          </div>
        </form>
      </div>
    </div>
  );
}

export function PayRaBillModal({
  siteId,
  bill,
  onClose,
  onCreated
}: CommonModalProps & { bill: { id: string; billNumber: string; balanceDue: number } }) {
  const [voucherNumber, setVoucherNumber] = useState(() => makeRef('PAY'));
  const [paidDate, setPaidDate] = useState(todayIso);
  const [amount, setAmount] = useState(() => bill.balanceDue.toFixed(2));
  const [paymentMode, setPaymentMode] = useState<number>(PAYMENT_MODES[0].value);
  const [paymentReference, setPaymentReference] = useState('');
  const [notes, setNotes] = useState('');
  const [idempotencyKey] = useState(() => makeIdempotencyKey());
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      const voucher = voucherNumber.trim().toUpperCase();
      await apiRequest(`/api/sites/${siteId}/ra-bills/${bill.id}/pay`, {
        method: 'POST',
        body: JSON.stringify({
          voucherNumber: voucher,
          paidDate,
          amount: Number(amount),
          paymentMode,
          paymentReference: paymentReference.trim() || null,
          notes: notes.trim() || null,
          idempotencyKey
        })
      });
      onCreated(`Recorded payout ${voucher} for ${bill.billNumber}.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to record payout.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop">
      <div className="modal-card">
        <div className="card-header">
          <h3>Pay RA Bill — {bill.billNumber}</h3>
          <button type="button" className="btn btn-sm" onClick={onClose} disabled={busy}><X size={15} /></button>
        </div>
        {error && <div className="alert alert-error" style={{ marginBottom: 12 }}>{error}</div>}
        <form onSubmit={handleSubmit}>
          <div className="kpi-sub" style={{ marginBottom: 10 }}>
            Balance Due: <strong>{formatMoney(bill.balanceDue)}</strong>
          </div>
          <div className="form-grid">
            <div className="field">
              <label>Voucher # *</label>
              <input className="input" maxLength={40} value={voucherNumber} onChange={(e) => setVoucherNumber(e.target.value)} required />
            </div>
            <div className="field">
              <label>Paid Date *</label>
              <input type="date" className="input" value={paidDate} onChange={(e) => setPaidDate(e.target.value)} required />
            </div>
            <div className="field">
              <label>Amount *</label>
              <input className="input" type="number" step="0.01" min="0.01" max={bill.balanceDue} value={amount} onChange={(e) => setAmount(e.target.value)} required />
            </div>
            <div className="field">
              <label>Payment Mode *</label>
              <select className="select" value={paymentMode} onChange={(e) => setPaymentMode(Number(e.target.value))}>
                {PAYMENT_MODES.map((m) => (
                  <option key={m.value} value={m.value}>{m.label}</option>
                ))}
              </select>
            </div>
            <div className="field">
              <label>UTR / Cheque Ref</label>
              <input className="input" value={paymentReference} onChange={(e) => setPaymentReference(e.target.value)} />
            </div>
          </div>
          <div className="field">
            <label>Notes</label>
            <textarea className="textarea" value={notes} onChange={(e) => setNotes(e.target.value)} />
          </div>
          <div className="form-actions">
            <button type="button" className="btn" onClick={onClose} disabled={busy}>Cancel</button>
            <button type="submit" className="btn btn-primary" disabled={busy}>Release Payout</button>
          </div>
        </form>
      </div>
    </div>
  );
}

export function CreateClientInvoiceModal({
  siteId,
  docs,
  onClose,
  onCreated
}: CommonModalProps & { docs: SiteDocumentItem[] }) {
  const [invoiceNumber, setInvoiceNumber] = useState(() => makeRef('INV'));
  const [invoiceDate, setInvoiceDate] = useState(todayIso);
  const [dueDate, setDueDate] = useState('');
  const [milestoneTitle, setMilestoneTitle] = useState('');
  const [baseAmount, setBaseAmount] = useState('');
  const [gstPercent, setGstPercent] = useState('18');
  const [documentId, setDocumentId] = useState('');
  const [notes, setNotes] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const base = Number(baseAmount || 0);
  const gstAmt = round2((base * Number(gstPercent || 0)) / 100);
  const total = round2(base + gstAmt);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    if (dueDate && dueDate < invoiceDate) {
      setError('Due date must be on or after the invoice date.');
      return;
    }
    setBusy(true);
    setError(null);
    try {
      const invNo = invoiceNumber.trim().toUpperCase();
      await apiRequest(`/api/sites/${siteId}/client-invoices`, {
        method: 'POST',
        body: JSON.stringify({
          invoiceNumber: invNo,
          invoiceDate,
          dueDate: dueDate || null,
          milestoneTitle: milestoneTitle.trim(),
          baseAmount: base,
          gstPercent: Number(gstPercent || 0),
          documentId: documentId || null,
          notes: notes.trim() || null
        })
      });
      onCreated(`Issued client invoice ${invNo}.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to issue client invoice.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop">
      <div className="modal-card">
        <div className="card-header">
          <h3>Issue Client Invoice</h3>
          <button type="button" className="btn btn-sm" onClick={onClose} disabled={busy}><X size={15} /></button>
        </div>
        {error && <div className="alert alert-error" style={{ marginBottom: 12 }}>{error}</div>}
        <form onSubmit={handleSubmit}>
          <div className="form-grid">
            <div className="field">
              <label>Invoice # *</label>
              <input className="input" maxLength={40} value={invoiceNumber} onChange={(e) => setInvoiceNumber(e.target.value)} required />
            </div>
            <div className="field">
              <label>Invoice Date *</label>
              <input type="date" className="input" value={invoiceDate} onChange={(e) => setInvoiceDate(e.target.value)} required />
            </div>
            <div className="field">
              <label>Due Date</label>
              <input type="date" className="input" value={dueDate} onChange={(e) => setDueDate(e.target.value)} />
            </div>
            <div className="field">
              <label>Base Amount *</label>
              <input className="input" type="number" step="0.01" min="0.01" value={baseAmount} onChange={(e) => setBaseAmount(e.target.value)} required />
            </div>
            <div className="field">
              <label>GST % (0–28) *</label>
              <input className="input" type="number" step="0.01" min="0" max="28" value={gstPercent} onChange={(e) => setGstPercent(e.target.value)} required />
            </div>
            <div className="field">
              <label>Attached Document (optional)</label>
              <select className="select" value={documentId} onChange={(e) => setDocumentId(e.target.value)}>
                <option value="">None</option>
                {docs.map((d) => (
                  <option key={d.id} value={d.id}>{d.fileName}</option>
                ))}
              </select>
            </div>
          </div>
          <div className="field">
            <label>Milestone Title *</label>
            <input className="input" maxLength={200} value={milestoneTitle} onChange={(e) => setMilestoneTitle(e.target.value)} placeholder="Plinth beam & ground slab completion" required />
          </div>
          <div className="field">
            <label>Notes</label>
            <textarea className="textarea" value={notes} onChange={(e) => setNotes(e.target.value)} />
          </div>
          <div className="kpi-sub" style={{ marginBottom: 10 }}>
            GST: <strong>{formatMoney(gstAmt)}</strong> · Total Invoice: <strong>{formatMoney(total)}</strong>
          </div>
          <div className="form-actions">
            <button type="button" className="btn" onClick={onClose} disabled={busy}>Cancel</button>
            <button type="submit" className="btn btn-primary" disabled={busy}>Issue Invoice</button>
          </div>
        </form>
      </div>
    </div>
  );
}

export function RecordClientReceiptModal({
  siteId,
  invoice,
  onClose,
  onCreated
}: CommonModalProps & { invoice: { id: string; invoiceNumber: string; outstandingAmount: number } }) {
  const [receiptNumber, setReceiptNumber] = useState(() => makeRef('RCP'));
  const [receivedDate, setReceivedDate] = useState(todayIso);
  const [amount, setAmount] = useState(() => invoice.outstandingAmount.toFixed(2));
  const [paymentMode, setPaymentMode] = useState<number>(PAYMENT_MODES[0].value);
  const [paymentReference, setPaymentReference] = useState('');
  const [notes, setNotes] = useState('');
  const [idempotencyKey] = useState(() => makeIdempotencyKey());
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      const rcpt = receiptNumber.trim().toUpperCase();
      await apiRequest(`/api/sites/${siteId}/client-invoices/${invoice.id}/receipts`, {
        method: 'POST',
        body: JSON.stringify({
          receiptNumber: rcpt,
          receivedDate,
          amount: Number(amount),
          paymentMode,
          paymentReference: paymentReference.trim() || null,
          notes: notes.trim() || null,
          idempotencyKey
        })
      });
      onCreated(`Recorded receipt ${rcpt} against ${invoice.invoiceNumber}.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to record receipt.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop">
      <div className="modal-card">
        <div className="card-header">
          <h3>Record Receipt — {invoice.invoiceNumber}</h3>
          <button type="button" className="btn btn-sm" onClick={onClose} disabled={busy}><X size={15} /></button>
        </div>
        {error && <div className="alert alert-error" style={{ marginBottom: 12 }}>{error}</div>}
        <form onSubmit={handleSubmit}>
          <div className="kpi-sub" style={{ marginBottom: 10 }}>
            Outstanding Balance: <strong>{formatMoney(invoice.outstandingAmount)}</strong>
          </div>
          <div className="form-grid">
            <div className="field">
              <label>Receipt # *</label>
              <input className="input" maxLength={40} value={receiptNumber} onChange={(e) => setReceiptNumber(e.target.value)} required />
            </div>
            <div className="field">
              <label>Received Date *</label>
              <input type="date" className="input" value={receivedDate} onChange={(e) => setReceivedDate(e.target.value)} required />
            </div>
            <div className="field">
              <label>Amount *</label>
              <input className="input" type="number" step="0.01" min="0.01" max={invoice.outstandingAmount} value={amount} onChange={(e) => setAmount(e.target.value)} required />
            </div>
            <div className="field">
              <label>Payment Mode *</label>
              <select className="select" value={paymentMode} onChange={(e) => setPaymentMode(Number(e.target.value))}>
                {PAYMENT_MODES.map((m) => (
                  <option key={m.value} value={m.value}>{m.label}</option>
                ))}
              </select>
            </div>
            <div className="field">
              <label>UTR / Cheque Ref</label>
              <input className="input" value={paymentReference} onChange={(e) => setPaymentReference(e.target.value)} />
            </div>
          </div>
          <div className="field">
            <label>Notes</label>
            <textarea className="textarea" value={notes} onChange={(e) => setNotes(e.target.value)} />
          </div>
          <div className="form-actions">
            <button type="button" className="btn" onClick={onClose} disabled={busy}>Cancel</button>
            <button type="submit" className="btn btn-primary" disabled={busy}>Record Receipt</button>
          </div>
        </form>
      </div>
    </div>
  );
}