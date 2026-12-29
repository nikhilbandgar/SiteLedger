import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { CheckCircle2, Download, FileText, Plus, XCircle } from 'lucide-react';
import { apiRequest, downloadProtectedFile } from '../api';
import { useAuth } from '../AuthContext';
import { formatMoney, makeIdempotencyKey, makeRef, statusBadgeClass, todayIso } from '../format';
import {
  PAYMENT_MODES,
  type ClientInvoiceItem,
  type FinanceSummary,
  type LedgerEntryItem,
  type RaBillItem,
  type SiteExpenseItem,
  type WorkOrderItem
} from '../types';

export function FinanceDashboard() {
  const { session, selectedSiteId, selectedSite } = useAuth();
  const role = session?.user.role;
  const userId = session?.user.id;
  const isManagement = role === 'Owner' || role === 'ProjectManager';
  const isFinance = role === 'Owner' || role === 'Accountant';

  const [summary, setSummary] = useState<FinanceSummary | null>(null);
  const [bills, setBills] = useState<RaBillItem[]>([]);
  const [expenses, setExpenses] = useState<SiteExpenseItem[]>([]);
  const [invoices, setInvoices] = useState<ClientInvoiceItem[]>([]);
  const [ledger, setLedger] = useState<LedgerEntryItem[]>([]);
  const [workOrders, setWorkOrders] = useState<WorkOrderItem[]>([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [subTab, setSubTab] = useState<'bills' | 'expenses' | 'invoices' | 'ledger'>('bills');

  // Modals
  const [payBill, setPayBill] = useState<RaBillItem | null>(null);
  const [payAmount, setPayAmount] = useState('');
  const [payMode, setPayMode] = useState(1);
  const [payRef, setPayRef] = useState('');

  const [showNewBill, setShowNewBill] = useState(false);
  const [billWoId, setBillWoId] = useState('');
  const [billNumber, setBillNumber] = useState(() => makeRef('RA'));
  const [billGross, setBillGross] = useState('100000');
  const [billAdvRec, setBillAdvRec] = useState('0');
  const [billGst, setBillGst] = useState('18');
  const [billNotes, setBillNotes] = useState('');

  const [showNewExp, setShowNewExp] = useState(false);
  const [expCostHead, setExpCostHead] = useState('Site Utilities');
  const [expVendor, setExpVendor] = useState('');
  const [expDesc, setExpDesc] = useState('');
  const [expAmount, setExpAmount] = useState('');
  const [expMode, setExpMode] = useState(2);

  const [rcptInvoice, setRcptInvoice] = useState<ClientInvoiceItem | null>(null);
  const [rcptAmount, setRcptAmount] = useState('');
  const [rcptRef, setRcptRef] = useState('');

  const loadAll = useCallback(async () => {
    if (!selectedSiteId) return;
    setLoading(true);
    setError(null);
    try {
      const [sum, billList, expList, invList, ledList, woList] = await Promise.all([
        apiRequest<FinanceSummary>(`/api/sites/${selectedSiteId}/finance/summary`),
        apiRequest<RaBillItem[]>(`/api/sites/${selectedSiteId}/ra-bills`),
        apiRequest<SiteExpenseItem[]>(`/api/sites/${selectedSiteId}/expenses`),
        apiRequest<ClientInvoiceItem[]>(`/api/sites/${selectedSiteId}/client-invoices`),
        apiRequest<LedgerEntryItem[]>(`/api/sites/${selectedSiteId}/finance/ledger?take=100`),
        apiRequest<WorkOrderItem[]>(`/api/sites/${selectedSiteId}/work-orders`)
      ]);
      setSummary(sum);
      setBills(billList);
      setExpenses(expList);
      setInvoices(invList);
      setLedger(ledList);
      setWorkOrders(woList);
      if (woList.length > 0 && !billWoId) setBillWoId(woList[0].id);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load finance data.');
    } finally {
      setLoading(false);
    }
  }, [selectedSiteId, billWoId]);

  useEffect(() => {
    void loadAll();
  }, [loadAll]);

  const cur = summary?.currency ?? 'INR';

  async function runAction(fn: () => Promise<unknown>, okMsg: string) {
    setError(null);
    setNotice(null);
    try {
      await fn();
      setNotice(okMsg);
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Action failed.');
    }
  }

  async function handleCreateBill(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId) return;
    await runAction(
      () =>
        apiRequest(`/api/sites/${selectedSiteId}/ra-bills`, {
          method: 'POST',
          body: JSON.stringify({
            workOrderId: billWoId,
            billNumber: billNumber.trim(),
            billDate: todayIso(),
            grossWorkAmount: Number(billGross),
            advanceRecoveryAmount: Number(billAdvRec || 0),
            otherDeductionsAmount: 0,
            gstPercent: Number(billGst || 0),
            notes: billNotes.trim() || null
          })
        }),
      `RA Bill ${billNumber} created as Draft.`
    );
    setShowNewBill(false);
    setBillNumber(makeRef('RA'));
    setBillNotes('');
  }

  async function handlePaySubmit(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId || !payBill) return;
    const voucher = makeRef('PAY');
    await runAction(
      () =>
        apiRequest(`/api/sites/${selectedSiteId}/ra-bills/${payBill.id}/pay`, {
          method: 'POST',
          body: JSON.stringify({
            voucherNumber: voucher,
            paidDate: todayIso(),
            amount: Number(payAmount),
            paymentMode: payMode,
            paymentReference: payRef.trim() || null,
            notes: `Payout against ${payBill.billNumber}`,
            idempotencyKey: makeIdempotencyKey()
          })
        }),
      `Released ${formatMoney(Number(payAmount), cur)} against ${payBill.billNumber} (${voucher}).`
    );
    setPayBill(null);
    setPayRef('');
  }

  async function handleCreateExpense(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId) return;
    const expNo = makeRef('EXP');
    await runAction(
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
    setShowNewExp(false);
    setExpVendor('');
    setExpDesc('');
    setExpAmount('');
  }

  async function handleReceiptSubmit(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId || !rcptInvoice) return;
    const rcptNo = makeRef('RCPT');
    await runAction(
      () =>
        apiRequest(`/api/sites/${selectedSiteId}/client-invoices/${rcptInvoice.id}/receipts`, {
          method: 'POST',
          body: JSON.stringify({
            receiptNumber: rcptNo,
            receivedDate: todayIso(),
            amount: Number(rcptAmount),
            paymentMode: 1,
            paymentReference: rcptRef.trim() || null,
            notes: `Receipt against ${rcptInvoice.invoiceNumber}`,
            idempotencyKey: makeIdempotencyKey()
          })
        }),
      `Receipt ${rcptNo} recorded for ${rcptInvoice.invoiceNumber}.`
    );
    setRcptInvoice(null);
    setRcptRef('');
  }

  const maxCost = Math.max(1, ...(summary?.byCostHead.map((c) => Math.abs(c.amount)) ?? [1]));

  return (
    <>
      <div className="page-header">
        <div>
          <h1>Finance & Billing</h1>
          <p>{selectedSite?.name} · Budget, cashflow, RA bills, payouts & immutable ledger</p>
        </div>
        <div className="btn-group">
          <button
            type="button"
            className="btn"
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
          <button type="button" className="btn btn-primary" onClick={() => setShowNewBill(true)} disabled={workOrders.length === 0}>
            <Plus size={15} />
            New RA Bill
          </button>
        </div>
      </div>

      {error && <div className="alert alert-error"><span>{error}</span><button className="btn btn-sm" onClick={() => setError(null)}>Dismiss</button></div>}
      {notice && <div className="alert alert-ok"><span>{notice}</span><button className="btn btn-sm" onClick={() => setNotice(null)}>OK</button></div>}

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
                          {b.status === 'Draft' && (
                            <button type="button" className="btn btn-sm" onClick={() => void runAction(() => apiRequest(`/api/sites/${selectedSiteId}/ra-bills/${b.id}/submit`, { method: 'POST' }), `${b.billNumber} submitted.`)}>
                              Submit
                            </button>
                          )}
                          {b.status === 'Submitted' && isManagement && (
                            <button
                              type="button"
                              className="btn btn-sm btn-primary"
                              disabled={isMaker}
                              title={isMaker ? 'Maker cannot verify own bill' : 'Verify bill'}
                              onClick={() => void runAction(() => apiRequest(`/api/sites/${selectedSiteId}/ra-bills/${b.id}/verify`, { method: 'POST' }), `${b.billNumber} verified.`)}
                            >
                              <CheckCircle2 size={13} /> Verify
                            </button>
                          )}
                          {b.status === 'Verified' && isFinance && (
                            <>
                              <button
                                type="button"
                                className="btn btn-sm btn-success"
                                disabled={isMaker}
                                onClick={() => void runAction(() => apiRequest(`/api/sites/${selectedSiteId}/ra-bills/${b.id}/approve`, { method: 'POST' }), `${b.billNumber} approved & posted to ledger.`)}
                              >
                                Approve
                              </button>
                              <button
                                type="button"
                                className="btn btn-sm btn-danger"
                                onClick={() => void runAction(() => apiRequest(`/api/sites/${selectedSiteId}/ra-bills/${b.id}/reject`, { method: 'POST', body: JSON.stringify({ reason: 'Returned from review' }) }), `${b.billNumber} rejected.`)}
                              >
                                <XCircle size={13} /> Reject
                              </button>
                            </>
                          )}
                          {(b.status === 'Approved' || b.status === 'PartiallyPaid') && isFinance && b.balanceDue > 0 && (
                            <button
                              type="button"
                              className="btn btn-sm btn-primary"
                              onClick={() => {
                                setPayBill(b);
                                setPayAmount(String(b.balanceDue));
                              }}
                            >
                              Pay
                            </button>
                          )}
                          <button
                            type="button"
                            className="btn btn-sm"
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
                          {ex.status === 'PendingApproval' && isFinance && (
                            <button
                              type="button"
                              className="btn btn-sm btn-success"
                              disabled={isMaker}
                              title={isMaker ? 'Maker cannot approve own expense' : 'Approve'}
                              onClick={() => void runAction(() => apiRequest(`/api/sites/${selectedSiteId}/expenses/${ex.id}/approve`, { method: 'POST' }), `${ex.expenseNumber} approved.`)}
                            >
                              Approve
                            </button>
                          )}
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
                  <th>Action</th>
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
                      {isFinance && inv.status !== 'Paid' && inv.status !== 'Voided' && (
                        <button
                          type="button"
                          className="btn btn-sm btn-primary"
                          onClick={() => {
                            setRcptInvoice(inv);
                            setRcptAmount(String(inv.outstandingAmount));
                          }}
                        >
                          Record Receipt
                        </button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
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

      {/* New RA Bill Modal */}
      {showNewBill && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header"><h3>Draft New RA Bill</h3></div>
            <form onSubmit={handleCreateBill}>
              <div className="field">
                <label>Work Order</label>
                <select className="select" value={billWoId} onChange={(e) => setBillWoId(e.target.value)} required>
                  {workOrders.map((w) => (
                    <option key={w.id} value={w.id}>{w.workOrderNumber} — {w.contractorName}</option>
                  ))}
                </select>
              </div>
              <div className="form-grid">
                <div className="field">
                  <label>Bill Number</label>
                  <input className="input" value={billNumber} onChange={(e) => setBillNumber(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Gross Work Amount</label>
                  <input className="input" type="number" step="0.01" min="1" value={billGross} onChange={(e) => setBillGross(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Advance Recovery</label>
                  <input className="input" type="number" step="0.01" min="0" value={billAdvRec} onChange={(e) => setBillAdvRec(e.target.value)} />
                </div>
                <div className="field">
                  <label>GST %</label>
                  <input className="input" type="number" step="0.01" min="0" max="28" value={billGst} onChange={(e) => setBillGst(e.target.value)} />
                </div>
              </div>
              <div className="field">
                <label>Notes</label>
                <textarea className="textarea" value={billNotes} onChange={(e) => setBillNotes(e.target.value)} />
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setShowNewBill(false)}>Cancel</button>
                <button type="submit" className="btn btn-primary">Create Draft</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Pay RA Bill Modal */}
      {payBill && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header"><h3>Release Payout — {payBill.billNumber}</h3></div>
            <p className="kpi-sub" style={{ marginBottom: 12 }}>
              Remaining Balance: <strong>{formatMoney(payBill.balanceDue, cur)}</strong>
            </p>
            <form onSubmit={handlePaySubmit}>
              <div className="form-grid">
                <div className="field">
                  <label>Amount</label>
                  <input className="input" type="number" step="0.01" min="1" max={payBill.balanceDue} value={payAmount} onChange={(e) => setPayAmount(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Payment Mode</label>
                  <select className="select" value={payMode} onChange={(e) => setPayMode(Number(e.target.value))}>
                    {PAYMENT_MODES.map((m) => <option key={m.value} value={m.value}>{m.label}</option>)}
                  </select>
                </div>
              </div>
              <div className="field">
                <label>UTR / Reference</label>
                <input className="input" value={payRef} onChange={(e) => setPayRef(e.target.value)} placeholder="UTR-XXXX" />
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setPayBill(null)}>Cancel</button>
                <button type="submit" className="btn btn-success">Release Payment</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* New Expense Modal */}
      {showNewExp && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header"><h3>Record Site Expense</h3></div>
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
                <button type="button" className="btn" onClick={() => setShowNewExp(false)}>Cancel</button>
                <button type="submit" className="btn btn-primary">Submit Expense</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Record Client Receipt Modal */}
      {rcptInvoice && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header"><h3>Record Receipt — {rcptInvoice.invoiceNumber}</h3></div>
            <form onSubmit={handleReceiptSubmit}>
              <div className="field">
                <label>Amount (Outstanding: {formatMoney(rcptInvoice.outstandingAmount, cur)})</label>
                <input className="input" type="number" step="0.01" min="1" max={rcptInvoice.outstandingAmount} value={rcptAmount} onChange={(e) => setRcptAmount(e.target.value)} required />
              </div>
              <div className="field">
                <label>NEFT / UTR Reference</label>
                <input className="input" value={rcptRef} onChange={(e) => setRcptRef(e.target.value)} />
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setRcptInvoice(null)}>Cancel</button>
                <button type="submit" className="btn btn-success">Save Receipt</button>
              </div>
            </form>
          </div>
        </div>
      )}
    </>
  );
}