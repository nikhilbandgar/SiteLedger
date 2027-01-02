import { useCallback, useEffect, useState } from 'react';
import {
  AlertTriangle,
  ArrowRight,
  Building2,
  ClipboardCheck,
  IndianRupee,
  Package,
  RefreshCw,
  Users,
  Wallet
} from 'lucide-react';
import { apiRequest } from '../api';
import { useAuth } from '../AuthContext';
import { formatMoney } from '../format';
import type { NavTab } from './Layout';

interface DashboardSummary {
  asOfDate: string;
  scope: {
    companyWide: boolean;
    filteredSiteId: string | null;
    canViewFinance: boolean;
    canViewPayroll: boolean;
  };
  portfolio: {
    totalSites: number;
    activeSites: number;
    totalProjects: number;
    avgProjectCompletion: number;
    overdueMilestones: number;
    totalBudget: number;
  };
  finance: {
    accruedCost: number;
    budgetUsedPercent: number;
    totalCashIn: number;
    totalCashOut: number;
    netCashflow: number;
    clientReceivableDue: number;
    overdueClientReceivables: number;
    vendorPayableDue: number;
    overdueVendorInvoices: number;
    contractorPayableDue: number;
    retentionHeld: number;
    tdsWithheld: number;
    openPoValue: number;
  } | null;
  approvals: {
    pendingRaBills: number;
    pendingExpenses: number;
    pendingPurchaseOrders: number;
    pendingMaterialRequisitions: number;
    pendingLeaveRequests: number;
    pendingPayrollRuns: number;
    totalPending: number;
  };
  operations: {
    totalStockValue: number;
    lowStockItems: number;
    outOfStockItems: number;
    openSnags: number;
    overdueSnags: number;
    dprsToday: number;
  };
  workforce: {
    activeEmployees: number;
    presentToday: number;
    absentToday: number;
    onLeaveToday: number;
    unmarkedToday: number;
  };
  latestPayroll: {
    id: string;
    runNumber: string;
    year: number;
    month: number;
    status: string;
    employeeCount: number;
    totalGross: number;
    totalNetPayable: number;
    totalPaid: number;
    balanceDue: number;
  } | null;
  cashflowTrend: Array<{
    year: number;
    month: number;
    label: string;
    cashIn: number;
    cashOut: number;
    net: number;
  }>;
  sites: Array<{
    id: string;
    siteCode: string;
    name: string;
    status: string;
    approvedBudget: number;
    accruedCost: number;
    budgetUsedPercent: number;
    clientReceivable: number;
    totalPayableDue: number;
    lowStockItems: number;
    openSnags: number;
    staffCount: number;
  }>;
}

interface DashboardViewProps {
  selectedSiteId?: string | null;
  onNavigate?: (tab: NavTab) => void;
}

const MONTHS = [
  'Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun',
  'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'
];

function pillClass(status: string): string {
  switch (status) {
    case 'Active':
    case 'Paid':
    case 'Approved':
      return 'badge badge-ok';
    case 'PendingApproval':
    case 'PartiallyPaid':
    case 'OnHold':
      return 'badge badge-warn';
    case 'Rejected':
      return 'badge badge-bad';
    default:
      return 'badge badge-neutral';
  }
}

export function DashboardView({ selectedSiteId, onNavigate }: DashboardViewProps) {
  const { sites } = useAuth();
  const [scopeMode, setScopeMode] = useState<'all' | 'site'>('all');
  const [data, setData] = useState<DashboardSummary | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const activeSite = sites.find((s) => s.id === selectedSiteId);
  const querySiteId = scopeMode === 'site' && selectedSiteId ? selectedSiteId : null;

  const loadSummary = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const qs = querySiteId ? `?siteId=${encodeURIComponent(querySiteId)}` : '';
      const res = await apiRequest<DashboardSummary>(`/api/dashboard/summary${qs}`);
      setData(res);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load executive dashboard.');
    } finally {
      setLoading(false);
    }
  }, [querySiteId]);

  useEffect(() => {
    void loadSummary();
  }, [loadSummary]);

  const maxTrendValue = Math.max(
    1,
    ...(data?.cashflowTrend.flatMap((m) => [m.cashIn, m.cashOut]) ?? [1])
  );

  const approvalItems: Array<{ label: string; count: number; tab: NavTab }> = data
    ? [
        ...(data.scope.canViewFinance
          ? [
              { label: 'RA Bills Pending', count: data.approvals.pendingRaBills, tab: 'finance' as NavTab },
              { label: 'Site Expenses Pending', count: data.approvals.pendingExpenses, tab: 'finance' as NavTab }
            ]
          : []),
        { label: 'Purchase Orders', count: data.approvals.pendingPurchaseOrders, tab: 'procurement' as NavTab },
        { label: 'Material Requisitions', count: data.approvals.pendingMaterialRequisitions, tab: 'materials' as NavTab },
        { label: 'Leave Requests', count: data.approvals.pendingLeaveRequests, tab: 'employees' as NavTab },
        ...(data.scope.canViewPayroll
          ? [{ label: 'Payroll Runs', count: data.approvals.pendingPayrollRuns, tab: 'payroll' as NavTab }]
          : [])
      ]
    : [];

  return (
    <>
      <div className="page-header">
        <div>
          <h1>Executive Dashboard</h1>
          <p>
            {scopeMode === 'site' && activeSite
              ? `${activeSite.siteCode} — ${activeSite.name} · Live operational & financial pulse`
              : 'Company-wide portfolio health, cashflow, approvals, inventory & workforce'}
            {data?.asOfDate ? ` · As of ${data.asOfDate}` : ''}
          </p>
        </div>

        <div className="btn-group">
          {selectedSiteId && (
            <>
              <button
                type="button"
                className={`btn btn-sm ${scopeMode === 'all' ? 'btn-primary' : ''}`}
                onClick={() => setScopeMode('all')}
              >
                All Sites
              </button>
              <button
                type="button"
                className={`btn btn-sm ${scopeMode === 'site' ? 'btn-primary' : ''}`}
                onClick={() => setScopeMode('site')}
              >
                {activeSite?.siteCode ?? 'Current Site'}
              </button>
            </>
          )}
          <button
            type="button"
            className="btn btn-sm"
            disabled={loading}
            onClick={() => void loadSummary()}
          >
            <RefreshCw size={14} /> Refresh
          </button>
        </div>
      </div>

      {error && (
        <div className="alert alert-error">
          <span>{error}</span>
          <button type="button" className="btn btn-sm" onClick={() => setError(null)}>Dismiss</button>
        </div>
      )}

      {loading && !data ? (
        <div className="card">
          <div className="empty-state">Loading live KPIs...</div>
        </div>
      ) : data ? (
        <>
          {/* Top KPI Row */}
          <div
            style={{
              display: 'grid',
              gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))',
              gap: 14,
              marginBottom: 16
            }}
          >
            <div className="card" style={{ marginBottom: 0 }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                <span className="kpi-sub">Active Sites &amp; Projects</span>
                <Building2 size={16} />
              </div>
              <div style={{ fontSize: 22, fontWeight: 700, marginTop: 6 }}>
                {data.portfolio.activeSites} / {data.portfolio.totalSites} Sites
              </div>
              <div className="kpi-sub" style={{ marginTop: 4 }}>
                {data.portfolio.totalProjects} projects · Avg {data.portfolio.avgProjectCompletion}% complete
                {data.portfolio.overdueMilestones > 0 && ` · ${data.portfolio.overdueMilestones} overdue`}
              </div>
            </div>

            {data.finance && (
              <>
                <div className="card" style={{ marginBottom: 0 }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                    <span className="kpi-sub">Accrued Cost vs Budget</span>
                    <IndianRupee size={16} />
                  </div>
                  <div style={{ fontSize: 22, fontWeight: 700, marginTop: 6 }}>
                    {formatMoney(data.finance.accruedCost)}
                  </div>
                  <div className="kpi-sub" style={{ marginTop: 4 }}>
                    {data.finance.budgetUsedPercent}% of {formatMoney(data.portfolio.totalBudget)}
                  </div>
                  <div style={{ height: 6, background: '#e2e8f0', borderRadius: 4, marginTop: 8, overflow: 'hidden' }}>
                    <div
                      style={{
                        height: '100%',
                        width: `${Math.min(100, data.finance.budgetUsedPercent)}%`,
                        background: data.finance.budgetUsedPercent > 90 ? '#dc2626' : '#1e3a5f'
                      }}
                    />
                  </div>
                </div>

                <div className="card" style={{ marginBottom: 0 }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                    <span className="kpi-sub">Net Cashflow</span>
                    <IndianRupee size={16} />
                  </div>
                  <div
                    style={{
                      fontSize: 22,
                      fontWeight: 700,
                      marginTop: 6,
                      color: data.finance.netCashflow >= 0 ? '#15803d' : '#b91c1c'
                    }}
                  >
                    {formatMoney(data.finance.netCashflow)}
                  </div>
                  <div className="kpi-sub" style={{ marginTop: 4 }}>
                    In {formatMoney(data.finance.totalCashIn)} · Out {formatMoney(data.finance.totalCashOut)}
                  </div>
                </div>

                <div className="card" style={{ marginBottom: 0 }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                    <span className="kpi-sub">Receivables vs Payables</span>
                    <ClipboardCheck size={16} />
                  </div>
                  <div style={{ fontSize: 22, fontWeight: 700, marginTop: 6 }}>
                    {formatMoney(data.finance.clientReceivableDue)}
                  </div>
                  <div className="kpi-sub" style={{ marginTop: 4 }}>
                    Vendor Due: {formatMoney(data.finance.vendorPayableDue)} · Contractor Due: {formatMoney(data.finance.contractorPayableDue)}
                  </div>
                </div>
              </>
            )}

            <div className="card" style={{ marginBottom: 0 }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                <span className="kpi-sub">Stock &amp; Field Alerts</span>
                <Package size={16} />
              </div>
              <div style={{ fontSize: 22, fontWeight: 700, marginTop: 6 }}>
                {formatMoney(data.operations.totalStockValue)}
              </div>
              <div className="kpi-sub" style={{ marginTop: 4 }}>
                {data.operations.lowStockItems} low-stock · {data.operations.openSnags} open snags · {data.operations.dprsToday} DPR today
              </div>
            </div>

            <div className="card" style={{ marginBottom: 0 }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                <span className="kpi-sub">Today&apos;s Workforce</span>
                <Users size={16} />
              </div>
              <div style={{ fontSize: 22, fontWeight: 700, marginTop: 6 }}>
                {data.workforce.presentToday} / {data.workforce.activeEmployees} Present
              </div>
              <div className="kpi-sub" style={{ marginTop: 4 }}>
                Leave: {data.workforce.onLeaveToday} · Absent: {data.workforce.absentToday} · Unmarked: {data.workforce.unmarkedToday}
              </div>
            </div>
          </div>

          {/* Middle Row: Pending Approvals + Cashflow Trend / Latest Payroll */}
          <div
            style={{
              display: 'grid',
              gridTemplateColumns: 'repeat(auto-fit, minmax(340px, 1fr))',
              gap: 16,
              marginBottom: 16
            }}
          >
            {/* Pending Approvals Queue */}
            <div className="card" style={{ marginBottom: 0 }}>
              <div className="card-header">
                <div>
                  <h3>Pending Approvals Queue</h3>
                  <div className="kpi-sub">{data.approvals.totalPending} item(s) awaiting review</div>
                </div>
                {data.approvals.totalPending > 0 && (
                  <span className="badge badge-warn">
                    <AlertTriangle size={12} /> {data.approvals.totalPending} Open
                  </span>
                )}
              </div>

              <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
                {approvalItems.map((item) => (
                  <div
                    key={item.label}
                    style={{
                      display: 'flex',
                      alignItems: 'center',
                      justifyContent: 'space-between',
                      padding: '8px 10px',
                      border: '1px solid #e2e8f0',
                      borderRadius: 8
                    }}
                  >
                    <span>{item.label}</span>
                    <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                      <span className={item.count > 0 ? 'badge badge-warn' : 'badge badge-ok'}>
                        {item.count}
                      </span>
                      {onNavigate && (
                        <button
                          type="button"
                          className="btn btn-sm"
                          onClick={() => onNavigate(item.tab)}
                        >
                          Open <ArrowRight size={12} />
                        </button>
                      )}
                    </div>
                  </div>
                ))}
              </div>
            </div>

            {/* 6-Month Cashflow Trend */}
            {data.finance && (
              <div className="card" style={{ marginBottom: 0 }}>
                <div className="card-header">
                  <div>
                    <h3>6-Month Cashflow Trend</h3>
                    <div className="kpi-sub">Client Receipts (In) vs Payouts, Vendor, Expenses &amp; Payroll (Out)</div>
                  </div>
                </div>

                <div style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
                  {data.cashflowTrend.map((m) => (
                    <div key={`${m.year}-${m.month}`}>
                      <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 12, marginBottom: 4 }}>
                        <strong>{m.label}</strong>
                        <span className="kpi-sub">
                          In {formatMoney(m.cashIn)} · Out {formatMoney(m.cashOut)}
                        </span>
                      </div>
                      <div style={{ display: 'flex', flexDirection: 'column', gap: 3 }}>
                        <div style={{ height: 7, background: '#f1f5f9', borderRadius: 4, overflow: 'hidden' }}>
                          <div
                            style={{
                              height: '100%',
                              width: `${Math.round((m.cashIn / maxTrendValue) * 100)}%`,
                              background: '#16a34a'
                            }}
                          />
                        </div>
                        <div style={{ height: 7, background: '#f1f5f9', borderRadius: 4, overflow: 'hidden' }}>
                          <div
                            style={{
                              height: '100%',
                              width: `${Math.round((m.cashOut / maxTrendValue) * 100)}%`,
                              background: '#1e3a5f'
                            }}
                          />
                        </div>
                      </div>
                    </div>
                  ))}
                </div>
              </div>
            )}
          </div>

          {/* Latest Payroll Snapshot (Finance / HR / Owner) */}
          {data.scope.canViewPayroll && (
            <div className="card">
              <div className="card-header">
                <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                  <Wallet size={17} />
                  <div>
                    <h3>Latest Payroll Run</h3>
                    <div className="kpi-sub">
                      {data.latestPayroll
                        ? `${data.latestPayroll.runNumber} · ${MONTHS[data.latestPayroll.month - 1]} ${data.latestPayroll.year} · ${data.latestPayroll.employeeCount} employee(s)`
                        : 'No payroll runs generated yet'}
                    </div>
                  </div>
                </div>
                <div className="btn-group">
                  {data.latestPayroll && (
                    <span className={pillClass(data.latestPayroll.status)}>{data.latestPayroll.status}</span>
                  )}
                  {onNavigate && (
                    <button type="button" className="btn btn-sm" onClick={() => onNavigate('payroll')}>
                      Open Payroll <ArrowRight size={12} />
                    </button>
                  )}
                </div>
              </div>

              {data.latestPayroll && (
                <div
                  style={{
                    display: 'grid',
                    gridTemplateColumns: 'repeat(auto-fit, minmax(160px, 1fr))',
                    gap: 12
                  }}
                >
                  <div>
                    <div className="kpi-sub">Total Gross</div>
                    <strong>{formatMoney(data.latestPayroll.totalGross)}</strong>
                  </div>
                  <div>
                    <div className="kpi-sub">Net Payable</div>
                    <strong>{formatMoney(data.latestPayroll.totalNetPayable)}</strong>
                  </div>
                  <div>
                    <div className="kpi-sub">Disbursed</div>
                    <strong>{formatMoney(data.latestPayroll.totalPaid)}</strong>
                  </div>
                  <div>
                    <div className="kpi-sub">Balance Due</div>
                    <strong>{formatMoney(data.latestPayroll.balanceDue)}</strong>
                  </div>
                </div>
              )}
            </div>
          )}

          {/* Site Health Breakdown Table */}
          <div className="card">
            <div className="card-header">
              <div>
                <h3>Site Health Breakdown</h3>
                <div className="kpi-sub">Budget utilization, dues, stock alerts, open snags &amp; staff per site</div>
              </div>
            </div>

            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th>Site</th>
                    <th>Status</th>
                    <th className="num">Budget</th>
                    {data.scope.canViewFinance && <th className="num">Accrued Cost</th>}
                    {data.scope.canViewFinance && <th className="num">Receivable</th>}
                    {data.scope.canViewFinance && <th className="num">Payables Due</th>}
                    <th className="num">Low Stock</th>
                    <th className="num">Open Snags</th>
                    <th className="num">Staff</th>
                  </tr>
                </thead>
                <tbody>
                  {data.sites.length === 0 ? (
                    <tr>
                      <td colSpan={data.scope.canViewFinance ? 9 : 6} className="empty-state">
                        No sites available in your scope.
                      </td>
                    </tr>
                  ) : (
                    data.sites.map((s) => (
                      <tr key={s.id}>
                        <td>
                          <strong>{s.name}</strong>
                          <div className="kpi-sub mono">{s.siteCode}</div>
                        </td>
                        <td><span className={pillClass(s.status)}>{s.status}</span></td>
                        <td className="num">{formatMoney(s.approvedBudget)}</td>
                        {data.scope.canViewFinance && (
                          <td className="num">
                            <strong>{formatMoney(s.accruedCost)}</strong>
                            <div className="kpi-sub">{s.budgetUsedPercent}%</div>
                          </td>
                        )}
                        {data.scope.canViewFinance && <td className="num">{formatMoney(s.clientReceivable)}</td>}
                        {data.scope.canViewFinance && <td className="num">{formatMoney(s.totalPayableDue)}</td>}
                        <td className="num">
                          <span className={s.lowStockItems > 0 ? 'badge badge-warn' : 'badge badge-ok'}>
                            {s.lowStockItems}
                          </span>
                        </td>
                        <td className="num">
                          <span className={s.openSnags > 0 ? 'badge badge-warn' : 'badge badge-ok'}>
                            {s.openSnags}
                          </span>
                        </td>
                        <td className="num">{s.staffCount}</td>
                      </tr>
                    ))
                  )}
                </tbody>
              </table>
            </div>
          </div>
        </>
      ) : null}
    </>
  );
}