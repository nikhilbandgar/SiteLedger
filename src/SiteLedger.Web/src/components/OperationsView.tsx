import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { CheckCircle2, FileText, Pencil, Plus, Trash2, X } from 'lucide-react';
import { apiRequest, downloadProtectedFile } from '../api';
import { useAuth } from '../AuthContext';
import { formatMoney, makeIdempotencyKey, makeRef, statusBadgeClass, todayIso } from '../format';
import {
  LABOUR_TRADES,
  SKILL_LEVELS,
  SNAG_SEVERITIES,
  WEATHER_OPTIONS,
  WORK_ORDER_STATUS_VALUES,
  type BoqResponse,
  type ContractorItem,
  type DprItem,
  type MusterResponse,
  type SnagItem,
  type WorkOrderItem
} from '../types';

interface WoLineDraft {
  key: string;
  boqItemId: string;
  description: string;
  unit: string;
  quantity: string;
  agreedRate: string;
}

function emptyWoLine(): WoLineDraft {
  return {
    key: makeIdempotencyKey(),
    boqItemId: '',
    description: '',
    unit: 'Sqft',
    quantity: '1',
    agreedRate: '0'
  };
}

export function OperationsView() {
  const { session, selectedSiteId, selectedSite } = useAuth();
  const role = session?.user.role;
  const userId = session?.user.id;
  const isOwner = role === 'Owner';
  const isManagement = role === 'Owner' || role === 'ProjectManager';
  const canViewFinance = role === 'Owner' || role === 'ProjectManager' || role === 'Accountant';
  const canFieldWrite = role === 'Owner' || role === 'ProjectManager' || role === 'SiteEngineer';

  const [tab, setTab] = useState<'dpr' | 'muster' | 'snags' | 'wo' | 'contractors'>('dpr');
  const [dprs, setDprs] = useState<DprItem[]>([]);
  const [muster, setMuster] = useState<MusterResponse | null>(null);
  const [snags, setSnags] = useState<SnagItem[]>([]);
  const [workOrders, setWorkOrders] = useState<WorkOrderItem[]>([]);
  const [contractors, setContractors] = useState<ContractorItem[]>([]);
  const [boqItems, setBoqItems] = useState<BoqResponse['items']>([]);
  const [contractorSearch, setContractorSearch] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // DPR Form
  const [showDpr, setShowDpr] = useState(false);
  const [dprDate, setDprDate] = useState(todayIso);
  const [dprWeather, setDprWeather] = useState(1);
  const [dprZone, setDprZone] = useState('');
  const [dprSummary, setDprSummary] = useState('');
  const [dprDelta, setDprDelta] = useState('1.0');

  // Muster Form
  const [showMuster, setShowMuster] = useState(false);
  const [mContractor, setMContractor] = useState('');
  const [mDate, setMDate] = useState(todayIso);
  const [mTrade, setMTrade] = useState(1);
  const [mSkill, setMSkill] = useState(3);
  const [mCount, setMCount] = useState('6');
  const [mRate, setMRate] = useState('900');

  // Snag Form
  const [showSnag, setShowSnag] = useState(false);
  const [snagTitle, setSnagTitle] = useState('');
  const [snagDesc, setSnagDesc] = useState('');
  const [snagZone, setSnagZone] = useState('');
  const [snagSev, setSnagSev] = useState(3);
  const [snagContractor, setSnagContractor] = useState('');

  // Contractor Form
  const [editingCon, setEditingCon] = useState<ContractorItem | 'new' | null>(null);
  const [cCode, setCCode] = useState('');
  const [cName, setCName] = useState('');
  const [cTrade, setCTrade] = useState('');
  const [cPerson, setCPerson] = useState('');
  const [cPhone, setCPhone] = useState('');
  const [cGst, setCGst] = useState('');
  const [cPan, setCPan] = useState('');
  const [cAddress, setCAddress] = useState('');
  const [cActive, setCActive] = useState(true);

  // Work Order Create Form
  const [showNewWo, setShowNewWo] = useState(false);
  const [woContractor, setWoContractor] = useState('');
  const [woNumber, setWoNumber] = useState('');
  const [woScope, setWoScope] = useState('');
  const [woRetention, setWoRetention] = useState('');
  const [woStart, setWoStart] = useState('');
  const [woEnd, setWoEnd] = useState('');
  const [woLines, setWoLines] = useState<WoLineDraft[]>([emptyWoLine()]);

  // Add Single Line to Draft Work Order
  const [addLineWo, setAddLineWo] = useState<WorkOrderItem | null>(null);
  const [extraLine, setExtraLine] = useState<WoLineDraft>(emptyWoLine);

  const activeContractors = contractors.filter((c) => c.isActive);

  const loadAll = useCallback(async () => {
    if (!selectedSiteId) return;
    setError(null);
    try {
      const [dprList, musterData, snagList, woList, conList] = await Promise.all([
        apiRequest<DprItem[]>(`/api/sites/${selectedSiteId}/dprs`),
        apiRequest<MusterResponse>(`/api/sites/${selectedSiteId}/muster`),
        apiRequest<SnagItem[]>(`/api/sites/${selectedSiteId}/snags`),
        apiRequest<WorkOrderItem[]>(`/api/sites/${selectedSiteId}/work-orders`),
        apiRequest<ContractorItem[]>('/api/contractors')
      ]);
      setDprs(dprList);
      setMuster(musterData);
      setSnags(snagList);
      setWorkOrders(woList);
      setContractors(conList);
      const firstActive = conList.find((c) => c.isActive)?.id ?? conList[0]?.id ?? '';
      setMContractor((prev) => prev || firstActive);
      setWoContractor((prev) => prev || firstActive);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load site operations.');
    }
  }, [selectedSiteId]);

  useEffect(() => {
    void loadAll();
  }, [loadAll]);

  async function loadBoqForPicker() {
    if (!selectedSiteId) return;
    try {
      const boqData = await apiRequest<BoqResponse>(`/api/sites/${selectedSiteId}/boq`);
      setBoqItems(boqData.items);
    } catch {
      setBoqItems([]);
    }
  }

  async function runAction(fn: () => Promise<unknown>, okMsg: string) {
    setError(null);
    setNotice(null);
    try {
      await fn();
      setNotice(okMsg);
      await loadAll();
      return true;
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Operation failed.');
      return false;
    }
  }

  async function handleCreateDpr(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId) return;
    const ok = await runAction(
      () =>
        apiRequest(`/api/sites/${selectedSiteId}/dprs`, {
          method: 'POST',
          body: JSON.stringify({
            reportDate: dprDate,
            weather: dprWeather,
            zoneOrFloor: dprZone.trim() || null,
            workSummary: dprSummary.trim(),
            progressPercentDelta: dprDelta ? Number(dprDelta) : null
          })
        }),
      `DPR created for ${dprDate}.`
    );
    if (ok) {
      setShowDpr(false);
      setDprSummary('');
      setDprZone('');
    }
  }

  async function handleUpsertMuster(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId) return;
    const ok = await runAction(
      () =>
        apiRequest(`/api/sites/${selectedSiteId}/muster`, {
          method: 'PUT',
          body: JSON.stringify({
            contractorId: mContractor,
            workDate: mDate,
            trade: mTrade,
            skillLevel: mSkill,
            workerCount: Number(mCount),
            dailyWageRate: Number(mRate),
            overtimeHours: 0
          })
        }),
      `Muster updated for ${mDate}.`
    );
    if (ok) setShowMuster(false);
  }

  async function handleCreateSnag(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId) return;
    const ok = await runAction(
      () =>
        apiRequest(`/api/sites/${selectedSiteId}/snags`, {
          method: 'POST',
          body: JSON.stringify({
            title: snagTitle.trim(),
            description: snagDesc.trim(),
            zoneOrFloor: snagZone.trim() || null,
            severity: snagSev,
            assignedContractorId: snagContractor || null
          })
        }),
      `Snag "${snagTitle}" logged.`
    );
    if (ok) {
      setShowSnag(false);
      setSnagTitle('');
      setSnagDesc('');
      setSnagZone('');
    }
  }

  function openNewContractor() {
    setCCode(makeRef('CON'));
    setCName('');
    setCTrade('');
    setCPerson('');
    setCPhone('');
    setCGst('');
    setCPan('');
    setCAddress('');
    setCActive(true);
    setEditingCon('new');
  }

  function openEditContractor(c: ContractorItem) {
    setCCode(c.contractorCode);
    setCName(c.name);
    setCTrade(c.tradeSpecialty);
    setCPerson(c.contactPerson ?? '');
    setCPhone(c.phone ?? '');
    setCGst(c.taxRegistrationNumber ?? '');
    setCPan(c.panNumber ?? '');
    setCAddress(c.address ?? '');
    setCActive(c.isActive);
    setEditingCon(c);
  }

  async function handleSaveContractor(e: FormEvent) {
    e.preventDefault();
    if (!editingCon) return;
    const payload = {
      contractorCode: cCode.trim().toUpperCase(),
      name: cName.trim(),
      tradeSpecialty: cTrade.trim(),
      contactPerson: cPerson.trim() || null,
      phone: cPhone.trim() || null,
      taxRegistrationNumber: cGst.trim().toUpperCase() || null,
      panNumber: cPan.trim().toUpperCase() || null,
      address: cAddress.trim() || null,
      isActive: cActive
    };
    const ok = await runAction(
      () =>
        editingCon === 'new'
          ? apiRequest('/api/contractors', { method: 'POST', body: JSON.stringify(payload) })
          : apiRequest(`/api/contractors/${editingCon.id}`, { method: 'PUT', body: JSON.stringify(payload) }),
      editingCon === 'new' ? `Added contractor ${payload.contractorCode}.` : `Updated contractor ${payload.contractorCode}.`
    );
    if (ok) setEditingCon(null);
  }

  async function handleDeleteContractor(c: ContractorItem) {
    if (!window.confirm(`Delete contractor "${c.contractorCode} — ${c.name}"?`)) return;
    await runAction(
      () => apiRequest(`/api/contractors/${c.id}`, { method: 'DELETE' }),
      `Deleted contractor ${c.contractorCode}.`
    );
  }

  function openNewWorkOrderModal() {
    setWoContractor(activeContractors[0]?.id ?? '');
    setWoNumber(makeRef('WO'));
    setWoScope('');
    setWoRetention('');
    setWoStart(todayIso());
    setWoEnd('');
    setWoLines([emptyWoLine()]);
    setShowNewWo(true);
    void loadBoqForPicker();
  }

  function updateWoLine(key: string, patch: Partial<WoLineDraft>) {
    setWoLines((prev) => prev.map((l) => (l.key === key ? { ...l, ...patch } : l)));
  }

  function applyBoqToLine(line: WoLineDraft, boqItemId: string): Partial<WoLineDraft> {
    const match = boqItems.find((b) => b.id === boqItemId);
    if (!match) return { boqItemId: '' };
    return {
      boqItemId,
      description: line.description.trim() ? line.description : match.description,
      unit: match.unit,
      agreedRate: String(match.unitRate)
    };
  }

  async function handleCreateWorkOrder(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId) return;
    if (woStart && woEnd && woEnd < woStart) {
      setError('Target end date must be on or after the start date.');
      return;
    }
    const payload = {
      contractorId: woContractor,
      workOrderNumber: woNumber.trim().toUpperCase(),
      scopeSummary: woScope.trim(),
      retentionPercent: woRetention.trim() === '' ? null : Number(woRetention),
      startDate: woStart || null,
      targetEndDate: woEnd || null,
      lines: woLines.map((l) => ({
        boqItemId: l.boqItemId || null,
        description: l.description.trim(),
        unit: l.unit.trim(),
        quantity: Number(l.quantity),
        agreedRate: Number(l.agreedRate || 0)
      }))
    };
    const ok = await runAction(
      () => apiRequest(`/api/sites/${selectedSiteId}/work-orders`, { method: 'POST', body: JSON.stringify(payload) }),
      `Created draft work order ${payload.workOrderNumber}.`
    );
    if (ok) setShowNewWo(false);
  }

  async function handleAddWoLine(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId || !addLineWo) return;
    const payload = {
      boqItemId: extraLine.boqItemId || null,
      description: extraLine.description.trim(),
      unit: extraLine.unit.trim(),
      quantity: Number(extraLine.quantity),
      agreedRate: Number(extraLine.agreedRate || 0)
    };
    const ok = await runAction(
      () =>
        apiRequest(`/api/sites/${selectedSiteId}/work-orders/${addLineWo.id}/lines`, {
          method: 'POST',
          body: JSON.stringify(payload)
        }),
      `Added line to ${addLineWo.workOrderNumber}.`
    );
    if (ok) {
      setAddLineWo(null);
      setExtraLine(emptyWoLine());
    }
  }

  async function handleWoStatus(wo: WorkOrderItem, nextStatus: number, label: string) {
    if (!selectedSiteId) return;
    if (label === 'Terminate' && !window.confirm(`Terminate work order ${wo.workOrderNumber}? This cannot be undone.`)) {
      return;
    }
    await runAction(
      () =>
        apiRequest(`/api/sites/${selectedSiteId}/work-orders/${wo.id}/status`, {
          method: 'PATCH',
          body: JSON.stringify({ status: nextStatus })
        }),
      `${wo.workOrderNumber} updated to ${label === 'Activate' ? 'Active' : label === 'Complete' ? 'Completed' : 'Terminated'}.`
    );
  }

  const woPreviewTotal = woLines.reduce((sum, l) => sum + Number(l.quantity || 0) * Number(l.agreedRate || 0), 0);

  const filteredContractors = contractors.filter((c) => {
    const q = contractorSearch.trim().toLowerCase();
    if (!q) return true;
    return (
      c.name.toLowerCase().includes(q) ||
      c.contractorCode.toLowerCase().includes(q) ||
      c.tradeSpecialty.toLowerCase().includes(q)
    );
  });

  return (
    <>
      <div className="page-header">
        <div>
          <h1>Field Operations</h1>
          <p>{selectedSite?.name} · DPR logs, labour muster, snag list, work orders & contractors</p>
        </div>
        {canFieldWrite && (
          <div className="btn-group">
            <button type="button" className="btn btn-primary" onClick={() => setShowDpr(true)}>
              <Plus size={15} /> Log DPR
            </button>
            <button type="button" className="btn" onClick={() => setShowMuster(true)} disabled={activeContractors.length === 0}>
              <Plus size={15} /> Muster Entry
            </button>
            <button type="button" className="btn" onClick={() => setShowSnag(true)}>
              <Plus size={15} /> Raise Snag
            </button>
          </div>
        )}
      </div>

      {error && <div className="alert alert-error"><span>{error}</span><button type="button" className="btn btn-sm" onClick={() => setError(null)}>Dismiss</button></div>}
      {notice && <div className="alert alert-ok"><span>{notice}</span><button type="button" className="btn btn-sm" onClick={() => setNotice(null)}>OK</button></div>}

      <div className="kpi-grid">
        <div className="kpi-card">
          <div className="kpi-label">Daily Progress Reports</div>
          <div className="kpi-value">{dprs.length}</div>
        </div>
        <div className="kpi-card">
          <div className="kpi-label">Total Man-Days</div>
          <div className="kpi-value">{muster?.totalManDays ?? 0}</div>
          <div className="kpi-sub">Base Wage: {formatMoney(muster?.totalBaseWageAmount ?? 0)}</div>
        </div>
        <div className="kpi-card">
          <div className="kpi-label">Open / Assigned Snags</div>
          <div className="kpi-value">{snags.filter((s) => s.status !== 'Verified').length}</div>
        </div>
        <div className="kpi-card">
          <div className="kpi-label">Active Work Orders</div>
          <div className="kpi-value">{workOrders.filter((w) => w.status === 'Active').length}</div>
        </div>
      </div>

      <div className="card">
        <div className="tabs" style={{ marginBottom: 14 }}>
          <button type="button" className={`tab-btn ${tab === 'dpr' ? 'active' : ''}`} onClick={() => setTab('dpr')}>DPR Logs</button>
          <button type="button" className={`tab-btn ${tab === 'muster' ? 'active' : ''}`} onClick={() => setTab('muster')}>Labour Muster</button>
          <button type="button" className={`tab-btn ${tab === 'snags' ? 'active' : ''}`} onClick={() => setTab('snags')}>Snag List</button>
          <button type="button" className={`tab-btn ${tab === 'wo' ? 'active' : ''}`} onClick={() => setTab('wo')}>Work Orders ({workOrders.length})</button>
          <button type="button" className={`tab-btn ${tab === 'contractors' ? 'active' : ''}`} onClick={() => setTab('contractors')}>Contractors ({contractors.length})</button>
        </div>

        {tab === 'dpr' && (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Date</th>
                  <th>Weather / Zone</th>
                  <th>Work Summary</th>
                  <th className="num">Delta %</th>
                  <th>Status</th>
                  {canFieldWrite && <th>Actions</th>}
                </tr>
              </thead>
              <tbody>
                {dprs.length === 0 ? (
                  <tr><td colSpan={canFieldWrite ? 6 : 5} className="empty-state">No DPR entries yet.</td></tr>
                ) : dprs.map((d) => {
                  const isMaker = d.createdByUserId === userId;
                  return (
                    <tr key={d.id}>
                      <td>{d.reportDate}</td>
                      <td>{d.weather}<div className="kpi-sub">{d.zoneOrFloor ?? '—'}</div></td>
                      <td>{d.workSummary}</td>
                      <td className="num">{d.progressPercentDelta ?? '—'}</td>
                      <td><span className={statusBadgeClass(d.status)}>{d.status}</span></td>
                      {canFieldWrite && (
                        <td>
                          <div className="btn-group">
                            {d.status === 'Draft' && (
                              <button type="button" className="btn btn-sm" onClick={() => void runAction(() => apiRequest(`/api/sites/${selectedSiteId}/dprs/${d.id}/submit`, { method: 'POST' }), `DPR ${d.reportDate} submitted.`)}>
                                Submit
                              </button>
                            )}
                            {d.status === 'Submitted' && isManagement && (
                              <button
                                type="button"
                                className="btn btn-sm btn-success"
                                disabled={isMaker}
                                onClick={() => void runAction(() => apiRequest(`/api/sites/${selectedSiteId}/dprs/${d.id}/verify`, { method: 'POST' }), `DPR ${d.reportDate} verified.`)}
                              >
                                <CheckCircle2 size={13} /> Verify
                              </button>
                            )}
                          </div>
                        </td>
                      )}
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}

        {tab === 'muster' && (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Date</th>
                  <th>Contractor</th>
                  <th>Trade / Skill</th>
                  <th className="num">Workers</th>
                  <th className="num">Daily Rate</th>
                  <th className="num">Base Wage</th>
                  <th className="num">OT Hrs</th>
                </tr>
              </thead>
              <tbody>
                {!muster || muster.entries.length === 0 ? (
                  <tr><td colSpan={7} className="empty-state">No muster entries recorded.</td></tr>
                ) : muster.entries.map((m) => (
                  <tr key={m.id}>
                    <td>{m.workDate}</td>
                    <td>{m.contractorName}</td>
                    <td>{m.trade}<div className="kpi-sub">{m.skillLevel}</div></td>
                    <td className="num">{m.workerCount}</td>
                    <td className="num">{formatMoney(m.dailyWageRate)}</td>
                    <td className="num">{formatMoney(m.baseWageAmount)}</td>
                    <td className="num">{m.overtimeHours}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {tab === 'snags' && (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Snag #</th>
                  <th>Title / Zone</th>
                  <th>Severity</th>
                  <th>Assigned To</th>
                  <th>Status</th>
                  {canFieldWrite && <th>Actions</th>}
                </tr>
              </thead>
              <tbody>
                {snags.length === 0 ? (
                  <tr><td colSpan={canFieldWrite ? 6 : 5} className="empty-state">No snags raised.</td></tr>
                ) : snags.map((s) => (
                  <tr key={s.id}>
                    <td className="mono">{s.snagNumber}</td>
                    <td><strong>{s.title}</strong><div className="kpi-sub">{s.zoneOrFloor ?? s.description}</div></td>
                    <td><span className={statusBadgeClass(s.severity)}>{s.severity}</span></td>
                    <td>{s.assignedContractorName ?? 'Unassigned'}</td>
                    <td><span className={statusBadgeClass(s.status)}>{s.status}</span></td>
                    {canFieldWrite && (
                      <td>
                        <div className="btn-group">
                          {(s.status === 'Open' || s.status === 'Assigned' || s.status === 'Reopened') && (
                            <button
                              type="button"
                              className="btn btn-sm"
                              onClick={() =>
                                void runAction(
                                  () => apiRequest(`/api/sites/${selectedSiteId}/snags/${s.id}/rectify`, { method: 'PATCH', body: JSON.stringify({ resolutionNotes: 'Rectified on site' }) }),
                                  `${s.snagNumber} marked Rectified.`
                                )
                              }
                            >
                              Mark Rectified
                            </button>
                          )}
                          {s.status === 'Rectified' && isManagement && (
                            <button
                              type="button"
                              className="btn btn-sm btn-success"
                              onClick={() => void runAction(() => apiRequest(`/api/sites/${selectedSiteId}/snags/${s.id}/verify`, { method: 'PATCH' }), `${s.snagNumber} verified.`)}
                            >
                              Verify
                            </button>
                          )}
                        </div>
                      </td>
                    )}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {tab === 'wo' && (
          <>
            {isManagement && (
              <div style={{ display: 'flex', justifyContent: 'flex-end', marginBottom: 10 }}>
                <button
                  type="button"
                  className="btn btn-primary btn-sm"
                  disabled={activeContractors.length === 0}
                  onClick={openNewWorkOrderModal}
                >
                  <Plus size={14} /> New Work Order
                </button>
              </div>
            )}
            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th>WO #</th>
                    <th>Contractor</th>
                    <th>Scope</th>
                    <th className="num">Retention %</th>
                    <th className="num">Contract Value</th>
                    <th>Status</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {workOrders.length === 0 ? (
                    <tr><td colSpan={7} className="empty-state">No work orders found.</td></tr>
                  ) : workOrders.map((w) => (
                    <tr key={w.id}>
                      <td className="mono">{w.workOrderNumber}</td>
                      <td>{w.contractorName}</td>
                      <td>
                        {w.scopeSummary}
                        <div className="kpi-sub">{w.lineCount} line{w.lineCount === 1 ? '' : 's'}</div>
                      </td>
                      <td className="num">{w.retentionPercent}%</td>
                      <td className="num">{formatMoney(w.totalContractValue)}</td>
                      <td><span className={statusBadgeClass(w.status)}>{w.status}</span></td>
                      <td>
                        <div className="btn-group">
                          {isManagement && w.status === 'Draft' && (
                            <>
                              <button
                                type="button"
                                className="btn btn-sm"
                                onClick={() => {
                                  setExtraLine(emptyWoLine());
                                  setAddLineWo(w);
                                  void loadBoqForPicker();
                                }}
                              >
                                <Plus size={13} /> Line
                              </button>
                              <button
                                type="button"
                                className="btn btn-sm btn-success"
                                onClick={() => void handleWoStatus(w, WORK_ORDER_STATUS_VALUES.Active, 'Activate')}
                              >
                                Activate
                              </button>
                              <button
                                type="button"
                                className="btn btn-sm btn-danger"
                                onClick={() => void handleWoStatus(w, WORK_ORDER_STATUS_VALUES.Terminated, 'Terminate')}
                              >
                                Terminate
                              </button>
                            </>
                          )}
                          {isManagement && w.status === 'Active' && (
                            <>
                              <button
                                type="button"
                                className="btn btn-sm btn-success"
                                onClick={() => void handleWoStatus(w, WORK_ORDER_STATUS_VALUES.Completed, 'Complete')}
                              >
                                Complete
                              </button>
                              <button
                                type="button"
                                className="btn btn-sm btn-danger"
                                onClick={() => void handleWoStatus(w, WORK_ORDER_STATUS_VALUES.Terminated, 'Terminate')}
                              >
                                Terminate
                              </button>
                            </>
                          )}
                          {canViewFinance && (
                            <button
                              type="button"
                              className="btn btn-sm"
                              onClick={() =>
                                void runAction(
                                  () => downloadProtectedFile(`/api/sites/${selectedSiteId}/exports/work-orders/${w.id}/pdf`, `${w.workOrderNumber}.pdf`),
                                  `Downloaded ${w.workOrderNumber}.pdf`
                                )
                              }
                            >
                              <FileText size={13} /> PDF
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

        {tab === 'contractors' && (
          <>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 10, marginBottom: 10, flexWrap: 'wrap' }}>
              <input
                className="input"
                style={{ maxWidth: 280 }}
                value={contractorSearch}
                onChange={(e) => setContractorSearch(e.target.value)}
                placeholder="Search code, name, or trade..."
              />
              {isManagement && (
                <button type="button" className="btn btn-primary btn-sm" onClick={openNewContractor}>
                  <Plus size={14} /> New Contractor
                </button>
              )}
            </div>
            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th>Code</th>
                    <th>Name</th>
                    <th>Trade</th>
                    <th>Contact</th>
                    <th>GST / PAN</th>
                    <th className="num">WOs</th>
                    <th>Status</th>
                    {isManagement && <th>Actions</th>}
                  </tr>
                </thead>
                <tbody>
                  {filteredContractors.length === 0 ? (
                    <tr><td colSpan={isManagement ? 8 : 7} className="empty-state">No contractors found.</td></tr>
                  ) : filteredContractors.map((c) => (
                    <tr key={c.id}>
                      <td className="mono">{c.contractorCode}</td>
                      <td>
                        <strong>{c.name}</strong>
                        {c.address && <div className="kpi-sub">{c.address}</div>}
                      </td>
                      <td>{c.tradeSpecialty}</td>
                      <td>
                        {c.contactPerson ?? '—'}
                        {c.phone && <div className="kpi-sub">{c.phone}</div>}
                      </td>
                      <td className="mono">
                        {c.taxRegistrationNumber ?? '—'}
                        {c.panNumber && <div className="kpi-sub">{c.panNumber}</div>}
                      </td>
                      <td className="num">{c.workOrderCount}</td>
                      <td><span className={c.isActive ? 'badge badge-ok' : 'badge badge-neutral'}>{c.isActive ? 'Active' : 'Inactive'}</span></td>
                      {isManagement && (
                        <td>
                          <div className="btn-group">
                            <button type="button" className="btn btn-sm" onClick={() => openEditContractor(c)}>
                              <Pencil size={13} />
                            </button>
                            {isOwner && (
                              <button type="button" className="btn btn-sm btn-danger" onClick={() => void handleDeleteContractor(c)}>
                                <Trash2 size={13} />
                              </button>
                            )}
                          </div>
                        </td>
                      )}
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </>
        )}
      </div>

      {/* DPR Modal */}
      {showDpr && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>Log Daily Progress Report</h3>
              <button type="button" className="btn btn-sm" onClick={() => setShowDpr(false)}><X size={15} /></button>
            </div>
            <form onSubmit={handleCreateDpr}>
              <div className="form-grid">
                <div className="field">
                  <label>Report Date</label>
                  <input type="date" className="input" value={dprDate} onChange={(e) => setDprDate(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Weather</label>
                  <select className="select" value={dprWeather} onChange={(e) => setDprWeather(Number(e.target.value))}>
                    {WEATHER_OPTIONS.map((w) => <option key={w.value} value={w.value}>{w.label}</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>Zone / Floor</label>
                  <input className="input" value={dprZone} onChange={(e) => setDprZone(e.target.value)} placeholder="Tower A — 3rd Slab" />
                </div>
                <div className="field">
                  <label>Progress Delta %</label>
                  <input className="input" type="number" step="0.1" min="0" max="100" value={dprDelta} onChange={(e) => setDprDelta(e.target.value)} />
                </div>
              </div>
              <div className="field">
                <label>Work Summary</label>
                <textarea className="textarea" value={dprSummary} onChange={(e) => setDprSummary(e.target.value)} required />
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setShowDpr(false)}>Cancel</button>
                <button type="submit" className="btn btn-primary">Save Draft DPR</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Muster Modal */}
      {showMuster && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>Upsert Labour Muster Entry</h3>
              <button type="button" className="btn btn-sm" onClick={() => setShowMuster(false)}><X size={15} /></button>
            </div>
            <form onSubmit={handleUpsertMuster}>
              <div className="form-grid">
                <div className="field">
                  <label>Contractor</label>
                  <select className="select" value={mContractor} onChange={(e) => setMContractor(e.target.value)} required>
                    {activeContractors.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>Work Date</label>
                  <input type="date" className="input" value={mDate} onChange={(e) => setMDate(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Trade</label>
                  <select className="select" value={mTrade} onChange={(e) => setMTrade(Number(e.target.value))}>
                    {LABOUR_TRADES.map((t) => <option key={t.value} value={t.value}>{t.label}</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>Skill Level</label>
                  <select className="select" value={mSkill} onChange={(e) => setMSkill(Number(e.target.value))}>
                    {SKILL_LEVELS.map((s) => <option key={s.value} value={s.value}>{s.label}</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>Worker Count</label>
                  <input className="input" type="number" min="1" value={mCount} onChange={(e) => setMCount(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Daily Wage Rate</label>
                  <input className="input" type="number" step="0.01" min="0" value={mRate} onChange={(e) => setMRate(e.target.value)} required />
                </div>
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setShowMuster(false)}>Cancel</button>
                <button type="submit" className="btn btn-primary">Save Entry</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Snag Modal */}
      {showSnag && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>Raise Quality / Safety Snag</h3>
              <button type="button" className="btn btn-sm" onClick={() => setShowSnag(false)}><X size={15} /></button>
            </div>
            <form onSubmit={handleCreateSnag}>
              <div className="field">
                <label>Title</label>
                <input className="input" value={snagTitle} onChange={(e) => setSnagTitle(e.target.value)} required />
              </div>
              <div className="form-grid">
                <div className="field">
                  <label>Severity</label>
                  <select className="select" value={snagSev} onChange={(e) => setSnagSev(Number(e.target.value))}>
                    {SNAG_SEVERITIES.map((s) => <option key={s.value} value={s.value}>{s.label}</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>Zone / Floor</label>
                  <input className="input" value={snagZone} onChange={(e) => setSnagZone(e.target.value)} />
                </div>
                <div className="field">
                  <label>Assign Contractor (optional)</label>
                  <select className="select" value={snagContractor} onChange={(e) => setSnagContractor(e.target.value)}>
                    <option value="">Unassigned</option>
                    {activeContractors.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
                  </select>
                </div>
              </div>
              <div className="field">
                <label>Description</label>
                <textarea className="textarea" value={snagDesc} onChange={(e) => setSnagDesc(e.target.value)} required />
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setShowSnag(false)}>Cancel</button>
                <button type="submit" className="btn btn-primary">Raise Snag</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Contractor Modal */}
      {editingCon && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>{editingCon === 'new' ? 'New Contractor' : `Edit Contractor — ${editingCon.contractorCode}`}</h3>
              <button type="button" className="btn btn-sm" onClick={() => setEditingCon(null)}><X size={15} /></button>
            </div>
            <form onSubmit={handleSaveContractor}>
              <div className="form-grid">
                <div className="field">
                  <label>Contractor Code *</label>
                  <input className="input" maxLength={32} value={cCode} onChange={(e) => setCCode(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Trade Specialty *</label>
                  <input className="input" maxLength={80} value={cTrade} onChange={(e) => setCTrade(e.target.value)} placeholder="RCC / MEP / Masonry" required />
                </div>
              </div>
              <div className="field">
                <label>Company / Contractor Name *</label>
                <input className="input" maxLength={160} value={cName} onChange={(e) => setCName(e.target.value)} required />
              </div>
              <div className="form-grid">
                <div className="field">
                  <label>Contact Person</label>
                  <input className="input" value={cPerson} onChange={(e) => setCPerson(e.target.value)} />
                </div>
                <div className="field">
                  <label>Phone</label>
                  <input className="input" maxLength={24} value={cPhone} onChange={(e) => setCPhone(e.target.value)} />
                </div>
                <div className="field">
                  <label>GST / Tax Reg #</label>
                  <input className="input" maxLength={40} value={cGst} onChange={(e) => setCGst(e.target.value)} />
                </div>
                <div className="field">
                  <label>PAN Number</label>
                  <input className="input" maxLength={20} value={cPan} onChange={(e) => setCPan(e.target.value)} />
                </div>
              </div>
              <div className="field">
                <label>Address</label>
                <textarea className="textarea" value={cAddress} onChange={(e) => setCAddress(e.target.value)} />
              </div>
              <label style={{ display: 'inline-flex', alignItems: 'center', gap: 6, marginBottom: 10, cursor: 'pointer' }}>
                <input type="checkbox" checked={cActive} onChange={(e) => setCActive(e.target.checked)} />
                Active contractor
              </label>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setEditingCon(null)}>Cancel</button>
                <button type="submit" className="btn btn-primary">{editingCon === 'new' ? 'Create Contractor' : 'Save Changes'}</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* New Work Order Modal */}
      {showNewWo && (
        <div className="modal-backdrop">
          <div className="modal-card" style={{ maxWidth: 820 }}>
            <div className="card-header">
              <h3>Create Draft Work Order</h3>
              <button type="button" className="btn btn-sm" onClick={() => setShowNewWo(false)}><X size={15} /></button>
            </div>
            <form onSubmit={handleCreateWorkOrder}>
              <div className="form-grid">
                <div className="field">
                  <label>Contractor *</label>
                  <select className="select" value={woContractor} onChange={(e) => setWoContractor(e.target.value)} required>
                    {activeContractors.map((c) => <option key={c.id} value={c.id}>{c.contractorCode} — {c.name}</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>Work Order # *</label>
                  <input className="input" maxLength={40} value={woNumber} onChange={(e) => setWoNumber(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Retention % (blank = default)</label>
                  <input className="input" type="number" step="0.01" min="0" max="25" value={woRetention} onChange={(e) => setWoRetention(e.target.value)} placeholder="Company default" />
                </div>
                <div className="field">
                  <label>Start Date</label>
                  <input type="date" className="input" value={woStart} onChange={(e) => setWoStart(e.target.value)} />
                </div>
                <div className="field">
                  <label>Target End Date</label>
                  <input type="date" className="input" value={woEnd} onChange={(e) => setWoEnd(e.target.value)} />
                </div>
              </div>
              <div className="field">
                <label>Scope Summary *</label>
                <textarea className="textarea" maxLength={500} value={woScope} onChange={(e) => setWoScope(e.target.value)} required />
              </div>

              <div className="card-header" style={{ marginTop: 12 }}>
                <h3>Line Items</h3>
                <button type="button" className="btn btn-sm" onClick={() => setWoLines((prev) => [...prev, emptyWoLine()])}>
                  <Plus size={13} /> Add Line
                </button>
              </div>

              {woLines.map((line) => (
                <div key={line.key} style={{ border: '1px solid var(--border-light)', borderRadius: 8, padding: 10, marginBottom: 8 }}>
                  <div className="form-grid">
                    <div className="field">
                      <label>BOQ Link (optional)</label>
                      <select
                        className="select"
                        value={line.boqItemId}
                        onChange={(e) => updateWoLine(line.key, applyBoqToLine(line, e.target.value))}
                      >
                        <option value="">None (custom line)</option>
                        {boqItems.map((b) => (
                          <option key={b.id} value={b.id}>{b.itemCode} — {b.description}</option>
                        ))}
                      </select>
                    </div>
                    <div className="field">
                      <label>Description *</label>
                      <input
                        className="input"
                        maxLength={400}
                        value={line.description}
                        onChange={(e) => updateWoLine(line.key, { description: e.target.value })}
                        required
                      />
                    </div>
                    <div className="field">
                      <label>Unit *</label>
                      <input
                        className="input"
                        maxLength={24}
                        value={line.unit}
                        onChange={(e) => updateWoLine(line.key, { unit: e.target.value })}
                        required
                      />
                    </div>
                    <div className="field">
                      <label>Qty *</label>
                      <input
                        className="input"
                        type="number"
                        step="0.001"
                        min="0.001"
                        value={line.quantity}
                        onChange={(e) => updateWoLine(line.key, { quantity: e.target.value })}
                        required
                      />
                    </div>
                    <div className="field">
                      <label>Agreed Rate *</label>
                      <input
                        className="input"
                        type="number"
                        step="0.01"
                        min="0"
                        value={line.agreedRate}
                        onChange={(e) => updateWoLine(line.key, { agreedRate: e.target.value })}
                        required
                      />
                    </div>
                  </div>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                    <span className="kpi-sub">
                      Line Amount: <strong>{formatMoney(Number(line.quantity || 0) * Number(line.agreedRate || 0))}</strong>
                    </span>
                    {woLines.length > 1 && (
                      <button
                        type="button"
                        className="btn btn-sm btn-danger"
                        onClick={() => setWoLines((prev) => prev.filter((x) => x.key !== line.key))}
                      >
                        <Trash2 size={13} /> Remove
                      </button>
                    )}
                  </div>
                </div>
              ))}

              <div className="kpi-sub" style={{ marginBottom: 8 }}>
                Total Contract Value Preview: <strong>{formatMoney(woPreviewTotal)}</strong>
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setShowNewWo(false)}>Cancel</button>
                <button type="submit" className="btn btn-primary">Create Work Order</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Add Line to Existing Draft Work Order */}
      {addLineWo && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>Add Line — {addLineWo.workOrderNumber}</h3>
              <button type="button" className="btn btn-sm" onClick={() => setAddLineWo(null)}><X size={15} /></button>
            </div>
            <form onSubmit={handleAddWoLine}>
              <div className="field">
                <label>BOQ Link (optional)</label>
                <select
                  className="select"
                  value={extraLine.boqItemId}
                  onChange={(e) => setExtraLine((prev) => ({ ...prev, ...applyBoqToLine(prev, e.target.value) }))}
                >
                  <option value="">None (custom line)</option>
                  {boqItems.map((b) => (
                    <option key={b.id} value={b.id}>{b.itemCode} — {b.description}</option>
                  ))}
                </select>
              </div>
              <div className="field">
                <label>Description *</label>
                <input
                  className="input"
                  maxLength={400}
                  value={extraLine.description}
                  onChange={(e) => setExtraLine((prev) => ({ ...prev, description: e.target.value }))}
                  required
                />
              </div>
              <div className="form-grid">
                <div className="field">
                  <label>Unit *</label>
                  <input className="input" maxLength={24} value={extraLine.unit} onChange={(e) => setExtraLine((prev) => ({ ...prev, unit: e.target.value }))} required />
                </div>
                <div className="field">
                  <label>Qty *</label>
                  <input className="input" type="number" step="0.001" min="0.001" value={extraLine.quantity} onChange={(e) => setExtraLine((prev) => ({ ...prev, quantity: e.target.value }))} required />
                </div>
                <div className="field">
                  <label>Agreed Rate *</label>
                  <input className="input" type="number" step="0.01" min="0" value={extraLine.agreedRate} onChange={(e) => setExtraLine((prev) => ({ ...prev, agreedRate: e.target.value }))} required />
                </div>
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setAddLineWo(null)}>Cancel</button>
                <button type="submit" className="btn btn-primary">Add Line</button>
              </div>
            </form>
          </div>
        </div>
      )}
    </>
  );
}