import { type FormEvent, useCallback, useEffect, useState } from 'react';
import {
  ArrowLeftRight,
  CheckCircle2,
  Fuel,
  Pencil,
  Plus,
  RefreshCw,
  Truck,
  Wrench,
  X
} from 'lucide-react';
import { apiRequest } from '../api';
import { useAuth } from '../AuthContext';
import { formatMoney } from '../format';

interface EquipmentSummary {
  totalFleet: number;
  ownedCount: number;
  rentedCount: number;
  deployedCount: number;
  availableCount: number;
  underMaintenanceCount: number;
  serviceDueCount: number;
  openMaintenanceTickets: number;
  totalRunningHours: number;
  totalFuelLiters: number;
  totalFuelCost: number;
  totalUsageOrRentalCost: number;
  totalMaintenanceCost: number;
  totalEquipmentSpend: number;
}

interface EquipmentRow {
  id: string;
  equipmentCode: string;
  name: string;
  category: string;
  makeModel: string | null;
  registrationNumber: string | null;
  ownershipType: string;
  rentalVendorName: string | null;
  purchaseDate: string | null;
  purchaseCost: number;
  hourlyRate: number;
  dailyRentalRate: number;
  status: string;
  currentSiteId: string | null;
  currentSiteCode: string | null;
  currentSiteName: string | null;
  currentMeterHours: number;
  lastServiceDate: string | null;
  nextServiceDueDate: string | null;
  nextServiceDueHours: number | null;
  isServiceDue: boolean;
  totalLoggedHours: number;
  totalFuelCost: number;
  totalUsageOrRentalCost: number;
  totalMaintenanceCost: number;
  notes: string | null;
}

interface UsageLogRow {
  id: string;
  logDate: string;
  equipmentId: string;
  equipmentCode: string;
  equipmentName: string;
  siteId: string;
  siteCode: string;
  siteName: string;
  startMeterHours: number | null;
  endMeterHours: number | null;
  runningHours: number;
  idleHours: number;
  fuelLiters: number;
  fuelRatePerLiter: number;
  fuelCost: number;
  usageOrRentalCost: number;
  totalDayCost: number;
  operatorName: string | null;
  workDescription: string | null;
}

interface MaintenanceRow {
  id: string;
  equipmentId: string;
  equipmentCode: string;
  equipmentName: string;
  siteId: string | null;
  siteCode: string | null;
  maintenanceType: string;
  status: string;
  serviceDate: string;
  completedDate: string | null;
  meterHoursAtService: number;
  nextDueDate: string | null;
  nextDueHours: number | null;
  workshopOrVendor: string | null;
  cost: number;
  description: string;
}

interface EquipmentViewProps {
  selectedSiteId?: string | null;
}

const CATEGORIES = [
  'Excavator',
  'Concrete Mixer',
  'Tower Crane',
  'Diesel Generator',
  'Transit Mixer',
  'Bar Bending / Cutting',
  'Vibrator / Compactor',
  'Dumper / Tipper',
  'Scaffolding / Hoist',
  'Other'
];

function badgeForStatus(status: string): string {
  switch (status) {
    case 'Available':
    case 'Completed':
      return 'badge badge-ok';
    case 'Deployed':
    case 'InProgress':
    case 'Scheduled':
      return 'badge badge-warn';
    case 'UnderMaintenance':
    case 'OutOfService':
      return 'badge badge-bad';
    default:
      return 'badge badge-neutral';
  }
}

export function EquipmentView({ selectedSiteId }: EquipmentViewProps) {
  const { session, sites } = useAuth();
  const role = session?.user?.role ?? '';
  const canManage = ['Owner', 'SuperAdmin', 'ProjectManager', 'PurchaseManager', 'Storekeeper'].includes(role);
  const canLog = canManage || role === 'SiteEngineer';

  const todayIso = new Date().toISOString().slice(0, 10);

  const [tab, setTab] = useState<'fleet' | 'logs' | 'maintenance'>('fleet');
  const [siteFilter, setSiteFilter] = useState<string>('');
  const [statusFilter, setStatusFilter] = useState<string>('');
  const [ownershipFilter, setOwnershipFilter] = useState<string>('');

  const [summary, setSummary] = useState<EquipmentSummary | null>(null);
  const [fleet, setFleet] = useState<EquipmentRow[]>([]);
  const [logs, setLogs] = useState<UsageLogRow[]>([]);
  const [maint, setMaint] = useState<MaintenanceRow[]>([]);
  const [loading, setLoading] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // Add/Edit Equipment Modal
  const [eqModalOpen, setEqModalOpen] = useState(false);
  const [editEq, setEditEq] = useState<EquipmentRow | null>(null);
  const [eqCode, setEqCode] = useState('');
  const [eqName, setEqName] = useState('');
  const [eqCat, setEqCat] = useState('Excavator');
  const [eqModel, setEqModel] = useState('');
  const [eqReg, setEqReg] = useState('');
  const [eqOwn, setEqOwn] = useState('Owned');
  const [eqVendorName, setEqVendorName] = useState('');
  const [eqHourly, setEqHourly] = useState('0');
  const [eqDaily, setEqDaily] = useState('0');
  const [eqMeter, setEqMeter] = useState('0');
  const [eqNextDate, setEqNextDate] = useState('');
  const [eqNextHours, setEqNextHours] = useState('');
  const [eqNotes, setEqNotes] = useState('');

  // Deploy Modal
  const [deployTarget, setDeployTarget] = useState<EquipmentRow | null>(null);
  const [depSiteId, setDepSiteId] = useState('');
  const [depDate, setDepDate] = useState(todayIso);
  const [depOperator, setDepOperator] = useState('');
  const [depNotes, setDepNotes] = useState('');

  // Usage Log Modal
  const [logModalOpen, setLogModalOpen] = useState(false);
  const [logEqId, setLogEqId] = useState('');
  const [logSiteId, setLogSiteId] = useState('');
  const [logDate, setLogDate] = useState(todayIso);
  const [logStart, setLogStart] = useState('');
  const [logEnd, setLogEnd] = useState('');
  const [logRunHrs, setLogRunHrs] = useState('8');
  const [logIdleHrs, setLogIdleHrs] = useState('0');
  const [logFuel, setLogFuel] = useState('0');
  const [logFuelRate, setLogFuelRate] = useState('92');
  const [logOperator, setLogOperator] = useState('');
  const [logDesc, setLogDesc] = useState('');

  // Maintenance Modal
  const [maintModalOpen, setMaintModalOpen] = useState(false);
  const [mEqId, setMEqId] = useState('');
  const [mType, setMType] = useState('Preventive');
  const [mStatus, setMStatus] = useState('InProgress');
  const [mDate, setMDate] = useState(todayIso);
  const [mNextDate, setMNextDate] = useState('');
  const [mNextHours, setMNextHours] = useState('');
  const [mWorkshop, setMWorkshop] = useState('');
  const [mCost, setMCost] = useState('0');
  const [mDesc, setMDesc] = useState('');

  // Complete Maintenance Modal
  const [completeTarget, setCompleteTarget] = useState<MaintenanceRow | null>(null);
  const [compDate, setCompDate] = useState(todayIso);
  const [compCost, setCompCost] = useState('0');
  const [compNextDate, setCompNextDate] = useState('');
  const [compNextHours, setCompNextHours] = useState('');

  const loadAll = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const qs = new URLSearchParams();
      if (siteFilter) qs.set('siteId', siteFilter);
      if (statusFilter) qs.set('status', statusFilter);
      if (ownershipFilter) qs.set('ownershipType', ownershipFilter);

      const siteQs = siteFilter ? `?siteId=${encodeURIComponent(siteFilter)}` : '';
      const [sumData, fleetData, logData, maintData] = await Promise.all([
        apiRequest<EquipmentSummary>(`/api/equipment/summary${siteQs}`),
        apiRequest<EquipmentRow[]>(`/api/equipment${qs.toString() ? `?${qs}` : ''}`),
        apiRequest<UsageLogRow[]>(`/api/equipment/logs${siteQs}`),
        apiRequest<MaintenanceRow[]>('/api/equipment/maintenance')
      ]);
      setSummary(sumData);
      setFleet(fleetData);
      setLogs(logData);
      setMaint(maintData);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load equipment data.');
    } finally {
      setLoading(false);
    }
  }, [siteFilter, statusFilter, ownershipFilter]);

  useEffect(() => {
    void loadAll();
  }, [loadAll]);

  function openNewEquipment() {
    setEditEq(null);
    setEqCode('');
    setEqName('');
    setEqCat('Excavator');
    setEqModel('');
    setEqReg('');
    setEqOwn('Owned');
    setEqVendorName('');
    setEqHourly('0');
    setEqDaily('0');
    setEqMeter('0');
    setEqNextDate('');
    setEqNextHours('');
    setEqNotes('');
    setEqModalOpen(true);
  }

  function openEditEquipment(row: EquipmentRow) {
    setEditEq(row);
    setEqCode(row.equipmentCode);
    setEqName(row.name);
    setEqCat(row.category);
    setEqModel(row.makeModel ?? '');
    setEqReg(row.registrationNumber ?? '');
    setEqOwn(row.ownershipType);
    setEqVendorName(row.rentalVendorName ?? '');
    setEqHourly(String(row.hourlyRate));
    setEqDaily(String(row.dailyRentalRate));
    setEqMeter(String(row.currentMeterHours));
    setEqNextDate(row.nextServiceDueDate ?? '');
    setEqNextHours(row.nextServiceDueHours !== null ? String(row.nextServiceDueHours) : '');
    setEqNotes(row.notes ?? '');
    setEqModalOpen(true);
  }

  async function handleSaveEquipment(ev: FormEvent) {
    ev.preventDefault();
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const payload = {
        equipmentCode: eqCode.trim() || null,
        name: eqName.trim(),
        category: eqCat,
        makeModel: eqModel.trim() || null,
        registrationNumber: eqReg.trim() || null,
        ownershipType: eqOwn,
        rentalVendorId: null,
        rentalVendorName: eqOwn === 'Rented' ? eqVendorName.trim() || null : null,
        purchaseDate: null,
        purchaseCost: 0,
        hourlyRate: Number(eqHourly || 0),
        dailyRentalRate: Number(eqDaily || 0),
        status: editEq ? editEq.status : 'Available',
        currentMeterHours: Number(eqMeter || 0),
        lastServiceDate: editEq?.lastServiceDate ?? null,
        nextServiceDueDate: eqNextDate || null,
        nextServiceDueHours: eqNextHours ? Number(eqNextHours) : null,
        notes: eqNotes.trim() || null
      };

      if (editEq) {
        await apiRequest(`/api/equipment/${editEq.id}`, { method: 'PUT', body: JSON.stringify(payload) });
        setNotice(`Updated ${editEq.equipmentCode}.`);
      } else {
        await apiRequest('/api/equipment', { method: 'POST', body: JSON.stringify(payload) });
        setNotice(`Registered equipment "${eqName.trim()}".`);
      }
      setEqModalOpen(false);
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to save equipment.');
    } finally {
      setBusy(false);
    }
  }

  function openDeployModal(row: EquipmentRow) {
    setDeployTarget(row);
    setDepSiteId(row.currentSiteId ?? selectedSiteId ?? sites[0]?.id ?? '');
    setDepDate(todayIso);
    setDepOperator('');
    setDepNotes('');
  }

  async function handleDeploy(ev: FormEvent) {
    ev.preventDefault();
    if (!deployTarget || !depSiteId) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      await apiRequest(`/api/equipment/${deployTarget.id}/deploy`, {
        method: 'POST',
        body: JSON.stringify({
          siteId: depSiteId,
          deployedFrom: depDate,
          operatorName: depOperator.trim() || null,
          dailyRateSnapshot: deployTarget.dailyRentalRate,
          notes: depNotes.trim() || null
        })
      });
      setNotice(`Deployed ${deployTarget.equipmentCode} to site.`);
      setDeployTarget(null);
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Deployment failed.');
    } finally {
      setBusy(false);
    }
  }

  async function handleDemobilize(row: EquipmentRow) {
    if (!window.confirm(`Return ${row.equipmentCode} (${row.name}) from ${row.currentSiteCode ?? 'site'} to Yard?`)) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      await apiRequest(`/api/equipment/${row.id}/demobilize`, {
        method: 'POST',
        body: JSON.stringify({ deployedTo: todayIso, notes: 'Returned to yard' })
      });
      setNotice(`Returned ${row.equipmentCode} to yard (Available).`);
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to return equipment.');
    } finally {
      setBusy(false);
    }
  }

  function openLogModal(row?: EquipmentRow) {
    const eq = row ?? fleet[0];
    setLogEqId(eq?.id ?? '');
    setLogSiteId(eq?.currentSiteId ?? selectedSiteId ?? sites[0]?.id ?? '');
    setLogDate(todayIso);
    setLogStart(eq ? String(eq.currentMeterHours) : '');
    setLogEnd('');
    setLogRunHrs('8');
    setLogIdleHrs('0');
    setLogFuel('0');
    setLogFuelRate('92');
    setLogOperator('');
    setLogDesc('');
    setLogModalOpen(true);
  }

  async function handleSaveUsageLog(ev: FormEvent) {
    ev.preventDefault();
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      await apiRequest('/api/equipment/logs', {
        method: 'POST',
        body: JSON.stringify({
          equipmentId: logEqId,
          siteId: logSiteId,
          logDate,
          startMeterHours: logStart ? Number(logStart) : null,
          endMeterHours: logEnd ? Number(logEnd) : null,
          runningHours: Number(logRunHrs || 0),
          idleHours: Number(logIdleHrs || 0),
          fuelLiters: Number(logFuel || 0),
          fuelRatePerLiter: Number(logFuelRate || 0),
          usageOrRentalCostOverride: null,
          operatorName: logOperator.trim() || null,
          workDescription: logDesc.trim() || null
        })
      });
      setNotice('Daily running hours & fuel log saved.');
      setLogModalOpen(false);
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to save usage log.');
    } finally {
      setBusy(false);
    }
  }

  function openMaintModal(row?: EquipmentRow) {
    const eq = row ?? fleet[0];
    setMEqId(eq?.id ?? '');
    setMType('Preventive');
    setMStatus('InProgress');
    setMDate(todayIso);
    setMNextDate('');
    setMNextHours('');
    setMWorkshop('');
    setMCost('0');
    setMDesc('');
    setMaintModalOpen(true);
  }

  async function handleSaveMaintenance(ev: FormEvent) {
    ev.preventDefault();
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const targetEq = fleet.find((f) => f.id === mEqId);
      await apiRequest('/api/equipment/maintenance', {
        method: 'POST',
        body: JSON.stringify({
          equipmentId: mEqId,
          siteId: targetEq?.currentSiteId ?? null,
          maintenanceType: mType,
          status: mStatus,
          serviceDate: mDate,
          completedDate: mStatus === 'Completed' ? mDate : null,
          meterHoursAtService: targetEq?.currentMeterHours ?? 0,
          nextDueDate: mNextDate || null,
          nextDueHours: mNextHours ? Number(mNextHours) : null,
          workshopOrVendor: mWorkshop.trim() || null,
          cost: Number(mCost || 0),
          description: mDesc.trim()
        })
      });
      setNotice('Maintenance log saved.');
      setMaintModalOpen(false);
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to save maintenance.');
    } finally {
      setBusy(false);
    }
  }

  async function handleCompleteMaintenance(ev: FormEvent) {
    ev.preventDefault();
    if (!completeTarget) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      await apiRequest(`/api/equipment/maintenance/${completeTarget.id}/complete`, {
        method: 'POST',
        body: JSON.stringify({
          completedDate: compDate,
          cost: Number(compCost || 0),
          meterHoursAtService: null,
          nextDueDate: compNextDate || null,
          nextDueHours: compNextHours ? Number(compNextHours) : null,
          workshopOrVendor: null,
          description: null
        })
      });
      setNotice(`Completed maintenance for ${completeTarget.equipmentCode}.`);
      setCompleteTarget(null);
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to complete maintenance.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      <div className="page-header">
        <div>
          <h1>Equipment &amp; Machinery</h1>
          <p>Fleet master (owned &amp; rented), site deployments, daily fuel/hours logs &amp; maintenance alerts</p>
        </div>

        <div className="btn-group">
          {canLog && fleet.length > 0 && (
            <button type="button" className="btn btn-sm" onClick={() => openLogModal()}>
              <Fuel size={14} /> Log Usage
            </button>
          )}
          {canLog && fleet.length > 0 && (
            <button type="button" className="btn btn-sm" onClick={() => openMaintModal()}>
              <Wrench size={14} /> Log Service
            </button>
          )}
          {canManage && (
            <button type="button" className="btn btn-primary btn-sm" onClick={openNewEquipment}>
              <Plus size={14} /> Add Equipment
            </button>
          )}
          <button type="button" className="btn btn-sm" disabled={loading} onClick={() => void loadAll()}>
            <RefreshCw size={14} />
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
          <button type="button" className="btn btn-sm" onClick={() => setNotice(null)}>Dismiss</button>
        </div>
      )}

      {/* KPI Strip */}
      {summary && (
        <div
          style={{
            display: 'grid',
            gridTemplateColumns: 'repeat(auto-fit, minmax(210px, 1fr))',
            gap: 14,
            marginBottom: 16
          }}
        >
          <div className="card" style={{ marginBottom: 0 }}>
            <div className="kpi-sub">Total Fleet</div>
            <div style={{ fontSize: 22, fontWeight: 700, marginTop: 4 }}>{summary.totalFleet} Machines</div>
            <div className="kpi-sub">Owned: {summary.ownedCount} · Rented: {summary.rentedCount}</div>
          </div>
          <div className="card" style={{ marginBottom: 0 }}>
            <div className="kpi-sub">Deployment Status</div>
            <div style={{ fontSize: 22, fontWeight: 700, marginTop: 4 }}>{summary.deployedCount} On Site</div>
            <div className="kpi-sub">Available: {summary.availableCount} · Maintenance: {summary.underMaintenanceCount}</div>
          </div>
          <div className="card" style={{ marginBottom: 0 }}>
            <div className="kpi-sub">Running Hours &amp; Fuel</div>
            <div style={{ fontSize: 22, fontWeight: 700, marginTop: 4 }}>{summary.totalRunningHours} hrs</div>
            <div className="kpi-sub">{summary.totalFuelLiters} L · {formatMoney(summary.totalFuelCost)} fuel</div>
          </div>
          <div className="card" style={{ marginBottom: 0 }}>
            <div className="kpi-sub">Total Equipment Spend</div>
            <div style={{ fontSize: 22, fontWeight: 700, marginTop: 4 }}>{formatMoney(summary.totalEquipmentSpend)}</div>
            <div className="kpi-sub">
              {summary.serviceDueCount} service due · {summary.openMaintenanceTickets} open tickets
            </div>
          </div>
        </div>
      )}

      {/* Tabs + Filters */}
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
        <div className="btn-group">
          <button type="button" className={`btn ${tab === 'fleet' ? 'btn-primary' : ''}`} onClick={() => setTab('fleet')}>
            <Truck size={14} /> Fleet ({fleet.length})
          </button>
          <button type="button" className={`btn ${tab === 'logs' ? 'btn-primary' : ''}`} onClick={() => setTab('logs')}>
            <Fuel size={14} /> Daily Usage &amp; Fuel ({logs.length})
          </button>
          <button type="button" className={`btn ${tab === 'maintenance' ? 'btn-primary' : ''}`} onClick={() => setTab('maintenance')}>
            <Wrench size={14} /> Maintenance ({maint.length})
          </button>
        </div>

        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          <select
            className="select"
            style={{ width: 'auto', minWidth: 150 }}
            value={siteFilter}
            onChange={(e) => setSiteFilter(e.target.value)}
          >
            <option value="">All Sites / Yard</option>
            {sites.map((s) => (
              <option key={s.id} value={s.id}>{s.siteCode} — {s.name}</option>
            ))}
          </select>

          {tab === 'fleet' && (
            <>
              <select
                className="select"
                style={{ width: 'auto', minWidth: 130 }}
                value={ownershipFilter}
                onChange={(e) => setOwnershipFilter(e.target.value)}
              >
                <option value="">All Ownership</option>
                <option value="Owned">Owned</option>
                <option value="Rented">Rented</option>
              </select>
              <select
                className="select"
                style={{ width: 'auto', minWidth: 145 }}
                value={statusFilter}
                onChange={(e) => setStatusFilter(e.target.value)}
              >
                <option value="">All Status</option>
                <option value="Available">Available</option>
                <option value="Deployed">Deployed</option>
                <option value="UnderMaintenance">Under Maintenance</option>
                <option value="OutOfService">Out Of Service</option>
                <option value="Retired">Retired</option>
              </select>
            </>
          )}
        </div>
      </div>

      {/* Tab 1: Fleet Master */}
      {tab === 'fleet' && (
        <div className="card">
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Code / Machine</th>
                  <th>Ownership</th>
                  <th>Location</th>
                  <th className="num">Meter Hrs</th>
                  <th className="num">Rate</th>
                  <th className="num">Total Spend</th>
                  <th>Status / Service</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {fleet.length === 0 ? (
                  <tr>
                    <td colSpan={8} className="empty-state">
                      No equipment registered yet. Click &quot;Add Equipment&quot; to register your first machine.
                    </td>
                  </tr>
                ) : (
                  fleet.map((eq) => (
                    <tr key={eq.id}>
                      <td>
                        <strong>{eq.name}</strong>
                        <div className="kpi-sub mono">
                          {eq.equipmentCode} · {eq.category}
                          {eq.registrationNumber ? ` · ${eq.registrationNumber}` : ''}
                        </div>
                      </td>
                      <td>
                        <span className={eq.ownershipType === 'Owned' ? 'badge badge-ok' : 'badge badge-neutral'}>
                          {eq.ownershipType}
                        </span>
                        {eq.rentalVendorName && <div className="kpi-sub">{eq.rentalVendorName}</div>}
                      </td>
                      <td>
                        {eq.currentSiteCode ? (
                          <>
                            <strong>{eq.currentSiteCode}</strong>
                            <div className="kpi-sub">{eq.currentSiteName}</div>
                          </>
                        ) : (
                          <span className="kpi-sub">Central Yard</span>
                        )}
                      </td>
                      <td className="num">{eq.currentMeterHours} hrs</td>
                      <td className="num">
                        {eq.hourlyRate > 0 ? `${formatMoney(eq.hourlyRate)}/hr` : eq.dailyRentalRate > 0 ? `${formatMoney(eq.dailyRentalRate)}/day` : '—'}
                      </td>
                      <td className="num">
                        <strong>{formatMoney(eq.totalFuelCost + eq.totalUsageOrRentalCost + eq.totalMaintenanceCost)}</strong>
                        <div className="kpi-sub">Fuel {formatMoney(eq.totalFuelCost)}</div>
                      </td>
                      <td>
                        <span className={badgeForStatus(eq.status)}>{eq.status}</span>
                        {eq.isServiceDue && (
                          <div style={{ marginTop: 4 }}>
                            <span className="badge badge-bad">Service Due</span>
                          </div>
                        )}
                      </td>
                      <td>
                        <div className="btn-group">
                          {canManage && (
                            <button type="button" className="btn btn-sm" title="Deploy / Transfer" onClick={() => openDeployModal(eq)}>
                              <ArrowLeftRight size={13} />
                            </button>
                          )}
                          {canManage && eq.currentSiteId && (
                            <button type="button" className="btn btn-sm" disabled={busy} onClick={() => void handleDemobilize(eq)}>
                              Return
                            </button>
                          )}
                          {canLog && (
                            <button type="button" className="btn btn-sm" title="Log Usage & Fuel" onClick={() => openLogModal(eq)}>
                              <Fuel size={13} />
                            </button>
                          )}
                          {canManage && (
                            <button type="button" className="btn btn-sm" title="Edit" onClick={() => openEditEquipment(eq)}>
                              <Pencil size={13} />
                            </button>
                          )}
                        </div>
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* Tab 2: Daily Usage & Fuel Logs */}
      {tab === 'logs' && (
        <div className="card">
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Date</th>
                  <th>Equipment</th>
                  <th>Site</th>
                  <th className="num">Run / Idle Hrs</th>
                  <th className="num">Fuel (L)</th>
                  <th className="num">Fuel Cost</th>
                  <th className="num">Usage / Rent</th>
                  <th>Operator / Work</th>
                </tr>
              </thead>
              <tbody>
                {logs.length === 0 ? (
                  <tr>
                    <td colSpan={8} className="empty-state">No usage or fuel logs recorded yet.</td>
                  </tr>
                ) : (
                  logs.map((l) => (
                    <tr key={l.id}>
                      <td className="mono">{l.logDate}</td>
                      <td>
                        <strong>{l.equipmentName}</strong>
                        <div className="kpi-sub mono">{l.equipmentCode}</div>
                      </td>
                      <td>{l.siteCode}</td>
                      <td className="num">
                        <strong>{l.runningHours}h</strong>
                        {l.idleHours > 0 && <div className="kpi-sub">Idle {l.idleHours}h</div>}
                      </td>
                      <td className="num">{l.fuelLiters} L</td>
                      <td className="num">{formatMoney(l.fuelCost)}</td>
                      <td className="num">{formatMoney(l.usageOrRentalCost)}</td>
                      <td>
                        <div>{l.operatorName ?? '—'}</div>
                        {l.workDescription && <div className="kpi-sub">{l.workDescription}</div>}
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* Tab 3: Maintenance */}
      {tab === 'maintenance' && (
        <div className="card">
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Date</th>
                  <th>Equipment</th>
                  <th>Type</th>
                  <th>Description / Workshop</th>
                  <th className="num">Cost</th>
                  <th>Next Due</th>
                  <th>Status</th>
                  <th>Action</th>
                </tr>
              </thead>
              <tbody>
                {maint.length === 0 ? (
                  <tr>
                    <td colSpan={8} className="empty-state">No maintenance records logged yet.</td>
                  </tr>
                ) : (
                  maint.map((m) => (
                    <tr key={m.id}>
                      <td className="mono">{m.serviceDate}</td>
                      <td>
                        <strong>{m.equipmentName}</strong>
                        <div className="kpi-sub mono">{m.equipmentCode}</div>
                      </td>
                      <td>{m.maintenanceType}</td>
                      <td>
                        <div>{m.description}</div>
                        {m.workshopOrVendor && <div className="kpi-sub">{m.workshopOrVendor}</div>}
                      </td>
                      <td className="num">{formatMoney(m.cost)}</td>
                      <td className="mono">
                        {m.nextDueDate ?? (m.nextDueHours ? `${m.nextDueHours} hrs` : '—')}
                      </td>
                      <td><span className={badgeForStatus(m.status)}>{m.status}</span></td>
                      <td>
                        {canManage && m.status !== 'Completed' && m.status !== 'Cancelled' && (
                          <button
                            type="button"
                            className="btn btn-sm btn-primary"
                            onClick={() => {
                              setCompleteTarget(m);
                              setCompDate(todayIso);
                              setCompCost(String(m.cost));
                              setCompNextDate(m.nextDueDate ?? '');
                              setCompNextHours(m.nextDueHours ? String(m.nextDueHours) : '');
                            }}
                          >
                            <CheckCircle2 size={13} /> Complete
                          </button>
                        )}
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* Modal: Add / Edit Equipment */}
      {eqModalOpen && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>{editEq ? `Edit ${editEq.equipmentCode}` : 'Register Equipment'}</h3>
              <button type="button" className="btn btn-sm" onClick={() => setEqModalOpen(false)}><X size={15} /></button>
            </div>
            <form onSubmit={handleSaveEquipment}>
              <div className="form-grid">
                <div className="field">
                  <label>Equipment Name *</label>
                  <input className="input" required value={eqName} onChange={(e) => setEqName(e.target.value)} placeholder="e.g. JCB 3DX Backhoe Loader" />
                </div>
                <div className="field">
                  <label>Category *</label>
                  <select className="select" value={eqCat} onChange={(e) => setEqCat(e.target.value)}>
                    {CATEGORIES.map((c) => <option key={c} value={c}>{c}</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>Code (blank = auto)</label>
                  <input className="input" disabled={Boolean(editEq)} value={eqCode} onChange={(e) => setEqCode(e.target.value)} placeholder="EQP-2027-001" />
                </div>
                <div className="field">
                  <label>Registration / Serial #</label>
                  <input className="input" value={eqReg} onChange={(e) => setEqReg(e.target.value)} placeholder="MH-04-XX-1234" />
                </div>
                <div className="field">
                  <label>Ownership</label>
                  <select className="select" value={eqOwn} onChange={(e) => setEqOwn(e.target.value)}>
                    <option value="Owned">Owned</option>
                    <option value="Rented">Rented / Hired</option>
                  </select>
                </div>
                {eqOwn === 'Rented' && (
                  <div className="field">
                    <label>Rental Vendor Name</label>
                    <input className="input" value={eqVendorName} onChange={(e) => setEqVendorName(e.target.value)} placeholder="e.g. Mahalaxmi Infra Rentals" />
                  </div>
                )}
                <div className="field">
                  <label>Hourly Rate (₹)</label>
                  <input type="number" step="0.01" min="0" className="input" value={eqHourly} onChange={(e) => setEqHourly(e.target.value)} />
                </div>
                <div className="field">
                  <label>Daily Rental Rate (₹)</label>
                  <input type="number" step="0.01" min="0" className="input" value={eqDaily} onChange={(e) => setEqDaily(e.target.value)} />
                </div>
                <div className="field">
                  <label>Current Meter Hours</label>
                  <input type="number" step="0.1" min="0" className="input" value={eqMeter} onChange={(e) => setEqMeter(e.target.value)} />
                </div>
                <div className="field">
                  <label>Next Service Due Date</label>
                  <input type="date" className="input" value={eqNextDate} onChange={(e) => setEqNextDate(e.target.value)} />
                </div>
                <div className="field">
                  <label>Next Service Due Hours</label>
                  <input type="number" step="1" min="0" className="input" value={eqNextHours} onChange={(e) => setEqNextHours(e.target.value)} />
                </div>
                <div className="field">
                  <label>Make / Model</label>
                  <input className="input" value={eqModel} onChange={(e) => setEqModel(e.target.value)} placeholder="JCB 3DX EcoXpert" />
                </div>
              </div>
              <div className="field">
                <label>Notes</label>
                <input className="input" value={eqNotes} onChange={(e) => setEqNotes(e.target.value)} />
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setEqModalOpen(false)}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>Save Equipment</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Modal: Deploy to Site */}
      {deployTarget && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>Deploy {deployTarget.equipmentCode} — {deployTarget.name}</h3>
              <button type="button" className="btn btn-sm" onClick={() => setDeployTarget(null)}><X size={15} /></button>
            </div>
            <form onSubmit={handleDeploy}>
              <div className="form-grid">
                <div className="field">
                  <label>Target Site *</label>
                  <select className="select" required value={depSiteId} onChange={(e) => setDepSiteId(e.target.value)}>
                    {sites.map((s) => <option key={s.id} value={s.id}>{s.siteCode} — {s.name}</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>Deployed From *</label>
                  <input type="date" className="input" required value={depDate} onChange={(e) => setDepDate(e.target.value)} />
                </div>
                <div className="field">
                  <label>Operator Name</label>
                  <input className="input" value={depOperator} onChange={(e) => setDepOperator(e.target.value)} />
                </div>
                <div className="field">
                  <label>Notes</label>
                  <input className="input" value={depNotes} onChange={(e) => setDepNotes(e.target.value)} />
                </div>
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setDeployTarget(null)}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>Confirm Deployment</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Modal: Daily Usage & Fuel Log */}
      {logModalOpen && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>Log Daily Running Hours &amp; Fuel</h3>
              <button type="button" className="btn btn-sm" onClick={() => setLogModalOpen(false)}><X size={15} /></button>
            </div>
            <form onSubmit={handleSaveUsageLog}>
              <div className="form-grid">
                <div className="field">
                  <label>Equipment *</label>
                  <select className="select" required value={logEqId} onChange={(e) => setLogEqId(e.target.value)}>
                    {fleet.map((eq) => <option key={eq.id} value={eq.id}>{eq.equipmentCode} — {eq.name}</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>Site *</label>
                  <select className="select" required value={logSiteId} onChange={(e) => setLogSiteId(e.target.value)}>
                    {sites.map((s) => <option key={s.id} value={s.id}>{s.siteCode} — {s.name}</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>Log Date *</label>
                  <input type="date" className="input" required value={logDate} onChange={(e) => setLogDate(e.target.value)} />
                </div>
                <div className="field">
                  <label>Running Hours *</label>
                  <input type="number" step="0.5" min="0" className="input" required value={logRunHrs} onChange={(e) => setLogRunHrs(e.target.value)} />
                </div>
                <div className="field">
                  <label>Start Meter Hrs</label>
                  <input type="number" step="0.1" min="0" className="input" value={logStart} onChange={(e) => setLogStart(e.target.value)} />
                </div>
                <div className="field">
                  <label>End Meter Hrs</label>
                  <input type="number" step="0.1" min="0" className="input" value={logEnd} onChange={(e) => setLogEnd(e.target.value)} />
                </div>
                <div className="field">
                  <label>Fuel Issued (Liters)</label>
                  <input type="number" step="0.5" min="0" className="input" value={logFuel} onChange={(e) => setLogFuel(e.target.value)} />
                </div>
                <div className="field">
                  <label>Fuel Rate (₹ / Liter)</label>
                  <input type="number" step="0.01" min="0" className="input" value={logFuelRate} onChange={(e) => setLogFuelRate(e.target.value)} />
                </div>
                <div className="field">
                  <label>Idle Hours</label>
                  <input type="number" step="0.5" min="0" className="input" value={logIdleHrs} onChange={(e) => setLogIdleHrs(e.target.value)} />
                </div>
                <div className="field">
                  <label>Operator Name</label>
                  <input className="input" value={logOperator} onChange={(e) => setLogOperator(e.target.value)} />
                </div>
              </div>
              <div className="field">
                <label>Work Description</label>
                <input className="input" value={logDesc} onChange={(e) => setLogDesc(e.target.value)} placeholder="e.g. Foundation excavation Block B" />
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setLogModalOpen(false)}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>Save Log</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Modal: Log Maintenance */}
      {maintModalOpen && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>Schedule / Log Maintenance</h3>
              <button type="button" className="btn btn-sm" onClick={() => setMaintModalOpen(false)}><X size={15} /></button>
            </div>
            <form onSubmit={handleSaveMaintenance}>
              <div className="form-grid">
                <div className="field">
                  <label>Equipment *</label>
                  <select className="select" required value={mEqId} onChange={(e) => setMEqId(e.target.value)}>
                    {fleet.map((eq) => <option key={eq.id} value={eq.id}>{eq.equipmentCode} — {eq.name}</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>Maintenance Type</label>
                  <select className="select" value={mType} onChange={(e) => setMType(e.target.value)}>
                    <option value="Preventive">Preventive Service</option>
                    <option value="Breakdown">Breakdown Repair</option>
                    <option value="Inspection">Safety Inspection</option>
                    <option value="Calibration">Calibration</option>
                  </select>
                </div>
                <div className="field">
                  <label>Status</label>
                  <select className="select" value={mStatus} onChange={(e) => setMStatus(e.target.value)}>
                    <option value="Scheduled">Scheduled</option>
                    <option value="InProgress">In Progress (Marks Machine Under Maintenance)</option>
                    <option value="Completed">Completed</option>
                  </select>
                </div>
                <div className="field">
                  <label>Service Date *</label>
                  <input type="date" className="input" required value={mDate} onChange={(e) => setMDate(e.target.value)} />
                </div>
                <div className="field">
                  <label>Cost (₹)</label>
                  <input type="number" step="0.01" min="0" className="input" value={mCost} onChange={(e) => setMCost(e.target.value)} />
                </div>
                <div className="field">
                  <label>Workshop / Vendor</label>
                  <input className="input" value={mWorkshop} onChange={(e) => setMWorkshop(e.target.value)} />
                </div>
                <div className="field">
                  <label>Next Service Date</label>
                  <input type="date" className="input" value={mNextDate} onChange={(e) => setMNextDate(e.target.value)} />
                </div>
                <div className="field">
                  <label>Next Service Hours</label>
                  <input type="number" step="1" min="0" className="input" value={mNextHours} onChange={(e) => setMNextHours(e.target.value)} />
                </div>
              </div>
              <div className="field">
                <label>Description *</label>
                <input className="input" required value={mDesc} onChange={(e) => setMDesc(e.target.value)} placeholder="e.g. 500-hr engine oil & hydraulic filter replacement" />
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setMaintModalOpen(false)}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>Save Ticket</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Modal: Complete Maintenance */}
      {completeTarget && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>Complete Service — {completeTarget.equipmentCode}</h3>
              <button type="button" className="btn btn-sm" onClick={() => setCompleteTarget(null)}><X size={15} /></button>
            </div>
            <form onSubmit={handleCompleteMaintenance}>
              <div className="form-grid">
                <div className="field">
                  <label>Completed Date *</label>
                  <input type="date" className="input" required value={compDate} onChange={(e) => setCompDate(e.target.value)} />
                </div>
                <div className="field">
                  <label>Final Cost (₹)</label>
                  <input type="number" step="0.01" min="0" className="input" value={compCost} onChange={(e) => setCompCost(e.target.value)} />
                </div>
                <div className="field">
                  <label>Next Due Date</label>
                  <input type="date" className="input" value={compNextDate} onChange={(e) => setCompNextDate(e.target.value)} />
                </div>
                <div className="field">
                  <label>Next Due Hours</label>
                  <input type="number" step="1" min="0" className="input" value={compNextHours} onChange={(e) => setCompNextHours(e.target.value)} />
                </div>
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setCompleteTarget(null)}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>Mark Completed</button>
              </div>
            </form>
          </div>
        </div>
      )}
    </>
  );
}