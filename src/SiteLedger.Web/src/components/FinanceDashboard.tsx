import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { CheckCircle2, Download, FileText, MessageCircle, Plus, X, XCircle } from 'lucide-react';
import { apiRequest, downloadProtectedFile } from '../api';
import { useAuth } from '../AuthContext';
import { formatMoney, makeRef, statusBadgeClass, todayIso } from '../format';
import {
  PAYMENT_MODES,
  type ClientInvoiceItem,
  type ContractorAdvanceItem,
  type ContractorItem,
  type FinanceSummary,
  type LedgerEntryItem,
  type RaBillItem,
  type SiteDocumentItem,
  type SiteExpenseItem,
  type WorkOrderItem
} from '../types';
import { formatWhatsAppBillMessage } from '../whatsapp';
import {
  CreateAdvanceModal,
  CreateClientInvoiceModal,
  CreateRaBillModal,
  PayRaBillModal,
  RecordClientReceiptModal,
  ReleaseRetentionModal,
  WhatsAppShareModal,
  type CreatedAdvanceInfo,
  type WhatsAppSharePayload
} from './FinanceModals';

type FinanceTab = 'bills' | 'advances' | 'expenses' | 'invoices' | 'ledger';

export function FinanceDashboard() {
  const { session, selectedSiteId, selectedSite } = useAuth();
  const role = session?.user.role;
  const userId = session?.user.id;
  const isOwner = role === 'Owner';
  const isManagement = role === 'Owner' || role === 'ProjectManager';
  const isFinance = role === 'Owner' || role === 'Accountant';

  const [summary, setSummary] = useState<FinanceSummary | null>(null);
  const [bills, setBills] = useState<RaBillItem[]>([]);
  const [advances, setAdvances] = useState<ContractorAdvanceItem[]>([]);
  const [expenses, setExpenses] = useState<SiteExpenseItem[]>([]);
  const [invoices, setInvoices] = useState<ClientInvoiceItem[]>([]);
  const [ledger, setLedger] = useState<LedgerEntryItem[]>([]);
  const [workOrders, setWorkOrders] = useState<WorkOrderItem[]>([]);
  const [contractors, setContractors] = useState<ContractorItem[]>([]);
  const [docs, setDocs] = useState<SiteDocumentItem[]>([]);

  const [loading, setLoading] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [subTab, setSubTab] = useState<FinanceTab>('bills');

  // Shared modal toggles
  const [showNewBill, setShowNewBill] = useState(false);
  const [payBill, setPayBill] = useState<RaBillItem | null>(null);
  const [rejectBill, setRejectBill] = useState<RaBillItem | null>(null);
  const [rejectReason, setRejectReason] = useState('');

  const [showAdvance, setShowAdvance] = useState(false);
  const [showRetention, setShowRetention] = useState(false);

  const [showNewInvoice, setShowNewInvoice] = useState(false);
  const [rcptInvoice, setRcptInvoice] = useState<ClientInvoiceItem | null>(null);
  const [waPayload, setWaPayload] = useState<WhatsAppSharePayload | null>(null);

  // Site Expense modal
  const [showNewExp, setShowNewExp] = useState(false);
  const [expCostHead, setExpCostHead] = useState('Site Utilities');
  const [expVendor, setExpVendor] = useState('');
  const [expDesc, setExpDesc] = useState('');
  const [expAmount, setExpAmount] = useState('');
  const [expMode, setExpMode] = useState(2);

  const billableWorkOrders = workOrders.filter((w) => w.status === 'Active' || w.status === 'Completed');
  const activeContractors = contractors.filter((c) => c.isActive);

  const loadAll = useCallback(async () => {
    if (!selectedSiteId) return;
    setLoading(true);
    setError(null);
    try {
      const [sum, billList, advList, expList, invList, ledList, woList, conList, docList] = await Promise.all([
        apiRequest<FinanceSummary>(`/api/sites/${selectedSiteId}/finance/summary`),
        apiRequest<RaBillItem[]>(`/api/sites/${selectedSiteId}/ra-bills`),
        apiRequest<ContractorAdvanceItem[]>(`/api/sites/${selectedSiteId}/advances`),
        apiRequest<SiteExpenseItem[]>(`/api/sites/${selectedSiteId}/expenses`),
        apiRequest<ClientInvoiceItem[]>(`/api/sites/${selectedSiteId}/client-invoices`),
        apiRequest<LedgerEntryItem[]>(`/api/sites/${selectedSiteId}/finance/ledger?take=100`),
        apiRequest<WorkOrderItem[]>(`/api/sites/${selectedSiteId}/work-orders`),
        apiRequest<ContractorItem[]>('/api/contractors'),
        apiRequest<SiteDocumentItem[]>(`/api/sites/${selectedSiteId}/documents?currentDrawingsOnly=false`)
      ]);
      setSummary(sum);
      setBills(billList);
      setAdvances(advList);
      setExpenses(expList);
      setInvoices(invList);
      setLedger(ledList);
      setWorkOrders(woList);
      setContractors(conList);
      setDocs(docList);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load finance data.');
    } finally {
      setLoading(false);
    }
  }, [selectedSiteId]);

  useEffect(() => {
    void loadAll();
  }, [loadAll]);

  const cur = summary?.currency ?? 'INR';

  async function runAction(fn: () => Promise<unknown>, okMsg: string) {
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      await fn();
      setNotice(okMsg);
      await loadAll();
      return true;
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Action failed.');
      return false;
    } finally {
      setBusy(false);
    }
  }

  function handleModalCreated(message: string, nextTab?: FinanceTab) {
    setShowNewBill(false);
    setPayBill(null);
    setShowAdvance(false);
    setShowRetention(false);
    setShowNewInvoice(false);
    setRcptInvoice(null);
    if (nextTab) setSubTab(nextTab);
    setNotice(message);
    void loadAll();
  }

  const companyLabel = session?.company.name ?? 'SiteLedger';
  const siteLabel = selectedSite ? `${selectedSite.siteCode} — ${selectedSite.name}` : 'Site';

  function openInvoiceWhatsApp(inv: ClientInvoiceItem) {
    if (!selectedSiteId) return;
    setWaPayload({
      title: `Share Client Invoice — ${inv.invoiceNumber}`,
      subtitle: `${inv.milestoneTitle} · ${inv.status}`,
      defaultPhone: selectedSite?.clientContactPhone ?? '',
      defaultMessage: formatWhatsAppBillMessage({
        companyName: companyLabel,
        siteLabel,
        docTitle: inv.status === 'Paid' ? 'PAYMENT RECEIPT & TAX INVOICE' : 'CLIENT TAX INVOICE',
        docNumber: inv.invoiceNumber,
        partyLabel: 'Milestone',
        partyName: inv.milestoneTitle,
        amount: formatMoney(inv.totalAmount, cur),
        status: inv.status,
        date: inv.invoiceDate,
        extraLines: [
          ...(selectedSite?.clientName ? [`Client: ${selectedSite.clientName}`] : []),
          `Received: ${formatMoney(inv.receivedAmount, cur)}`,
          `Balance Due: ${formatMoney(inv.outstandingAmount, cur)}`,
          ...(inv.dueDate ? [`Due Date: ${inv.dueDate}`] : [])
        ]
      }),
      pdfUrl: `/api/sites/${selectedSiteId}/exports/client-invoices/${inv.id}/pdf`,
      pdfFilename: `${inv.invoiceNumber}.pdf`
    });
  }

  function openExpenseWhatsApp(ex: SiteExpenseItem) {
    if (!selectedSiteId) return;
    setWaPayload({
      title: `Share Site Expense — ${ex.expenseNumber}`,
      subtitle: `${ex.costHead} · ${ex.status}`,
      defaultPhone: '',
      defaultMessage: formatWhatsAppBillMessage({
        companyName: companyLabel,
        siteLabel,
        docTitle: 'SITE EXPENSE VOUCHER',
        docNumber: ex.expenseNumber,
        partyLabel: 'Vendor / Payee',
        partyName: ex.vendorName ?? 'Direct / Petty Expense',
        amount: formatMoney(ex.amount, cur),
        status: ex.status,
        date: ex.expenseDate,
        extraLines: [
          `Cost Head: ${ex.costHead}`,
          `Mode: ${ex.paymentMode}`,
          `Description: ${ex.description}`
        ]
      }),
      pdfUrl: `/api/sites/${selectedSiteId}/exports/expenses/${ex.id}/pdf`,
      pdfFilename: `${ex.expenseNumber}.pdf`
    });
  }

  function openAdvanceWhatsApp(adv: {
    id: string;
    voucherNumber: string;
    paidDate: string;
    contractorName: string;
    contractorPhone?: string | null;
    workOrderNumber?: string | null;
    amount: number;
    paymentMode: string;
    paymentReference?: string | null;
    notes?: string | null;
  }) {
    if (!selectedSiteId) return;
    setWaPayload({
      title: `Share Advance Voucher — ${adv.voucherNumber}`,
      subtitle: `${adv.contractorName} · ${formatMoney(adv.amount, cur)}`,
      defaultPhone: adv.contractorPhone ?? '',
      defaultMessage: formatWhatsAppBillMessage({
        companyName: companyLabel,
        siteLabel,
        docTitle: 'ADVANCE PAYMENT VOUCHER',
        docNumber: adv.voucherNumber,
        partyLabel: 'Contractor',
        partyName: adv.contractorName,
        amount: formatMoney(adv.amount, cur),
        status: 'Paid',
        date: adv.paidDate,
        extraLines: [
          `Work Order: ${adv.workOrderNumber ?? 'General Advance'}`,
          `Payment Mode: ${adv.paymentMode}`,
          ...(adv.paymentReference ? [`Ref / UTR: ${adv.paymentReference}`] : []),
          ...(adv.notes ? [`Notes: ${adv.notes}`] : [])
        ]
      }),
      pdfUrl: `/api/sites/${selectedSiteId}/exports/advances/${adv.id}/pdf`,
      pdfFilename: `${adv.voucherNumber}.pdf`
    });
  }

  function handleAdvancePaid(msg: string, info: CreatedAdvanceInfo) {
    handleModalCreated(msg, 'advances');
    openAdvanceWhatsApp(info);
  }

  async function handleRejectBillSubmit(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId || !rejectBill) return;
    const ok = await runAction(
      () =>
        apiRequest(`/api/sites/${selectedSiteId}/ra-bills/${rejectBill.id}/reject`, {
          method: 'POST',
          body: JSON.stringify({ reason: rejectReason.trim() })
        }),
      `${rejectBill.billNumber} rejected.`
    );
    if (ok) {
      setRejectBill(null);
      setRejectReason('');
    }
  }

  async function handleVoidInvoice(inv: ClientInvoiceItem) {
    if (!selectedSiteId) return;
    if (!window.confirm(`Void client invoice ${inv.invoiceNumber}? This posts a reversal entry to the ledger.`)) {
      return;
    }
    await runAction(
      () => apiRequest(`/api/sites/${selectedSiteId}/client-invoices/${inv.id}/void`, { method: 'POST' }),
      `Voided invoice ${inv.invoiceNumber}.`
    );
  }

  async function handleCreateExpense(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId) return;
    const expNo = makeRef('EXP');
    const ok = await runAction(
      () =>
        apiRequest(`/api/sites/${selectedSiteId}/expenses`, {
          method: 'POST',
          body: JSON.stringify({
            expenseNumber: expNo,
            expenseDate: todayIso(),
            costHead: expCostHead.trim(),
            vendorName: expVendor.trim() || null,
            description: expDesc.trim(),
            amount: Number(expAmount),
            paymentMode: expMode
          })
        }),
      `Expense ${expNo} submitted for approval.`
    );
    if (ok) {
      setShowNewExp(false);
      setExpVendor('');
      setExpDesc('');
      setExpAmount('');
    }
  }

  const maxCost = Math.max(1, ...(summary?.byCostHead.map((c) => Math.abs(c.amount)) ?? [1]));

  return (
    <>
      <div className="page-header">
        <div>
          <h1>Finance & Billing</h1>
          <p>{selectedSite?.name} · Budget, cashflow, RA bills, advances, payouts & immutable ledger</p>
        </div>
        <div className="btn-group">
          <button
            type="button"
            className="btn"
            disabled={busy}
            onClick={() =>
              selectedSiteId &&
              void runAction(
                () => downloadProtectedFile(`/api/sites/${selectedSiteId}/exports/finance.xlsx`, `${selectedSite?.siteCode}_finance.xlsx`),
                'Finance workbook downloaded.'
              )
            }
          >
            <Download size={15} />
            Export finance.xlsx
          </button>
          {isFinance && (
            <button
              type="button"
              className="btn"
              disabled={busy || activeContractors.length === 0}
              onClick={() => setShowAdvance(true)}
            >
              <Plus size={15} />
              Pay Advance
            </button>
          )}
          {isManagement && (
            <button
              type="button"
              className="btn btn-primary"
              disabled={busy || billableWorkOrders.length === 0}
              title={billableWorkOrders.length === 0 ? 'Activate a work order first to draft an RA bill' : undefined}
              onClick={() => setShowNewBill(true)}
            >
              <Plus size={15} />
              New RA Bill
            </button>
          )}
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

      {summary && (
        <>
          <div className="kpi-grid">
            <div className="kpi-card">
              <div className="kpi-label">Accrued Cost vs Budget</div>
              <div className="kpi-value">{formatMoney(summary.budgetVsActual.totalAccruedCost, cur)}</div>
              <div className="kpi-sub">
                {summary.budgetVsActual.utilizationPercent}% of {formatMoney(summary.budgetVsActual.approvedBudget, cur)}
              </div>
              <div className="progress-track">
                <div className="progress-fill" style={{ width: `${Math.min(100, summary.budgetVsActual.utilizationPercent)}%` }} />
              </div>
            </div>
            <div className="kpi-card">
              <div className="kpi-label">Net Cashflow</div>
              <div className="kpi-value">{formatMoney(summary.cashflow.netCashflow, cur)}</div>
              <div className="kpi-sub">
                In {formatMoney(summary.cashflow.clientReceived, cur)} · Out {formatMoney(summary.cashflow.cashOutflow, cur)}
              </div>
            </div>
            <div className="kpi-card">
              <div className="kpi-label">Contractor Net Payable Due</div>
              <div className="kpi-value">{formatMoney(summary.contractorTotals.netPayableDue, cur)}</div>
              <div className="kpi-sub">
                Unrecovered Adv: {formatMoney(summary.contractorTotals.unrecoveredAdvances, cur)}
              </div>
            </div>
            <div className="kpi-card">
              <div className="kpi-label">Retention Held & TDS</div>
              <div className="kpi-value">{formatMoney(summary.contractorTotals.retentionHeldBalance, cur)}</div>
              <div className="kpi-sub">
                TDS Withheld: {formatMoney(summary.contractorTotals.tdsWithheld, cur)}
              </div>
            </div>
          </div>

          <div className="two-col">
            <div className="card">
              <div className="card-header"><h3>Cost Head Breakdown</h3></div>
              {summary.byCostHead.length === 0 ? (
                <div className="empty-state">No posted cost-head entries yet.</div>
              ) : (
                summary.byCostHead.map((c) => (
                  <div className="bar-row" key={c.costHead}>
                    <span>{c.costHead}</span>
                    <div className="progress-track" style={{ marginTop: 0 }}>
                      <div className="progress-fill" style={{ width: `${Math.max(4, (Math.abs(c.amount) / maxCost) * 100)}%` }} />
                    </div>
                    <span className="num">{formatMoney(c.amount, cur)}</span>
                  </div>
                ))
              )}
            </div>

            <div className="card">
              <div className="card-header"><h3>Pending Approvals & Receivables</h3></div>
              <div className="kpi-grid" style={{ gridTemplateColumns: 'repeat(3, 1fr)' }}>
                <div>
                  <div className="kpi-label">Pending RA Bills</div>
                  <div className="kpi-value">{summary.pendingApprovals.raBills}</div>
                </div>
                <div>
                  <div className="kpi-label">Pending Expenses</div>
                  <div className="kpi-value">{summary.pendingApprovals.expenses}</div>
                </div>
                <div>
                  <div className="kpi-label">Client Receivable</div>
                  <div className="kpi-value" style={{ fontSize: 16 }}>{formatMoney(summary.cashflow.clientReceivable, cur)}</div>
                </div>
              </div>
            </div>
          </div>
        </>
      )}

      <div className="card">
        <div className="tabs" style={{ marginBottom: 14 }}>
          <button type="button" className={`tab-btn ${subTab === 'bills' ? 'active' : ''}`} onClick={() => setSubTab('bills')}>
            RA Bills ({bills.length})
          </button>
          <button type="button" className={`tab-btn ${subTab === 'advances' ? 'active' : ''}`} onClick={() => setSubTab('advances')}>
            Advances ({advances.length})
          </button>
          <button type="button" className={`tab-btn ${subTab === 'expenses' ? 'active' : ''}`} onClick={() => setSubTab('expenses')}>
            Site Expenses ({expenses.length})
          </button>
          <button type="button" className={`tab-btn ${subTab === 'invoices' ? 'active' : ''}`} onClick={() => setSubTab('invoices')}>
            Client Invoices ({invoices.length})
          </button>
          <button type="button" className={`tab-btn ${subTab === 'ledger' ? 'active' : ''}`} onClick={() => setSubTab('ledger')}>
            Ledger ({ledger.length})
          </button>
        </div>

        {loading && <div className="empty-state">Refreshing finance data...</div>}

        {!loading && subTab === 'bills' && (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Bill #</th>
                  <th>Date</th>
                  <th>Contractor / WO</th>
                  <th className="num">Gross</th>
                  <th className="num">Net Payable</th>
                  <th className="num">Balance Due</th>
                  <th>Status</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {bills.length === 0 ? (
                  <tr><td colSpan={8} className="empty-state">No RA bills recorded yet.</td></tr>
                ) : bills.map((b) => {
                  const isMaker = b.createdByUserId === userId;
                  return (
                    <tr key={b.id}>
                      <td className="mono">{b.billNumber}</td>
                      <td>{b.billDate}</td>
                      <td>
                        <strong>{b.contractorName}</strong>
                        <div className="kpi-sub">{b.workOrderNumber}</div>
                      </td>
                      <td className="num">{formatMoney(b.grossWorkAmount, cur)}</td>
                      <td className="num">{formatMoney(b.netPayableAmount, cur)}</td>
                      <td className="num">{formatMoney(b.balanceDue, cur)}</td>
                      <td><span className={statusBadgeClass(b.status)}>{b.status}</span></td>
                      <td>
                        <div className="btn-group">
                          {b.status === 'Draft' && isManagement && (
                            <button
                              type="button"
                              className="btn btn-sm"
                              disabled={busy}
                              onClick={() => void runAction(() => apiRequest(`/api/sites/${selectedSiteId}/ra-bills/${b.id}/submit`, { method: 'POST' }), `${b.billNumber} submitted.`)}
                            >
                              Submit
                            </button>
                          )}
                          {b.status === 'Submitted' && isManagement && (
                            <button
                              type="button"
                              className="btn btn-sm btn-primary"
                              disabled={busy || (isMaker && !isOwner)}
                              title={isMaker && !isOwner ? 'Maker cannot verify own bill' : 'Verify bill'}
                              onClick={() => void runAction(() => apiRequest(`/api/sites/${selectedSiteId}/ra-bills/${b.id}/verify`, { method: 'POST' }), `${b.billNumber} verified.`)}
                            >
                              <CheckCircle2 size={13} /> Verify
                            </button>
                          )}
                          {b.status === 'Verified' && isFinance && (
                            <button
                              type="button"
                              className="btn btn-sm btn-success"
                              disabled={busy || (isMaker && !isOwner)}
                              title={isMaker && !isOwner ? 'Maker cannot approve own bill' : 'Approve & post to ledger'}
                              onClick={() => void runAction(() => apiRequest(`/api/sites/${selectedSiteId}/ra-bills/${b.id}/approve`, { method: 'POST' }), `${b.billNumber} approved & posted to ledger.`)}
                            >
                              Approve
                            </button>
                          )}
                          {(b.status === 'Submitted' || b.status === 'Verified') && isFinance && (
                            <button
                              type="button"
                              className="btn btn-sm btn-danger"
                              disabled={busy}
                              onClick={() => {
                                setRejectReason('');
                                setRejectBill(b);
                              }}
                            >
                              <XCircle size={13} /> Reject
                            </button>
                          )}
                          {(b.status === 'Approved' || b.status === 'PartiallyPaid') && isFinance && b.balanceDue > 0 && (
                            <button
                              type="button"
                              className="btn btn-sm btn-primary"
                              disabled={busy}
                              onClick={() => setPayBill(b)}
                            >
                              Pay
                            </button>
                          )}
                          <button
                            type="button"
                            className="btn btn-sm"
                            disabled={busy}
                            onClick={() =>
                              void runAction(
                                () => downloadProtectedFile(`/api/sites/${selectedSiteId}/exports/ra-bills/${b.id}/pdf`, `${b.billNumber}.pdf`),
                                `Downloaded ${b.billNumber}.pdf`
                              )
                            }
                          >
                            <FileText size={13} /> PDF
                          </button>
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}

        {!loading && subTab === 'advances' && (
          <>
            {isFinance && (
              <div style={{ marginBottom: 10, display: 'flex', justifyContent: 'flex-end', gap: 8, flexWrap: 'wrap' }}>
                <button
                  type="button"
                  className="btn btn-sm"
                  disabled={busy || contractors.length === 0}
                  onClick={() => setShowRetention(true)}
                >
                  Release Retention
                </button>
                <button
                  type="button"
                  className="btn btn-primary btn-sm"
                  disabled={busy || activeContractors.length === 0}
                  onClick={() => setShowAdvance(true)}
                >
                  <Plus size={14} /> Pay Advance
                </button>
              </div>
            )}
            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th>Voucher #</th>
                    <th>Paid Date</th>
                    <th>Contractor / WO</th>
                    <th>Mode / Ref</th>
                    <th>Notes</th>
                    <th className="num">Amount</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {advances.length === 0 ? (
                    <tr><td colSpan={7} className="empty-state">No contractor advances recorded yet.</td></tr>
                  ) : advances.map((a) => (
                    <tr key={a.id}>
                      <td className="mono">{a.voucherNumber}</td>
                      <td>{a.paidDate}</td>
                      <td>
                        <strong>{a.contractorName}</strong>
                        <div className="kpi-sub">{a.workOrderNumber ?? 'General advance'}</div>
                      </td>
                      <td>
                        <span className="badge badge-neutral">{a.paymentMode}</span>
                        {a.paymentReference && <div className="kpi-sub mono">{a.paymentReference}</div>}
                      </td>
                      <td>{a.notes ?? '—'}</td>
                      <td className="num"><strong>{formatMoney(a.amount, cur)}</strong></td>
                      <td>
                        <div className="btn-group">
                          <button
                            type="button"
                            className="btn btn-sm"
                            disabled={busy}
                            onClick={() =>
                              void runAction(
                                () => downloadProtectedFile(`/api/sites/${selectedSiteId}/exports/advances/${a.id}/pdf`, `${a.voucherNumber}.pdf`),
                                `Downloaded ${a.voucherNumber}.pdf`
                              )
                            }
                          >
                            <FileText size={13} /> PDF
                          </button>
                          <button
                            type="button"
                            className="btn btn-sm btn-success"
                            disabled={busy}
                            onClick={() => openAdvanceWhatsApp(a)}
                          >
                            <MessageCircle size={13} /> WhatsApp
                          </button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </>
        )}

        {!loading && subTab === 'expenses' && (
          <>
            <div style={{ marginBottom: 10, display: 'flex', justifyContent: 'flex-end' }}>
              <button type="button" className="btn btn-primary btn-sm" onClick={() => setShowNewExp(true)}>
                <Plus size={14} /> Record Expense
              </button>
            </div>
            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th>Expense #</th>
                    <th>Date</th>
                    <th>Cost Head / Vendor</th>
                    <th>Description</th>
                    <th className="num">Amount</th>
                    <th>Status</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {expenses.length === 0 ? (
                    <tr><td colSpan={7} className="empty-state">No expenses recorded.</td></tr>
                  ) : expenses.map((ex) => {
                    const isMaker = ex.createdByUserId === userId;
                    return (
                      <tr key={ex.id}>
                        <td className="mono">{ex.expenseNumber}</td>
                        <td>{ex.expenseDate}</td>
                        <td>
                          <strong>{ex.costHead}</strong>
                          <div className="kpi-sub">{ex.vendorName ?? ex.paymentMode}</div>
                        </td>
                        <td>{ex.description}</td>
                        <td className="num">{formatMoney(ex.amount, cur)}</td>
                        <td><span className={statusBadgeClass(ex.status)}>{ex.status}</span></td>
                        <td>
                          <div className="btn-group">
                            {ex.status === 'PendingApproval' && isFinance && (
                              <button
                                type="button"
                                className="btn btn-sm btn-success"
                                disabled={busy || (isMaker && !isOwner)}
                                title={isMaker && !isOwner ? 'Maker cannot approve own expense' : 'Approve'}
                                onClick={() => void runAction(() => apiRequest(`/api/sites/${selectedSiteId}/expenses/${ex.id}/approve`, { method: 'POST' }), `${ex.expenseNumber} approved.`)}
                              >
                                Approve
                              </button>
                            )}
                            <button
                              type="button"
                              className="btn btn-sm"
                              disabled={busy}
                              onClick={() =>
                                void runAction(
                                  () => downloadProtectedFile(`/api/sites/${selectedSiteId}/exports/expenses/${ex.id}/pdf`, `${ex.expenseNumber}.pdf`),
                                  `Downloaded ${ex.expenseNumber}.pdf`
                                )
                              }
                            >
                              <FileText size={13} /> PDF
                            </button>
                            <button
                              type="button"
                              className="btn btn-sm"
                              disabled={busy}
                              onClick={() => openExpenseWhatsApp(ex)}
                            >
                              <MessageCircle size={13} /> WhatsApp
                            </button>
                          </div>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          </>
        )}

        {!loading && subTab === 'invoices' && (
          <>
            {isFinance && (
              <div style={{ marginBottom: 10, display: 'flex', justifyContent: 'flex-end' }}>
                <button type="button" className="btn btn-primary btn-sm" onClick={() => setShowNewInvoice(true)}>
                  <Plus size={14} /> Issue Invoice
                </button>
              </div>
            )}
            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th>Invoice #</th>
                    <th>Date / Due</th>
                    <th>Milestone</th>
                    <th className="num">Total</th>
                    <th className="num">Received</th>
                    <th className="num">Outstanding</th>
                    <th>Status</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {invoices.length === 0 ? (
                    <tr><td colSpan={8} className="empty-state">No client invoices issued yet.</td></tr>
                  ) : invoices.map((inv) => (
                    <tr key={inv.id}>
                      <td className="mono">{inv.invoiceNumber}</td>
                      <td>{inv.invoiceDate}<div className="kpi-sub">Due: {inv.dueDate ?? '—'}</div></td>
                      <td>{inv.milestoneTitle}</td>
                      <td className="num">{formatMoney(inv.totalAmount, cur)}</td>
                      <td className="num">{formatMoney(inv.receivedAmount, cur)}</td>
                      <td className="num">{formatMoney(inv.outstandingAmount, cur)}</td>
                      <td><span className={statusBadgeClass(inv.status)}>{inv.status}</span></td>
                      <td>
                        <div className="btn-group">
                          {isFinance && inv.status !== 'Paid' && inv.status !== 'Voided' && (
                            <button
                              type="button"
                              className="btn btn-sm btn-primary"
                              disabled={busy}
                              onClick={() => setRcptInvoice(inv)}
                            >
                              Record Receipt
                            </button>
                          )}
                          <button
                            type="button"
                            className="btn btn-sm"
                            disabled={busy}
                            onClick={() =>
                              void runAction(
                                () => downloadProtectedFile(`/api/sites/${selectedSiteId}/exports/client-invoices/${inv.id}/pdf`, `${inv.invoiceNumber}.pdf`),
                                `Downloaded ${inv.invoiceNumber}.pdf`
                              )
                            }
                          >
                            <FileText size={13} /> PDF
                          </button>
                          {inv.status !== 'Voided' && (
                            <button
                              type="button"
                              className="btn btn-sm btn-success"
                              disabled={busy}
                              onClick={() => openInvoiceWhatsApp(inv)}
                            >
                              <MessageCircle size={13} /> WhatsApp
                            </button>
                          )}
                          {isOwner && inv.status === 'Issued' && inv.receivedAmount === 0 && (
                            <button
                              type="button"
                              className="btn btn-sm btn-danger"
                              disabled={busy}
                              onClick={() => void handleVoidInvoice(inv)}
                            >
                              Void
                            </button>
                          )}
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </>
        )}

        {!loading && subTab === 'ledger' && (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Date</th>
                  <th>Type</th>
                  <th>Ref #</th>
                  <th>Contractor / Head</th>
                  <th>Description</th>
                  <th className="num">Amount</th>
                </tr>
              </thead>
              <tbody>
                {ledger.map((l) => (
                  <tr key={l.id}>
                    <td>{l.entryDate}</td>
                    <td><span className="badge badge-neutral">{l.entryType}</span></td>
                    <td className="mono">{l.referenceNumber}</td>
                    <td>{l.contractorName ?? l.costHead ?? '—'}</td>
                    <td>{l.description}</td>
                    <td className="num">{formatMoney(l.amount, cur)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {/* Extracted Finance & Billing Modals */}
      {selectedSiteId && showNewBill && (
        <CreateRaBillModal
          siteId={selectedSiteId}
          workOrders={workOrders}
          advances={advances}
          bills={bills}
          docs={docs}
          onClose={() => setShowNewBill(false)}
          onCreated={(msg) => handleModalCreated(msg, 'bills')}
        />
      )}

      {selectedSiteId && payBill && (
        <PayRaBillModal
          siteId={selectedSiteId}
          bill={payBill}
          onClose={() => setPayBill(null)}
          onCreated={(msg) => handleModalCreated(msg, 'bills')}
        />
      )}

      {selectedSiteId && showAdvance && (
        <CreateAdvanceModal
          siteId={selectedSiteId}
          contractors={contractors}
          workOrders={workOrders}
          onClose={() => setShowAdvance(false)}
          onCreated={(msg) => handleModalCreated(msg, 'advances')}
          onPaid={handleAdvancePaid}
        />
      )}

      {selectedSiteId && showRetention && (
        <ReleaseRetentionModal
          siteId={selectedSiteId}
          contractors={contractors}
          onClose={() => setShowRetention(false)}
          onCreated={(msg) => handleModalCreated(msg, 'ledger')}
        />
      )}

      {selectedSiteId && showNewInvoice && (
        <CreateClientInvoiceModal
          siteId={selectedSiteId}
          docs={docs}
          onClose={() => setShowNewInvoice(false)}
          onCreated={(msg) => handleModalCreated(msg, 'invoices')}
        />
      )}

      {selectedSiteId && rcptInvoice && (
        <RecordClientReceiptModal
          siteId={selectedSiteId}
          invoice={rcptInvoice}
          onClose={() => setRcptInvoice(null)}
          onCreated={(msg) => handleModalCreated(msg, 'invoices')}
        />
      )}

      {waPayload && (
        <WhatsAppShareModal
          payload={waPayload}
          onClose={() => setWaPayload(null)}
          onDone={(msg) => {
            setWaPayload(null);
            setNotice(msg);
          }}
        />
      )}

      {/* Reject RA Bill Modal */}
      {rejectBill && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>Reject RA Bill — {rejectBill.billNumber}</h3>
              <button type="button" className="btn btn-sm" onClick={() => setRejectBill(null)} disabled={busy}>
                <X size={15} />
              </button>
            </div>
            <form onSubmit={handleRejectBillSubmit}>
              <div className="field">
                <label>Reason *</label>
                <textarea
                  className="textarea"
                  value={rejectReason}
                  onChange={(e) => setRejectReason(e.target.value)}
                  placeholder="Measurement mismatch, missing supporting bill, etc."
                  required
                />
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setRejectBill(null)} disabled={busy}>Cancel</button>
                <button type="submit" className="btn btn-danger" disabled={busy}>Reject Bill</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* New Site Expense Modal */}
      {showNewExp && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>Record Site Expense</h3>
              <button type="button" className="btn btn-sm" onClick={() => setShowNewExp(false)} disabled={busy}>
                <X size={15} />
              </button>
            </div>
            <form onSubmit={handleCreateExpense}>
              <div className="form-grid">
                <div className="field">
                  <label>Cost Head</label>
                  <input className="input" value={expCostHead} onChange={(e) => setExpCostHead(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Amount</label>
                  <input className="input" type="number" step="0.01" min="1" value={expAmount} onChange={(e) => setExpAmount(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Vendor Name</label>
                  <input className="input" value={expVendor} onChange={(e) => setExpVendor(e.target.value)} />
                </div>
                <div className="field">
                  <label>Payment Mode</label>
                  <select className="select" value={expMode} onChange={(e) => setExpMode(Number(e.target.value))}>
                    {PAYMENT_MODES.map((m) => <option key={m.value} value={m.value}>{m.label}</option>)}
                  </select>
                </div>
              </div>
              <div className="field">
                <label>Description</label>
                <textarea className="textarea" value={expDesc} onChange={(e) => setExpDesc(e.target.value)} required />
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setShowNewExp(false)} disabled={busy}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>Submit Expense</button>
              </div>
            </form>
          </div>
        </div>
      )}
    </>
  );
}