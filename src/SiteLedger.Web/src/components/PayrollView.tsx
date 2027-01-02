import { useCallback, useEffect, useState, type FormEvent } from 'react';
import {
  CheckCircle2,
  Download,
  IndianRupee,
  MessageCircle,
  Plus,
  Printer,
  RefreshCw,
  Send,
  X,
  XCircle,
  Pencil
} from 'lucide-react';
import { apiRequest } from '../api';
import { useAuth } from '../AuthContext';
import { formatMoney } from '../format';
import { formatWhatsAppBillMessage, shareMessageAndPdf } from '../whatsapp';

interface PayrollRunSummary {
  id: string;
  runNumber: string;
  year: number;
  month: number;
  daysInMonth: number;
  siteId: string | null;
  siteCode: string | null;
  status: string;
  employeeCount: number;
  totalGross: number;
  totalOvertimePay: number;
  totalDeductions: number;
  totalNetPayable: number;
  totalPaid: number;
  balanceDue: number;
  notes: string | null;
  rejectionReason: string | null;
}

interface PaymentEntry {
  id: string;
  voucherNumber: string;
  paidDate: string;
  amount: number;
  paymentMode: string;
  paymentReference: string | null;
}

interface PayslipRow {
  id: string;
  payslipNumber: string;
  employeeId?: string;
  employeeCode: string;
  employeeName: string;
  designation: string;
  department: string;
  phone?: string | null;
  year?: number;
  month?: number;
  runNumber?: string;
  runStatus?: string;
  daysInMonth: number;
  payableDays: number;
  overtimeHours: number;
  overtimePay: number;
  bonusAmount: number;
  grossEarnings: number;
  totalDeductions: number;
  netPayable: number;
  paidAmount: number;
  balanceDue: number;
  paymentStatus: string;
  payments: PaymentEntry[];
  proratedBasic?: number;
  proratedHra?: number;
  proratedSpecialAllowance?: number;
  proratedOtherAllowance?: number;
  bonusRemarks?: string | null;
  pfDeduction?: number;
  esiDeduction?: number;
  professionalTax?: number;
  tdsDeduction?: number;
  otherDeductions?: number;
  deductionRemarks?: string | null;
}

interface PayrollRunDetail extends PayrollRunSummary {
  submittedByUserId: string | null;
  payslips: PayslipRow[];
}

const MONTHS = [
  'January', 'February', 'March', 'April', 'May', 'June',
  'July', 'August', 'September', 'October', 'November', 'December'
];

const todayIso = () => new Date().toISOString().slice(0, 10);

function statusPill(status: string): string {
  switch (status) {
    case 'Paid':
    case 'Approved':
      return 'badge badge-ok';
    case 'PendingApproval':
    case 'PartiallyPaid':
      return 'badge badge-warn';
    case 'Rejected':
      return 'badge badge-bad';
    default:
      return 'badge badge-neutral';
  }
}

export function PayrollView() {
  const { session, sites } = useAuth();
  const role = session?.user.role;
  const isOwner = role === 'Owner' || role === 'SuperAdmin';
  const hasFullPayroll = isOwner || role === 'HrAdmin' || role === 'Accountant';
  const canPrepare = isOwner || role === 'HrAdmin';
  const canApprove = hasFullPayroll;
  const canDisburse = isOwner || role === 'Accountant';

  const now = new Date();
  const [view, setView] = useState<'runs' | 'mine'>(hasFullPayroll ? 'runs' : 'mine');
  const [runs, setRuns] = useState<PayrollRunSummary[]>([]);
  const [selectedRun, setSelectedRun] = useState<PayrollRunDetail | null>(null);
  const [mySlips, setMySlips] = useState<PayslipRow[]>([]);
  const [loading, setLoading] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  // Period filters (applied to both Payroll Runs and My Payslips)
  const [filterYear, setFilterYear] = useState<string>('');
  const [filterMonth, setFilterMonth] = useState<string>('');
  const yearOptions = Array.from({ length: 6 }, (_, idx) => now.getFullYear() + 1 - idx);
  const hasActiveFilter = filterYear !== '' || filterMonth !== '';

  // Generate Run modal
  const [showGen, setShowGen] = useState(false);
  const [genYear, setGenYear] = useState(now.getFullYear());
  const [genMonth, setGenMonth] = useState(now.getMonth() + 1);
  const [genSiteId, setGenSiteId] = useState('');
  const [treatUnmarked, setTreatUnmarked] = useState(true);
  const [genNotes, setGenNotes] = useState('');

  // Payment modal
  const [payTarget, setPayTarget] = useState<PayslipRow | null>(null);
  const [payDate, setPayDate] = useState(todayIso);
  const [payAmount, setPayAmount] = useState('');
  const [payMode, setPayMode] = useState('BankTransfer');
  const [payRef, setPayRef] = useState('');
  const [payNotes, setPayNotes] = useState('');
  // Adjust Payslip modal (Draft / Rejected runs)
  const [editTarget, setEditTarget] = useState<PayslipRow | null>(null);
  const [editPayableDays, setEditPayableDays] = useState('');
  const [editBonus, setEditBonus] = useState('0');
  const [editBonusRemarks, setEditBonusRemarks] = useState('');
  const [editPf, setEditPf] = useState('0');
  const [editEsi, setEditEsi] = useState('0');
  const [editPt, setEditPt] = useState('0');
  const [editTds, setEditTds] = useState('0');
  const [editOtherDed, setEditOtherDed] = useState('0');
  const [editDedRemarks, setEditDedRemarks] = useState('');

  const loadRuns = useCallback(async () => {
    if (!hasFullPayroll) return;
    setLoading(true);
    setError(null);
    try {
      const params = new URLSearchParams();
      if (filterYear) params.set('year', filterYear);
      if (filterMonth) params.set('month', filterMonth);
      const qs = params.toString();
      const data = await apiRequest<PayrollRunSummary[]>(`/api/payroll/runs${qs ? `?${qs}` : ''}`);
      setRuns(data);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load payroll runs.');
    } finally {
      setLoading(false);
    }
  }, [hasFullPayroll, filterYear, filterMonth]);

  const loadRunDetail = useCallback(async (runId: string) => {
    setLoading(true);
    setError(null);
    try {
      const detail = await apiRequest<PayrollRunDetail>(`/api/payroll/runs/${runId}`);
      setSelectedRun(detail);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load run details.');
    } finally {
      setLoading(false);
    }
  }, []);

  const loadMyPayslips = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const params = new URLSearchParams();
      if (filterYear) params.set('year', filterYear);
      if (filterMonth) params.set('month', filterMonth);
      const qs = params.toString();
      const data = await apiRequest<PayslipRow[]>(`/api/payroll/my-payslips${qs ? `?${qs}` : ''}`);
      setMySlips(data);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load your payslips.');
    } finally {
      setLoading(false);
    }
  }, [filterYear, filterMonth]);

  useEffect(() => {
    if (view === 'runs' && hasFullPayroll) void loadRuns();
    if (view === 'mine') void loadMyPayslips();
  }, [view, hasFullPayroll, loadRuns, loadMyPayslips]);

  async function fetchPayslipPdfBlob(slip: PayslipRow, inline: boolean): Promise<Blob> {
    const s = session as { accessToken?: string; token?: string } | null;
    const token = s?.accessToken ?? s?.token ?? localStorage.getItem('siteledger_token') ?? '';

    const res = await fetch(`/api/exports/payslips/${slip.id}/pdf?inline=${inline}`, {
      headers: token ? { Authorization: `Bearer ${token}` } : undefined
    });
    if (!res.ok) throw new Error(`Unable to fetch PDF (${res.status}).`);
    return await res.blob();
  }

  async function openPayslipPdf(slip: PayslipRow, inline: boolean) {
    setError(null);
    try {
      const blob = await fetchPayslipPdfBlob(slip, inline);
      const url = URL.createObjectURL(blob);
      if (inline) {
        window.open(url, '_blank', 'noopener,noreferrer');
      } else {
        const a = document.createElement('a');
        a.href = url;
        a.download = `${slip.payslipNumber}_${slip.employeeCode}.pdf`;
        document.body.appendChild(a);
        a.click();
        a.remove();
      }
      setTimeout(() => URL.revokeObjectURL(url), 60_000);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'PDF download failed.');
    }
  }

  async function shareOnWhatsApp(slip: PayslipRow, periodLabel: string, siteLabel: string) {
    setError(null);
    setNotice(null);
    setBusy(true);
    try {
      const pdfBlob = await fetchPayslipPdfBlob(slip, false);
      const pdfFilename = `${slip.payslipNumber}_${slip.employeeCode}.pdf`;
      const s = session as { company?: { name?: string }; companyName?: string } | null;
      const companyName = s?.company?.name ?? s?.companyName ?? 'SiteLedger';

      const text = formatWhatsAppBillMessage({
        companyName,
        siteLabel,
        docTitle: `Salary Slip — ${periodLabel}`,
        docNumber: slip.payslipNumber,
        partyLabel: 'Employee',
        partyName: `${slip.employeeName} (${slip.employeeCode})`,
        amount: formatMoney(slip.netPayable),
        status: slip.paymentStatus,
        date: periodLabel,
        extraLines: [
          `Payable Days: ${slip.payableDays}/${slip.daysInMonth}`,
          `Gross: ${formatMoney(slip.grossEarnings)} | Deductions: ${formatMoney(slip.totalDeductions)}`,
          `Paid: ${formatMoney(slip.paidAmount)} | Balance Due: ${formatMoney(slip.balanceDue)}`
        ]
      });

      const mode = await shareMessageAndPdf({
        phone: slip.phone ?? '',
        title: `Salary Slip ${slip.payslipNumber}`,
        text,
        pdfBlob,
        pdfFilename
      });

      if (mode === 'wa-web') {
        setNotice(`Downloaded ${pdfFilename} and opened WhatsApp — attach the downloaded PDF in the chat.`);
      } else {
        setNotice(`Shared ${pdfFilename} via share sheet.`);
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to share payslip on WhatsApp.');
    } finally {
      setBusy(false);
    }
  }

  async function handleGenerateRun(ev: FormEvent) {
    ev.preventDefault();
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const res = await apiRequest<{ id: string; runNumber: string; employeeCount: number }>('/api/payroll/runs', {
        method: 'POST',
        body: JSON.stringify({
          year: genYear,
          month: genMonth,
          siteId: genSiteId || null,
          treatUnmarkedAsPayable: treatUnmarked,
          notes: genNotes.trim() || null
        })
      });
      setShowGen(false);
      setNotice(`Generated ${res.runNumber} for ${res.employeeCount} employee(s).`);
      await loadRuns();
      await loadRunDetail(res.id);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to generate payroll run.');
    } finally {
      setBusy(false);
    }
  }

  async function handleRunAction(run: PayrollRunDetail, action: 'recalculate' | 'submit' | 'approve' | 'reject') {
    let body: string | undefined;
    if (action === 'reject') {
      const reason = window.prompt(`Rejection reason for ${run.runNumber}:`);
      if (reason === null) return;
      body = JSON.stringify({ reason });
    }
    setBusy(true);
    setError(null);
    try {
      await apiRequest(`/api/payroll/runs/${run.id}/${action}`, { method: 'POST', body });
      setNotice(`Updated ${run.runNumber} (${action}).`);
      await loadRuns();
      await loadRunDetail(run.id);
    } catch (err) {
      setError(err instanceof Error ? err.message : `Failed to ${action} run.`);
    } finally {
      setBusy(false);
    }
  }

  async function handleRecordPayment(ev: FormEvent) {
    ev.preventDefault();
    if (!payTarget || !selectedRun) return;
    setBusy(true);
    setError(null);
    try {
      await apiRequest(`/api/payroll/payslips/${payTarget.id}/payments`, {
        method: 'POST',
        body: JSON.stringify({
          paidDate: payDate,
          amount: Number(payAmount || 0),
          paymentMode: payMode,
          paymentReference: payRef.trim() || null,
          notes: payNotes.trim() || null,
          idempotencyKey: `${payTarget.id}-${payDate}-${payAmount}`
        })
      });
      setPayTarget(null);
      setNotice(`Recorded payout for ${payTarget.employeeName}.`);
      await loadRuns();
      await loadRunDetail(selectedRun.id);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to record payout.');
    } finally {
      setBusy(false);
    }
  }

  async function handlePayAll(run: PayrollRunDetail) {
    if (!window.confirm(`Mark all remaining salaries (${formatMoney(run.balanceDue)}) as paid for ${run.runNumber}?`)) return;
    setBusy(true);
    setError(null);
    try {
      const res = await apiRequest<{ paidCount: number }>(`/api/payroll/runs/${run.id}/pay-all`, {
        method: 'POST',
        body: JSON.stringify({
          paidDate: todayIso(),
          paymentMode: 'BankTransfer',
          referencePrefix: run.runNumber,
          notes: 'Bulk payroll disbursement'
        })
      });
      setNotice(`Disbursed ${res.paidCount} remaining payslip(s).`);
      await loadRuns();
      await loadRunDetail(run.id);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Bulk disbursement failed.');
    } finally {
      setBusy(false);
    }
  }
  function openEditPayslip(ps: PayslipRow) {
    setEditTarget(ps);
    setEditPayableDays(String(ps.payableDays));
    setEditBonus(String(ps.bonusAmount ?? 0));
    setEditBonusRemarks(ps.bonusRemarks ?? '');
    setEditPf(String(ps.pfDeduction ?? 0));
    setEditEsi(String(ps.esiDeduction ?? 0));
    setEditPt(String(ps.professionalTax ?? 0));
    setEditTds(String(ps.tdsDeduction ?? 0));
    setEditOtherDed(String(ps.otherDeductions ?? 0));
    setEditDedRemarks(ps.deductionRemarks ?? '');
  }

  async function handleAdjustPayslip(ev: FormEvent) {
    ev.preventDefault();
    if (!editTarget || !selectedRun) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      await apiRequest(`/api/payroll/payslips/${editTarget.id}`, {
        method: 'PUT',
        body: JSON.stringify({
          payableDays: editPayableDays === '' ? null : Number(editPayableDays),
          bonusAmount: Number(editBonus || 0),
          bonusRemarks: editBonusRemarks.trim() || null,
          pfDeduction: Number(editPf || 0),
          esiDeduction: Number(editEsi || 0),
          professionalTax: Number(editPt || 0),
          tdsDeduction: Number(editTds || 0),
          otherDeductions: Number(editOtherDed || 0),
          deductionRemarks: editDedRemarks.trim() || null
        })
      });
      setEditTarget(null);
      setNotice(`Updated payslip ${editTarget.payslipNumber} (${editTarget.employeeName}).`);
      await loadRuns();
      await loadRunDetail(selectedRun.id);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to update payslip.');
    } finally {
      setBusy(false);
    }
  }

  const editBaseEarnings = editTarget
    ? (editTarget.proratedBasic ?? 0) +
      (editTarget.proratedHra ?? 0) +
      (editTarget.proratedSpecialAllowance ?? 0) +
      (editTarget.proratedOtherAllowance ?? 0) +
      editTarget.overtimePay
    : 0;
  const editPreviewGross = editBaseEarnings + Number(editBonus || 0);
  const editPreviewDed =
    Number(editPf || 0) +
    Number(editEsi || 0) +
    Number(editPt || 0) +
    Number(editTds || 0) +
    Number(editOtherDed || 0);
  const editDaysChanged =
    editTarget !== null && Number(editPayableDays || 0) !== editTarget.payableDays;
  const editPreviewNet = Math.max(0, editPreviewGross - editPreviewDed);

  return (
    <>
      <div className="page-header">
        <div>
          <h1>{hasFullPayroll ? 'Payroll & Payslips' : 'My Payslips'}</h1>
          <p>
            {hasFullPayroll
              ? 'Generate monthly payroll runs, approve disbursements, and issue PDF / WhatsApp payslips'
              : 'View, print, and download your approved salary slips'}
          </p>
        </div>
        {hasFullPayroll && view === 'runs' && canPrepare && (
          <button type="button" className="btn btn-primary" disabled={busy} onClick={() => setShowGen(true)}>
            <Plus size={15}/> Generate Payroll Run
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

      <div
        style={{
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between',
          gap: 12,
          flexWrap: 'wrap',
          marginBottom: 12
        }}
      >
        {hasFullPayroll ? (
          <div className="btn-group">
            <button
              type="button"
              className={`btn ${view === 'runs' ? 'btn-primary' : ''}`}
              onClick={() => setView('runs')}
            >
              Payroll Runs ({runs.length})
            </button>
            <button
              type="button"
              className={`btn ${view === 'mine' ? 'btn-primary' : ''}`}
              onClick={() => setView('mine')}
            >
              My Payslips
            </button>
          </div>
        ) : (
          <div />
        )}

        <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
          <select
            className="select"
            aria-label="Filter by month"
            style={{ width: 'auto', minWidth: 140 }}
            value={filterMonth}
            onChange={(e) => {
              setFilterMonth(e.target.value);
              setSelectedRun(null);
            }}
          >
            <option value="">All Months</option>
            {MONTHS.map((m, i) => (
              <option key={m} value={String(i + 1)}>
                {m}
              </option>
            ))}
          </select>

          <select
            className="select"
            aria-label="Filter by year"
            style={{ width: 'auto', minWidth: 115 }}
            value={filterYear}
            onChange={(e) => {
              setFilterYear(e.target.value);
              setSelectedRun(null);
            }}
          >
            <option value="">All Years</option>
            {yearOptions.map((y) => (
              <option key={y} value={String(y)}>
                {y}
              </option>
            ))}
          </select>

          {hasActiveFilter && (
            <button
              type="button"
              className="btn btn-sm"
              onClick={() => {
                setFilterMonth('');
                setFilterYear('');
                setSelectedRun(null);
              }}
            >
              <X size={13} /> Clear
            </button>
          )}
        </div>
      </div>

      {view === 'runs' && hasFullPayroll && (
        <>
          <div className="card">
            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th>Run #</th>
                    <th>Period / Site</th>
                    <th className="num">Staff</th>
                    <th className="num">Gross</th>
                    <th className="num">Net Payable</th>
                    <th className="num">Paid</th>
                    <th>Status</th>
                    <th>Action</th>
                  </tr>
                </thead>
                <tbody>
                  {loading && runs.length === 0 ? (
                    <tr><td colSpan={8} className="empty-state">Loading payroll runs...</td></tr>
                  ) : runs.length === 0 ? (
                    <tr><td colSpan={8} className="empty-state">No payroll runs generated yet.</td></tr>
                  ) : runs.map((r) => (
                    <tr key={r.id}>
                      <td className="mono">{r.runNumber}</td>
                      <td>
                        <strong>{MONTHS[r.month - 1]} {r.year}</strong>
                        <div className="kpi-sub">{r.siteCode ?? 'All Sites / Company'}</div>
                      </td>
                      <td className="num">{r.employeeCount}</td>
                      <td className="num">{formatMoney(r.totalGross)}</td>
                      <td className="num"><strong>{formatMoney(r.totalNetPayable)}</strong></td>
                      <td className="num">{formatMoney(r.totalPaid)}</td>
                      <td><span className={statusPill(r.status)}>{r.status}</span></td>
                      <td>
                        <button type="button" className="btn btn-sm" onClick={() => void loadRunDetail(r.id)}>
                          Open
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>

          {selectedRun && (
            <div className="card">
              <div className="card-header">
                <div>
                  <h3>{selectedRun.runNumber} — {MONTHS[selectedRun.month - 1]} {selectedRun.year}</h3>
                  <div className="kpi-sub">
                    Net: <strong>{formatMoney(selectedRun.totalNetPayable)}</strong> · Paid: <strong>{formatMoney(selectedRun.totalPaid)}</strong> · Due: <strong>{formatMoney(selectedRun.balanceDue)}</strong>
                    {selectedRun.rejectionReason && <> · Rejected: {selectedRun.rejectionReason}</>}
                  </div>
                </div>
                <div className="btn-group">
                  {canPrepare && (selectedRun.status === 'Draft' || selectedRun.status === 'Rejected') && (
                    <>
                      <button type="button" className="btn btn-sm" disabled={busy} onClick={() => void handleRunAction(selectedRun, 'recalculate')}>
                        <RefreshCw size={13}/> Recalculate
                      </button>
                      <button type="button" className="btn btn-sm btn-primary" disabled={busy} onClick={() => void handleRunAction(selectedRun, 'submit')}>
                        <Send size={13}/> Submit
                      </button>
                    </>
                  )}
                  {canApprove && selectedRun.status === 'PendingApproval' && (
                    <>
                      <button type="button" className="btn btn-sm btn-success" disabled={busy} onClick={() => void handleRunAction(selectedRun, 'approve')}>
                        <CheckCircle2 size={13}/> Approve
                      </button>
                      <button type="button" className="btn btn-sm btn-danger" disabled={busy} onClick={() => void handleRunAction(selectedRun, 'reject')}>
                        <XCircle size={13}/> Reject
                      </button>
                    </>
                  )}
                  {canDisburse && (selectedRun.status === 'Approved' || selectedRun.status === 'PartiallyPaid') && selectedRun.balanceDue > 0 && (
                    <button type="button" className="btn btn-sm btn-success" disabled={busy} onClick={() => void handlePayAll(selectedRun)}>
                      <IndianRupee size={13}/> Pay All Remaining
                    </button>
                  )}
                </div>
              </div>

              <div className="table-wrap">
                <table className="table">
                  <thead>
                    <tr>
                      <th>Payslip #</th>
                      <th>Employee</th>
                      <th className="num">Days</th>
                      <th className="num">Gross</th>
                      <th className="num">Deductions</th>
                      <th className="num">Net</th>
                      <th className="num">Paid</th>
                      <th>Status</th>
                      <th>Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    {selectedRun.payslips.map((ps) => {
                      const period = `${MONTHS[selectedRun.month - 1]} ${selectedRun.year}`;
                      return (
                        <tr key={ps.id}>
                          <td className="mono">{ps.payslipNumber}</td>
                          <td>
                            <strong>{ps.employeeName}</strong>
                            <div className="kpi-sub">{ps.employeeCode} · {ps.designation}</div>
                          </td>
                          <td className="num">{ps.payableDays}/{ps.daysInMonth}</td>
                          <td className="num">{formatMoney(ps.grossEarnings)}</td>
                          <td className="num">{formatMoney(ps.totalDeductions)}</td>
                          <td className="num"><strong>{formatMoney(ps.netPayable)}</strong></td>
                          <td className="num">{formatMoney(ps.paidAmount)}</td>
                          <td><span className={statusPill(ps.paymentStatus)}>{ps.paymentStatus}</span></td>
                          <td>
                            <div className="btn-group">
                              <button type="button" className="btn btn-sm" title="Print" onClick={() => void openPayslipPdf(ps, true)}>
                                <Printer size={13}/>
                              </button>
                              {hasFullPayroll &&(selectedRun.status === 'Draft' || selectedRun.status === 'Rejected') && (
                              <button type="button" className="btn btn-sm" title="Adjust Payslip" disabled={busy} onClick={() => openEditPayslip(ps)}>
                                <Pencil size={13} />
                            </button>
  )}
                              <button type="button" className="btn btn-sm" title="Download PDF" onClick={() => void openPayslipPdf(ps, false)}>
                                <Download size={13}/>
                              </button>
                              <button type="button" className="btn btn-sm" title="Share PDF on WhatsApp" disabled={busy} onClick={() => void shareOnWhatsApp(ps, period, selectedRun.siteCode ?? 'All Sites')}>
                                <MessageCircle size={13} />
                              </button>
                              {canDisburse &&
                                (selectedRun.status === 'Approved' || selectedRun.status === 'PartiallyPaid') &&
                                ps.balanceDue > 0 && (
                                  <button
                                    type="button"
                                    className="btn btn-sm btn-primary"
                                    onClick={() => {
                                      setPayTarget(ps);
                                      setPayDate(todayIso());
                                      setPayAmount(String(ps.balanceDue));
                                      setPayRef('');
                                      setPayNotes('');
                                    }}
                                  >
                                    Pay
                                  </button>
                                )}
                            </div>
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
            </div>
          )}
        </>
      )}

      {view === 'mine' && (
        <div className="card">
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Payslip #</th>
                  <th>Period</th>
                  <th className="num">Payable Days</th>
                  <th className="num">Gross</th>
                  <th className="num">Deductions</th>
                  <th className="num">Net Payable</th>
                  <th>Status</th>
                  <th>Download</th>
                </tr>
              </thead>
              <tbody>
                {loading ? (
                  <tr><td colSpan={8} className="empty-state">Loading your payslips...</td></tr>
                ) : mySlips.length === 0 ? (
                  <tr>
                    <td colSpan={8} className="empty-state">
                      No approved payslips available yet. (Ask HR to confirm your login is linked under Employees &amp; HR.)
                    </td>
                  </tr>
                ) : mySlips.map((ps) => {
                  const period = ps.month && ps.year ? `${MONTHS[ps.month - 1]} ${ps.year}` : (ps.runNumber ?? '');
                  return (
                    <tr key={ps.id}>
                      <td className="mono">{ps.payslipNumber}</td>
                      <td><strong>{period}</strong></td>
                      <td className="num">{ps.payableDays}/{ps.daysInMonth}</td>
                      <td className="num">{formatMoney(ps.grossEarnings)}</td>
                      <td className="num">{formatMoney(ps.totalDeductions)}</td>
                      <td className="num"><strong>{formatMoney(ps.netPayable)}</strong></td>
                      <td><span className={statusPill(ps.paymentStatus)}>{ps.paymentStatus}</span></td>
                      <td>
                        <div className="btn-group">
                          <button type="button" className="btn btn-sm" onClick={() => void openPayslipPdf(ps, true)}>
                            <Printer size={13}/> Print
                          </button>
                          <button type="button" className="btn btn-sm btn-primary" onClick={() => void openPayslipPdf(ps, false)}>
                            <Download size={13}/> PDF
                          </button>
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* Generate Payroll Run Modal */}
      {showGen && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>Generate Payroll Run</h3>
              <button type="button" className="btn btn-sm" onClick={() => setShowGen(false)}><X size={15}/></button>
            </div>
            <form onSubmit={handleGenerateRun}>
              <div className="form-grid">
                <div className="field">
                  <label>Month</label>
                  <select className="select" value={genMonth} onChange={(e) => setGenMonth(Number(e.target.value))}>
                    {MONTHS.map((m, i) => <option key={m} value={i + 1}>{m}</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>Year</label>
                  <input type="number" className="input" min={2000} max={2100} value={genYear} onChange={(e) => setGenYear(Number(e.target.value))} />
                </div>
              </div>
              <div className="field">
                <label>Site Scope (blank = all company staff)</label>
                <select className="select" value={genSiteId} onChange={(e) => setGenSiteId(e.target.value)}>
                  <option value="">All Sites / Company-Wide</option>
                  {sites.map((s) => <option key={s.id} value={s.id}>{s.siteCode} — {s.name}</option>)}
                </select>
              </div>
              <div className="field">
                <label style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                  <input type="checkbox" checked={treatUnmarked} onChange={(e) => setTreatUnmarked(e.target.checked)} />
                  Treat unmarked attendance days as payable
                </label>
              </div>
              <div className="field">
                <label>Notes</label>
                <input className="input" maxLength={600} value={genNotes} onChange={(e) => setGenNotes(e.target.value)} />
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setShowGen(false)}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>Generate Draft</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Single Payout Modal */}
      {payTarget && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>Record Salary Payout — {payTarget.employeeName}</h3>
              <button type="button" className="btn btn-sm" onClick={() => setPayTarget(null)}><X size={15}/></button>
            </div>
            <form onSubmit={handleRecordPayment}>
              <div className="form-grid">
                <div className="field">
                  <label>Paid Date *</label>
                  <input type="date" className="input" value={payDate} onChange={(e) => setPayDate(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Amount (Balance: {formatMoney(payTarget.balanceDue)}) *</label>
                  <input type="number" step="0.01" min="0.01" max={payTarget.balanceDue} className="input" value={payAmount} onChange={(e) => setPayAmount(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Payment Mode</label>
                  <select className="select" value={payMode} onChange={(e) => setPayMode(e.target.value)}>
                    <option value="BankTransfer">Bank Transfer / NEFT / IMPS</option>
                    <option value="Upi">UPI</option>
                    <option value="Cheque">Cheque</option>
                    <option value="Cash">Cash</option>
                  </select>
                </div>
                <div className="field">
                  <label>UTR / Reference</label>
                  <input className="input" maxLength={120} value={payRef} onChange={(e) => setPayRef(e.target.value)} />
                </div>
              </div>
              <div className="field">
                <label>Notes</label>
                <input className="input" maxLength={400} value={payNotes} onChange={(e) => setPayNotes(e.target.value)} />
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setPayTarget(null)}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>Save Payout</button>
              </div>
            </form>
          </div>
        </div>
      )}
      {/* Adjust Payslip Modal (Draft / Rejected Runs) */}
      {editTarget && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <div>
                <h3>Adjust Payslip — {editTarget.employeeName}</h3>
                <div className="kpi-sub">
                  {editTarget.payslipNumber} · {editTarget.employeeCode} · {editTarget.designation}
                </div>
              </div>
              <button type="button" className="btn btn-sm" onClick={() => setEditTarget(null)}>
                <X size={15} />
              </button>
            </div>

            <form onSubmit={handleAdjustPayslip}>
              <div className="form-grid">
                <div className="field">
                  <label>Payable Days (max {editTarget.daysInMonth})</label>
                  <input
                    type="number"
                    step="0.5"
                    min="0"
                    max={editTarget.daysInMonth}
                    className="input"
                    value={editPayableDays}
                    onChange={(e) => setEditPayableDays(e.target.value)}
                    required
                  />
                </div>
                <div className="field">
                  <label>Bonus / Incentive (₹)</label>
                  <input
                    type="number"
                    step="0.01"
                    min="0"
                    className="input"
                    value={editBonus}
                    onChange={(e) => setEditBonus(e.target.value)}
                  />
                </div>
              </div>

              <div className="field">
                <label>Bonus Remarks</label>
                <input
                  className="input"
                  maxLength={300}
                  placeholder="e.g. Site milestone incentive"
                  value={editBonusRemarks}
                  onChange={(e) => setEditBonusRemarks(e.target.value)}
                />
              </div>

              <div className="form-grid">
                <div className="field">
                  <label>PF Deduction (₹)</label>
                  <input
                    type="number"
                    step="0.01"
                    min="0"
                    className="input"
                    value={editPf}
                    onChange={(e) => setEditPf(e.target.value)}
                  />
                </div>
                <div className="field">
                  <label>ESIC Deduction (₹)</label>
                  <input
                    type="number"
                    step="0.01"
                    min="0"
                    className="input"
                    value={editEsi}
                    onChange={(e) => setEditEsi(e.target.value)}
                  />
                </div>
                <div className="field">
                  <label>Professional Tax (₹)</label>
                  <input
                    type="number"
                    step="0.01"
                    min="0"
                    className="input"
                    value={editPt}
                    onChange={(e) => setEditPt(e.target.value)}
                  />
                </div>
                <div className="field">
                  <label>TDS (₹)</label>
                  <input
                    type="number"
                    step="0.01"
                    min="0"
                    className="input"
                    value={editTds}
                    onChange={(e) => setEditTds(e.target.value)}
                  />
                </div>
              </div>

              <div className="form-grid">
                <div className="field">
                  <label>Other Deductions (₹)</label>
                  <input
                    type="number"
                    step="0.01"
                    min="0"
                    className="input"
                    value={editOtherDed}
                    onChange={(e) => setEditOtherDed(e.target.value)}
                  />
                </div>
                <div className="field">
                  <label>Deduction Remarks</label>
                  <input
                    className="input"
                    maxLength={300}
                    placeholder="e.g. Salary advance recovery"
                    value={editDedRemarks}
                    onChange={(e) => setEditDedRemarks(e.target.value)}
                  />
                </div>
              </div>

              <div className="alert alert-ok" style={{ marginTop: 8 }}>
                <span>
                  {editDaysChanged
                    ? `Prorated earnings will recalculate on save · Total Deductions: ${formatMoney(editPreviewDed)}`
                    : `Preview — Gross: ${formatMoney(editPreviewGross)} · Deductions: ${formatMoney(editPreviewDed)} · Net: ${formatMoney(editPreviewNet)}`}
                </span>
              </div>

              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setEditTarget(null)}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>Save Adjustments</button>
              </div>
            </form>
          </div>
        </div>
      )}
    </>
  );
}