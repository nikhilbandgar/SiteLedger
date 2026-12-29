import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { CheckCircle2, FileText, Plus } from 'lucide-react';
import { apiRequest, downloadProtectedFile } from '../api';
import { useAuth } from '../AuthContext';
import { formatMoney, statusBadgeClass, todayIso } from '../format';
import {
  LABOUR_TRADES,
  SKILL_LEVELS,
  SNAG_SEVERITIES,
  WEATHER_OPTIONS,
  type ContractorItem,
  type DprItem,
  type MusterResponse,
  type SnagItem,
  type WorkOrderItem
} from '../types';

export function OperationsView() {
  const { session, selectedSiteId, selectedSite } = useAuth();
  const role = session?.user.role;
  const userId = session?.user.id;
  const isManagement = role === 'Owner' || role === 'ProjectManager';
  const canViewFinance = role === 'Owner' || role === 'ProjectManager' || role === 'Accountant';

  const [tab, setTab] = useState<'dpr' | 'muster' | 'snags' | 'wo'>('dpr');
  const [dprs, setDprs] = useState<DprItem[]>([]);
  const [muster, setMuster] = useState<MusterResponse | null>(null);
  const [snags, setSnags] = useState<SnagItem[]>([]);
  const [workOrders, setWorkOrders] = useState<WorkOrderItem[]>([]);
  const [contractors, setContractors] = useState<ContractorItem[]>([]);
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
      if (conList.length > 0 && !mContractor) setMContractor(conList[0].id);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load site operations.');
    }
  }, [selectedSiteId, mContractor]);

  useEffect(() => {
    void loadAll();
  }, [loadAll]);

  async function runAction(fn: () => Promise<unknown>, okMsg: string) {
    setError(null);
    setNotice(null);
    try {
      await fn();
      setNotice(okMsg);
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Operation failed.');
    }
  }

  async function handleCreateDpr(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId) return;
    await runAction(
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
    setShowDpr(false);
    setDprSummary('');
    setDprZone('');
  }

  async function handleUpsertMuster(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId) return;
    await runAction(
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
    setShowMuster(false);
  }

  async function handleCreateSnag(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId) return;
    await runAction(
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
    setShowSnag(false);
    setSnagTitle('');
    setSnagDesc('');
    setSnagZone('');
  }

  return (
    <>
      <div className="page-header">
        <div>
          <h1>Field Operations</h1>
          <p>{selectedSite?.name} · DPR logs, labour muster, snag list & work orders</p>
        </div>
        <div className="btn-group">
          <button type="button" className="btn btn-primary" onClick={() => setShowDpr(true)}>
            <Plus size={15} /> Log DPR
          </button>
          <button type="button" className="btn" onClick={() => setShowMuster(true)} disabled={contractors.length === 0}>
            <Plus size={15} /> Muster Entry
          </button>
          <button type="button" className="btn" onClick={() => setShowSnag(true)}>
            <Plus size={15} /> Raise Snag
          </button>
        </div>
      </div>

      {error && <div className="alert alert-error"><span>{error}</span><button className="btn btn-sm" onClick={() => setError(null)}>Dismiss</button></div>}
      {notice && <div className="alert alert-ok"><span>{notice}</span><button className="btn btn-sm" onClick={() => setNotice(null)}>OK</button></div>}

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
          <button type="button" className={`tab-btn ${tab === 'wo' ? 'active' : ''}`} onClick={() => setTab('wo')}>Work Orders</button>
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
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {dprs.length === 0 ? (
                  <tr><td colSpan={6} className="empty-state">No DPR entries yet.</td></tr>
                ) : dprs.map((d) => {
                  const isMaker = d.createdByUserId === userId;
                  return (
                    <tr key={d.id}>
                      <td>{d.reportDate}</td>
                      <td>{d.weather}<div className="kpi-sub">{d.zoneOrFloor ?? '—'}</div></td>
                      <td>{d.workSummary}</td>
                      <td className="num">{d.progressPercentDelta ?? '—'}</td>
                      <td><span className={statusBadgeClass(d.status)}>{d.status}</span></td>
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
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {snags.length === 0 ? (
                  <tr><td colSpan={6} className="empty-state">No snags raised.</td></tr>
                ) : snags.map((s) => (
                  <tr key={s.id}>
                    <td className="mono">{s.snagNumber}</td>
                    <td><strong>{s.title}</strong><div className="kpi-sub">{s.zoneOrFloor ?? s.description}</div></td>
                    <td><span className={statusBadgeClass(s.severity)}>{s.severity}</span></td>
                    <td>{s.assignedContractorName ?? 'Unassigned'}</td>
                    <td><span className={statusBadgeClass(s.status)}>{s.status}</span></td>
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
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {tab === 'wo' && (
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
                  <th>Export</th>
                </tr>
              </thead>
              <tbody>
                {workOrders.length === 0 ? (
                  <tr><td colSpan={7} className="empty-state">No work orders found.</td></tr>
                ) : workOrders.map((w) => (
                  <tr key={w.id}>
                    <td className="mono">{w.workOrderNumber}</td>
                    <td>{w.contractorName}</td>
                    <td>{w.scopeSummary}</td>
                    <td className="num">{w.retentionPercent}%</td>
                    <td className="num">{formatMoney(w.totalContractValue)}</td>
                    <td><span className={statusBadgeClass(w.status)}>{w.status}</span></td>
                    <td>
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
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {showDpr && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header"><h3>Log Daily Progress Report</h3></div>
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

      {showMuster && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header"><h3>Upsert Labour Muster Entry</h3></div>
            <form onSubmit={handleUpsertMuster}>
              <div className="form-grid">
                <div className="field">
                  <label>Contractor</label>
                  <select className="select" value={mContractor} onChange={(e) => setMContractor(e.target.value)} required>
                    {contractors.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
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

      {showSnag && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header"><h3>Raise Quality / Safety Snag</h3></div>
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
                    {contractors.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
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
    </>
  );
}