import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { AlertTriangle, ArrowLeftRight, Download, FileText, PackageMinus } from 'lucide-react';
import { apiRequest, downloadProtectedFile } from '../api';
import { useAuth } from '../AuthContext';
import { formatMoney, formatQty, makeIdempotencyKey, makeRef, statusBadgeClass, todayIso } from '../format';
import type {
  MaterialItem,
  PurchaseOrderDetail,
  PurchaseOrderSummary,
  RequisitionItem,
  StockAlertItem,
  StockLedgerItem,
  StockResponse,
  StockTransferItem
} from '../types';

export function InventoryView() {
  const { session, sites, selectedSiteId, selectedSite } = useAuth();
  const role = session?.user.role;
  const userId = session?.user.id;
  const isManagement = role === 'Owner' || role === 'ProjectManager';

  const [tab, setTab] = useState<'stock' | 'pos' | 'prs' | 'transfers' | 'ledger'>('stock');
  const [stock, setStock] = useState<StockResponse | null>(null);
  const [alerts, setAlerts] = useState<StockAlertItem[]>([]);
  const [prs, setPrs] = useState<RequisitionItem[]>([]);
  const [pos, setPos] = useState<PurchaseOrderSummary[]>([]);
  const [transfers, setTransfers] = useState<StockTransferItem[]>([]);
  const [ledger, setLedger] = useState<StockLedgerItem[]>([]);
  const [materials, setMaterials] = useState<MaterialItem[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // GRN modal
  const [grnPo, setGrnPo] = useState<PurchaseOrderDetail | null>(null);
  const [grnChallan, setGrnChallan] = useState('');
  const [grnVehicle, setGrnVehicle] = useState('');
  const [grnQuantities, setGrnQuantities] = useState<Record<string, string>>({});

  // Consumption modal
  const [showConsume, setShowConsume] = useState(false);
  const [conMatId, setConMatId] = useState('');
  const [conQty, setConQty] = useState('1');
  const [conZone, setConZone] = useState('');

  // Transfer modal
  const [showTransfer, setShowTransfer] = useState(false);
  const [trToSite, setTrToSite] = useState('');
  const [trMatId, setTrMatId] = useState('');
  const [trQty, setTrQty] = useState('1');
  const [trVehicle, setTrVehicle] = useState('');

  const loadAll = useCallback(async () => {
    if (!selectedSiteId) return;
    setError(null);
    try {
      const [st, al, prList, poList, trList, ledList, matList] = await Promise.all([
        apiRequest<StockResponse>(`/api/sites/${selectedSiteId}/inventory/stock?lowStockOnly=false`),
        apiRequest<StockAlertItem[]>(`/api/sites/${selectedSiteId}/inventory/alerts`),
        apiRequest<RequisitionItem[]>(`/api/sites/${selectedSiteId}/requisitions`),
        apiRequest<PurchaseOrderSummary[]>(`/api/sites/${selectedSiteId}/purchase-orders`),
        apiRequest<StockTransferItem[]>(`/api/stock-transfers?siteId=${selectedSiteId}`),
        apiRequest<StockLedgerItem[]>(`/api/sites/${selectedSiteId}/inventory/ledger?take=100`),
        apiRequest<MaterialItem[]>('/api/materials')
      ]);
      setStock(st);
      setAlerts(al);
      setPrs(prList);
      setPos(poList);
      setTransfers(trList);
      setLedger(ledList);
      setMaterials(matList);
      if (st.items.length > 0 && !conMatId) setConMatId(st.items[0].materialId);
      if (st.items.length > 0 && !trMatId) setTrMatId(st.items[0].materialId);
      const otherSite = sites.find((s) => s.id !== selectedSiteId);
      if (otherSite && !trToSite) setTrToSite(otherSite.id);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load inventory data.');
    }
  }, [selectedSiteId, sites, conMatId, trMatId, trToSite]);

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
      setError(err instanceof Error ? err.message : 'Action failed.');
    }
  }

  async function openGrnModal(poId: string) {
    if (!selectedSiteId) return;
    setError(null);
    try {
      const detail = await apiRequest<PurchaseOrderDetail>(`/api/sites/${selectedSiteId}/purchase-orders/${poId}`);
      const initial: Record<string, string> = {};
      detail.lines.forEach((l) => {
        if (l.pendingQuantity > 0) initial[l.id] = String(l.pendingQuantity);
      });
      setGrnQuantities(initial);
      setGrnPo(detail);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not load PO details.');
    }
  }

  async function handleGrnSubmit(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId || !grnPo) return;
    const lines = grnPo.lines
      .filter((l) => Number(grnQuantities[l.id] || 0) > 0)
      .map((l) => ({
        purchaseOrderLineId: l.id,
        materialId: l.materialId,
        receivedQuantity: Number(grnQuantities[l.id]),
        unitRate: l.unitRate
      }));
    if (lines.length === 0) {
      setError('Enter a received quantity greater than 0 for at least one line.');
      return;
    }
    const grnNo = makeRef('GRN');
    await runAction(
      () =>
        apiRequest(`/api/sites/${selectedSiteId}/grns`, {
          method: 'POST',
          body: JSON.stringify({
            purchaseOrderId: grnPo.id,
            grnNumber: grnNo,
            receivedDate: todayIso(),
            challanNumber: grnChallan.trim() || null,
            vehicleNumber: grnVehicle.trim() || null,
            idempotencyKey: makeIdempotencyKey(),
            lines
          })
        }),
      `GRN ${grnNo} posted and stock updated.`
    );
    setGrnPo(null);
    setGrnChallan('');
    setGrnVehicle('');
  }

  async function handleConsumeSubmit(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId) return;
    const conNo = makeRef('CON');
    await runAction(
      () =>
        apiRequest(`/api/sites/${selectedSiteId}/inventory/consumptions`, {
          method: 'POST',
          body: JSON.stringify({
            materialId: conMatId,
            consumptionNumber: conNo,
            consumptionDate: todayIso(),
            quantity: Number(conQty),
            workZoneOrFloor: conZone.trim() || null,
            purpose: conZone.trim() || 'Site consumption',
            idempotencyKey: makeIdempotencyKey()
          })
        }),
      `Consumption ${conNo} recorded.`
    );
    setShowConsume(false);
    setConZone('');
  }

  async function handleTransferSubmit(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId || !trToSite) return;
    const trNo = makeRef('TRN');
    await runAction(
      () =>
        apiRequest('/api/stock-transfers', {
          method: 'POST',
          body: JSON.stringify({
            transferNumber: trNo,
            fromSiteId: selectedSiteId,
            toSiteId: trToSite,
            materialId: trMatId,
            quantity: Number(trQty),
            transferDate: todayIso(),
            vehicleNumber: trVehicle.trim() || null,
            idempotencyKey: makeIdempotencyKey()
          })
        }),
      `Transfer ${trNo} dispatched.`
    );
    setShowTransfer(false);
    setTrVehicle('');
  }

  return (
    <>
      <div className="page-header">
        <div>
          <h1>Materials & Inventory</h1>
          <p>{selectedSite?.name} · PR → PO → GRN, stock ledger & inter-site transfers</p>
        </div>
        <div className="btn-group">
          <button
            type="button"
            className="btn"
            onClick={() =>
              selectedSiteId &&
              void runAction(
                () => downloadProtectedFile(`/api/sites/${selectedSiteId}/exports/stock.xlsx`, `${selectedSite?.siteCode}_stock.xlsx`),
                'Stock workbook downloaded.'
              )
            }
          >
            <Download size={15} /> Export stock.xlsx
          </button>
          <button type="button" className="btn" onClick={() => setShowConsume(true)} disabled={!stock?.items.length}>
            <PackageMinus size={15} /> Consume
          </button>
          <button type="button" className="btn btn-primary" onClick={() => setShowTransfer(true)} disabled={sites.length < 2 || !stock?.items.length}>
            <ArrowLeftRight size={15} /> Transfer
          </button>
        </div>
      </div>

      {error && <div className="alert alert-error"><span>{error}</span><button className="btn btn-sm" onClick={() => setError(null)}>Dismiss</button></div>}
      {notice && <div className="alert alert-ok"><span>{notice}</span><button className="btn btn-sm" onClick={() => setNotice(null)}>OK</button></div>}

      {alerts.length > 0 && (
        <div className="alert alert-warn">
          <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
            <AlertTriangle size={17} />
            <div>
              <strong>Low-Stock Alert ({alerts.length}):</strong>{' '}
              {alerts.map((a) => `${a.materialCode} (${formatQty(a.quantityOnHand)} / ${formatQty(a.reorderLevel)} ${a.unit}, on order: ${formatQty(a.onOrderQuantity)})`).join(' · ')}
            </div>
          </div>
        </div>
      )}

      <div className="kpi-grid">
        <div className="kpi-card">
          <div className="kpi-label">Total Stock Value</div>
          <div className="kpi-value">{formatMoney(stock?.totalStockValue ?? 0)}</div>
        </div>
        <div className="kpi-card">
          <div className="kpi-label">Low-Stock SKUs</div>
          <div className="kpi-value">{stock?.lowStockCount ?? 0}</div>
        </div>
        <div className="kpi-card">
          <div className="kpi-label">Master Materials</div>
          <div className="kpi-value">{materials.length}</div>
        </div>
        <div className="kpi-card">
          <div className="kpi-label">Pending Transfers</div>
          <div className="kpi-value">{transfers.filter((t) => t.status === 'Dispatched').length}</div>
        </div>
      </div>

      <div className="card">
        <div className="tabs" style={{ marginBottom: 14 }}>
          <button type="button" className={`tab-btn ${tab === 'stock' ? 'active' : ''}`} onClick={() => setTab('stock')}>Current Stock</button>
          <button type="button" className={`tab-btn ${tab === 'pos' ? 'active' : ''}`} onClick={() => setTab('pos')}>Purchase Orders ({pos.length})</button>
          <button type="button" className={`tab-btn ${tab === 'prs' ? 'active' : ''}`} onClick={() => setTab('prs')}>Requisitions ({prs.length})</button>
          <button type="button" className={`tab-btn ${tab === 'transfers' ? 'active' : ''}`} onClick={() => setTab('transfers')}>Transfers ({transfers.length})</button>
          <button type="button" className={`tab-btn ${tab === 'ledger' ? 'active' : ''}`} onClick={() => setTab('ledger')}>Stock Ledger</button>
        </div>

        {tab === 'stock' && (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Code</th>
                  <th>Material</th>
                  <th>Category</th>
                  <th className="num">On Hand</th>
                  <th className="num">Reorder</th>
                  <th className="num">Avg Cost</th>
                  <th className="num">Value</th>
                  <th>Status</th>
                </tr>
              </thead>
              <tbody>
                {!stock || stock.items.length === 0 ? (
                  <tr><td colSpan={8} className="empty-state">No stock balances on this site yet.</td></tr>
                ) : stock.items.map((s) => (
                  <tr key={s.materialId}>
                    <td className="mono">{s.materialCode}</td>
                    <td>{s.materialName}</td>
                    <td>{s.category}</td>
                    <td className="num">{formatQty(s.quantityOnHand)} {s.unit}</td>
                    <td className="num">{formatQty(s.effectiveReorderLevel)}</td>
                    <td className="num">{formatMoney(s.averageUnitCost)}</td>
                    <td className="num">{formatMoney(s.stockValue)}</td>
                    <td>
                      <span className={s.isLowStock ? 'badge badge-bad' : 'badge badge-ok'}>
                        {s.isLowStock ? 'LOW STOCK' : 'OK'}
                      </span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {tab === 'pos' && (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>PO #</th>
                  <th>Order Date</th>
                  <th>Supplier</th>
                  <th className="num">Total</th>
                  <th>Status</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {pos.length === 0 ? (
                  <tr><td colSpan={6} className="empty-state">No purchase orders found.</td></tr>
                ) : pos.map((p) => (
                  <tr key={p.id}>
                    <td className="mono">{p.poNumber}</td>
                    <td>{p.orderDate}</td>
                    <td>{p.supplierName}</td>
                    <td className="num">{formatMoney(p.totalAmount)}</td>
                    <td><span className={statusBadgeClass(p.status)}>{p.status}</span></td>
                    <td>
                      <div className="btn-group">
                        {(p.status === 'Issued' || p.status === 'PartiallyReceived') && (
                          <button type="button" className="btn btn-sm btn-primary" onClick={() => void openGrnModal(p.id)}>
                            Receive GRN
                          </button>
                        )}
                        <button
                          type="button"
                          className="btn btn-sm"
                          onClick={() =>
                            void runAction(
                              () => downloadProtectedFile(`/api/sites/${selectedSiteId}/exports/purchase-orders/${p.id}/pdf`, `${p.poNumber}.pdf`),
                              `Downloaded ${p.poNumber}.pdf`
                            )
                          }
                        >
                          <FileText size={13} /> PDF
                        </button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {tab === 'prs' && (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>PR #</th>
                  <th>Request Date</th>
                  <th>Purpose</th>
                  <th className="num">Lines</th>
                  <th>Status</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {prs.length === 0 ? (
                  <tr><td colSpan={6} className="empty-state">No requisitions recorded.</td></tr>
                ) : prs.map((r) => {
                  const isMaker = r.requestedByUserId === userId;
                  return (
                    <tr key={r.id}>
                      <td className="mono">{r.requisitionNumber}</td>
                      <td>{r.requestDate}</td>
                      <td>{r.purpose ?? '—'}</td>
                      <td className="num">{r.lineCount}</td>
                      <td><span className={statusBadgeClass(r.status)}>{r.status}</span></td>
                      <td>
                        {r.status === 'Submitted' && isManagement && (
                          <button
                            type="button"
                            className="btn btn-sm btn-success"
                            disabled={isMaker}
                            onClick={() => void runAction(() => apiRequest(`/api/sites/${selectedSiteId}/requisitions/${r.id}/approve`, { method: 'POST' }), `${r.requisitionNumber} approved.`)}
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
        )}

        {tab === 'transfers' && (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Transfer #</th>
                  <th>Route</th>
                  <th>Material</th>
                  <th className="num">Qty</th>
                  <th className="num">Unit Cost</th>
                  <th>Status</th>
                  <th>Action</th>
                </tr>
              </thead>
              <tbody>
                {transfers.length === 0 ? (
                  <tr><td colSpan={7} className="empty-state">No inter-site transfers yet.</td></tr>
                ) : transfers.map((t) => {
                  const canReceiveHere = t.status === 'Dispatched' && (role === 'Owner' || role === 'Accountant' || t.toSiteId === selectedSiteId);
                  return (
                    <tr key={t.id}>
                      <td className="mono">{t.transferNumber}</td>
                      <td>{t.fromSiteCode} → {t.toSiteCode}</td>
                      <td>{t.materialName}</td>
                      <td className="num">{formatQty(t.quantity)} {t.unit}</td>
                      <td className="num">{formatMoney(t.unitCost)}</td>
                      <td><span className={statusBadgeClass(t.status)}>{t.status}</span></td>
                      <td>
                        {canReceiveHere && (
                          <button
                            type="button"
                            className="btn btn-sm btn-success"
                            onClick={() => void runAction(() => apiRequest(`/api/stock-transfers/${t.id}/receive`, { method: 'POST' }), `${t.transferNumber} received at ${t.toSiteCode}.`)}
                          >
                            Receive
                          </button>
                        )}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}

        {tab === 'ledger' && (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Date</th>
                  <th>Material</th>
                  <th>Movement</th>
                  <th className="num">Delta</th>
                  <th className="num">Balance After</th>
                  <th>Ref #</th>
                  <th>Remarks</th>
                </tr>
              </thead>
              <tbody>
                {ledger.map((l) => (
                  <tr key={l.id}>
                    <td>{l.movementDate}</td>
                    <td>{l.materialCode}</td>
                    <td><span className="badge badge-neutral">{l.movementType}</span></td>
                    <td className="num">{l.quantityDelta > 0 ? `+${formatQty(l.quantityDelta)}` : formatQty(l.quantityDelta)}</td>
                    <td className="num">{formatQty(l.balanceAfter)} {l.unit}</td>
                    <td className="mono">{l.referenceNumber}</td>
                    <td>{l.remarks ?? '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {/* GRN Modal */}
      {grnPo && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header"><h3>Receive GRN — {grnPo.poNumber}</h3></div>
            <form onSubmit={handleGrnSubmit}>
              <div className="form-grid">
                <div className="field">
                  <label>Challan Number</label>
                  <input className="input" value={grnChallan} onChange={(e) => setGrnChallan(e.target.value)} />
                </div>
                <div className="field">
                  <label>Vehicle Number</label>
                  <input className="input" value={grnVehicle} onChange={(e) => setGrnVehicle(e.target.value)} placeholder="MH-04-AB-1122" />
                </div>
              </div>
              {grnPo.lines.map((l) => (
                <div className="field" key={l.id}>
                  <label>
                    {l.materialCode} — {l.materialName} (Pending: {formatQty(l.pendingQuantity)} {l.unit})
                  </label>
                  <input
                    className="input"
                    type="number"
                    step="0.001"
                    min="0"
                    max={l.pendingQuantity}
                    disabled={l.pendingQuantity <= 0}
                    value={grnQuantities[l.id] ?? '0'}
                    onChange={(e) => setGrnQuantities((prev) => ({ ...prev, [l.id]: e.target.value }))}
                  />
                </div>
              ))}
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setGrnPo(null)}>Cancel</button>
                <button type="submit" className="btn btn-primary">Post GRN</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Consumption Modal */}
      {showConsume && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header"><h3>Record Material Consumption</h3></div>
            <form onSubmit={handleConsumeSubmit}>
              <div className="field">
                <label>Material</label>
                <select className="select" value={conMatId} onChange={(e) => setConMatId(e.target.value)} required>
                  {stock?.items.map((s) => (
                    <option key={s.materialId} value={s.materialId}>
                      {s.materialCode} — {s.materialName} (Avail: {formatQty(s.quantityOnHand)} {s.unit})
                    </option>
                  ))}
                </select>
              </div>
              <div className="form-grid">
                <div className="field">
                  <label>Quantity</label>
                  <input className="input" type="number" step="0.001" min="0.001" value={conQty} onChange={(e) => setConQty(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Work Zone / Purpose</label>
                  <input className="input" value={conZone} onChange={(e) => setConZone(e.target.value)} placeholder="Tower A — Slab" />
                </div>
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setShowConsume(false)}>Cancel</button>
                <button type="submit" className="btn btn-primary">Save Consumption</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Inter-Site Transfer Modal */}
      {showTransfer && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header"><h3>Dispatch Inter-Site Transfer</h3></div>
            <form onSubmit={handleTransferSubmit}>
              <div className="field">
                <label>Destination Site</label>
                <select className="select" value={trToSite} onChange={(e) => setTrToSite(e.target.value)} required>
                  {sites.filter((s) => s.id !== selectedSiteId).map((s) => (
                    <option key={s.id} value={s.id}>{s.siteCode} — {s.name}</option>
                  ))}
                </select>
              </div>
              <div className="field">
                <label>Material</label>
                <select className="select" value={trMatId} onChange={(e) => setTrMatId(e.target.value)} required>
                  {stock?.items.map((s) => (
                    <option key={s.materialId} value={s.materialId}>
                      {s.materialCode} — {s.materialName} (Avail: {formatQty(s.quantityOnHand)} {s.unit})
                    </option>
                  ))}
                </select>
              </div>
              <div className="form-grid">
                <div className="field">
                  <label>Quantity</label>
                  <input className="input" type="number" step="0.001" min="0.001" value={trQty} onChange={(e) => setTrQty(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Vehicle Number</label>
                  <input className="input" value={trVehicle} onChange={(e) => setTrVehicle(e.target.value)} />
                </div>
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setShowTransfer(false)}>Cancel</button>
                <button type="submit" className="btn btn-primary">Dispatch</button>
              </div>
            </form>
          </div>
        </div>
      )}
    </>
  );
}