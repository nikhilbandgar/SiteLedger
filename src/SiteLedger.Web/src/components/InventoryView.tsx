import { useCallback, useEffect, useState, type FormEvent } from 'react';
import {
  AlertTriangle,
  ArrowLeftRight,
  CheckCircle2,
  Download,
  FileText,
  PackageMinus,
  PackagePlus,
  Pencil,
  Plus,
  Trash2,
  X,
  XCircle
} from 'lucide-react';
import { apiRequest, downloadProtectedFile } from '../api';
import { useAuth } from '../AuthContext';
import { formatMoney, formatQty, makeIdempotencyKey, makeRef, statusBadgeClass, todayIso } from '../format';
import type {
  GrnItem,
  MaterialItem,
  PurchaseOrderDetail,
  PurchaseOrderSummary,
  RequisitionDetail,
  RequisitionItem,
  SiteDocumentItem,
  StockAlertItem,
  StockLedgerItem,
  StockResponse,
  StockTransferItem
} from '../types';

interface PrLineDraft {
  key: string;
  materialId: string;
  requestedQuantity: string;
  notes: string;
}

interface PoLineDraft {
  key: string;
  materialId: string;
  orderedQuantity: string;
  unitRate: string;
}

interface DirectGrnLineDraft {
  key: string;
  materialId: string;
  receivedQuantity: string;
  unitRate: string;
  batchOrLot: string;
}

const round2 = (n: number) => Math.round((n + Number.EPSILON) * 100) / 100;

function emptyPrLine(materialId = ''): PrLineDraft {
  return { key: makeIdempotencyKey(), materialId, requestedQuantity: '1', notes: '' };
}

function emptyPoLine(materialId = '', unitRate = '0'): PoLineDraft {
  return { key: makeIdempotencyKey(), materialId, orderedQuantity: '1', unitRate };
}

function emptyDirectGrnLine(materialId = '', unitRate = '0'): DirectGrnLineDraft {
  return { key: makeIdempotencyKey(), materialId, receivedQuantity: '1', unitRate, batchOrLot: '' };
}

export function InventoryView() {
  const { session, sites, selectedSiteId, selectedSite } = useAuth();
  const role = session?.user.role;
  const userId = session?.user.id;
  const isOwner = role === 'Owner';
  const isManagement = role === 'Owner' || role === 'ProjectManager';
  const canFieldWrite =
    role === 'Owner' || role === 'ProjectManager' || role === 'SiteEngineer' || role === 'Storekeeper';

  const [tab, setTab] = useState<'stock' | 'pos' | 'prs' | 'grns' | 'transfers' | 'ledger' | 'materials'>('stock');
  const [stock, setStock] = useState<StockResponse | null>(null);
  const [alerts, setAlerts] = useState<StockAlertItem[]>([]);
  const [prs, setPrs] = useState<RequisitionItem[]>([]);
  const [pos, setPos] = useState<PurchaseOrderSummary[]>([]);
  const [grns, setGrns] = useState<GrnItem[]>([]);
  const [transfers, setTransfers] = useState<StockTransferItem[]>([]);
  const [ledger, setLedger] = useState<StockLedgerItem[]>([]);
  const [materials, setMaterials] = useState<MaterialItem[]>([]);
  const [challanDocs, setChallanDocs] = useState<SiteDocumentItem[]>([]);
  const [matSearch, setMatSearch] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // New PR modal
  const [showNewPr, setShowNewPr] = useState(false);
  const [prNumber, setPrNumber] = useState('');
  const [prDate, setPrDate] = useState(todayIso);
  const [prRequiredBy, setPrRequiredBy] = useState('');
  const [prPurpose, setPrPurpose] = useState('');
  const [prLines, setPrLines] = useState<PrLineDraft[]>([]);

  // Reject PR modal
  const [rejectPr, setRejectPr] = useState<RequisitionItem | null>(null);
  const [rejectReason, setRejectReason] = useState('');

  // New PO modal (standalone or converted from PR)
  const [showNewPo, setShowNewPo] = useState(false);
  const [poSourcePr, setPoSourcePr] = useState<{ id: string; requisitionNumber: string } | null>(null);
  const [poNumber, setPoNumber] = useState('');
  const [poOrderDate, setPoOrderDate] = useState(todayIso);
  const [poExpectedDate, setPoExpectedDate] = useState('');
  const [poSupplierName, setPoSupplierName] = useState('');
  const [poSupplierPhone, setPoSupplierPhone] = useState('');
  const [poSupplierGst, setPoSupplierGst] = useState('');
  const [poGstPercent, setPoGstPercent] = useState('18');
  const [poNotes, setPoNotes] = useState('');
  const [poLines, setPoLines] = useState<PoLineDraft[]>([]);

  // GRN modal (PO-linked or direct)
  const [grnPo, setGrnPo] = useState<PurchaseOrderDetail | null>(null);
  const [showDirectGrn, setShowDirectGrn] = useState(false);
  const [grnNumber, setGrnNumber] = useState('');
  const [grnDate, setGrnDate] = useState(todayIso);
  const [grnIdemKey, setGrnIdemKey] = useState('');
  const [grnSupplier, setGrnSupplier] = useState('');
  const [grnChallan, setGrnChallan] = useState('');
  const [grnVehicle, setGrnVehicle] = useState('');
  const [grnChallanDocId, setGrnChallanDocId] = useState('');
  const [grnRemarks, setGrnRemarks] = useState('');
  const [grnQuantities, setGrnQuantities] = useState<Record<string, string>>({});
  const [grnBatches, setGrnBatches] = useState<Record<string, string>>({});
  const [directGrnLines, setDirectGrnLines] = useState<DirectGrnLineDraft[]>([]);

  // Consumption modal
  const [showConsume, setShowConsume] = useState(false);
  const [conMatId, setConMatId] = useState('');
  const [conQty, setConQty] = useState('1');
  const [conZone, setConZone] = useState('');
  const [conIdemKey, setConIdemKey] = useState('');

  // Transfer modal
  const [showTransfer, setShowTransfer] = useState(false);
  const [trToSite, setTrToSite] = useState('');
  const [trMatId, setTrMatId] = useState('');
  const [trQty, setTrQty] = useState('1');
  const [trVehicle, setTrVehicle] = useState('');
  const [trIdemKey, setTrIdemKey] = useState('');

  // Material master modal
  const [editingMat, setEditingMat] = useState<MaterialItem | 'new' | null>(null);
  const [mCode, setMCode] = useState('');
  const [mName, setMName] = useState('');
  const [mCategory, setMCategory] = useState('Cement');
  const [mUnit, setMUnit] = useState('Bags');
  const [mReorder, setMReorder] = useState('0');
  const [mRate, setMRate] = useState('0');
  const [mHsn, setMHsn] = useState('');
  const [mActive, setMActive] = useState(true);

  const activeMaterials = materials.filter((m) => m.isActive);

  const loadAll = useCallback(async () => {
    if (!selectedSiteId) return;
    setError(null);
    try {
      const [st, al, prList, poList, grnList, trList, ledList, matList] = await Promise.all([
        apiRequest<StockResponse>(`/api/sites/${selectedSiteId}/inventory/stock?lowStockOnly=false`),
        apiRequest<StockAlertItem[]>(`/api/sites/${selectedSiteId}/inventory/alerts`),
        apiRequest<RequisitionItem[]>(`/api/sites/${selectedSiteId}/requisitions`),
        apiRequest<PurchaseOrderSummary[]>(`/api/sites/${selectedSiteId}/purchase-orders`),
        apiRequest<GrnItem[]>(`/api/sites/${selectedSiteId}/grns`),
        apiRequest<StockTransferItem[]>(`/api/stock-transfers?siteId=${selectedSiteId}`),
        apiRequest<StockLedgerItem[]>(`/api/sites/${selectedSiteId}/inventory/ledger?take=100`),
        apiRequest<MaterialItem[]>('/api/materials')
      ]);
      setStock(st);
      setAlerts(al);
      setPrs(prList);
      setPos(poList);
      setGrns(grnList);
      setTransfers(trList);
      setLedger(ledList);
      setMaterials(matList);
      const firstStockMat = st.items[0]?.materialId ?? '';
      setConMatId((prev) => (st.items.some((i) => i.materialId === prev) ? prev : firstStockMat));
      setTrMatId((prev) => (st.items.some((i) => i.materialId === prev) ? prev : firstStockMat));
      const otherSite = sites.find((s) => s.id !== selectedSiteId)?.id ?? '';
      setTrToSite((prev) => (sites.some((s) => s.id === prev && s.id !== selectedSiteId) ? prev : otherSite));
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load inventory data.');
    }
  }, [selectedSiteId, sites]);

  useEffect(() => {
    void loadAll();
  }, [loadAll]);

  async function loadChallanDocs() {
    if (!selectedSiteId) return;
    try {
      const docs = await apiRequest<SiteDocumentItem[]>(`/api/sites/${selectedSiteId}/documents?category=3`);
      setChallanDocs(docs);
    } catch {
      setChallanDocs([]);
    }
  }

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

  // --- PR handlers ---
  function openNewPrModal() {
    const first = activeMaterials[0]?.id ?? '';
    setPrNumber(makeRef('PR'));
    setPrDate(todayIso());
    setPrRequiredBy('');
    setPrPurpose('');
    setPrLines([emptyPrLine(first)]);
    setShowNewPr(true);
  }

  async function handleCreatePr(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId) return;
    const matIds = prLines.map((l) => l.materialId);
    if (new Set(matIds).size !== matIds.length) {
      setError('Duplicate materials are not allowed in a single requisition.');
      return;
    }
    const payload = {
      requisitionNumber: prNumber.trim().toUpperCase(),
      requestDate: prDate,
      requiredByDate: prRequiredBy || null,
      purpose: prPurpose.trim() || null,
      lines: prLines.map((l) => ({
        materialId: l.materialId,
        requestedQuantity: Number(l.requestedQuantity),
        notes: l.notes.trim() || null
      }))
    };
    const ok = await runAction(
      () => apiRequest(`/api/sites/${selectedSiteId}/requisitions`, { method: 'POST', body: JSON.stringify(payload) }),
      `Created draft requisition ${payload.requisitionNumber}.`
    );
    if (ok) {
      setShowNewPr(false);
      setTab('prs');
    }
  }

  async function handleRejectPr(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId || !rejectPr) return;
    const ok = await runAction(
      () =>
        apiRequest(`/api/sites/${selectedSiteId}/requisitions/${rejectPr.id}/reject`, {
          method: 'POST',
          body: JSON.stringify({ reason: rejectReason.trim() })
        }),
      `${rejectPr.requisitionNumber} rejected.`
    );
    if (ok) {
      setRejectPr(null);
      setRejectReason('');
    }
  }

  // --- PO handlers ---
  function openNewPoModal() {
    const firstMat = activeMaterials[0];
    setPoSourcePr(null);
    setPoNumber(makeRef('PO'));
    setPoOrderDate(todayIso());
    setPoExpectedDate('');
    setPoSupplierName('');
    setPoSupplierPhone('');
    setPoSupplierGst('');
    setPoGstPercent('18');
    setPoNotes('');
    setPoLines([emptyPoLine(firstMat?.id ?? '', String(firstMat?.standardRate ?? 0))]);
    setShowNewPo(true);
  }

  async function openPoFromPr(pr: RequisitionItem) {
    if (!selectedSiteId) return;
    setError(null);
    try {
      const detail = await apiRequest<RequisitionDetail>(`/api/sites/${selectedSiteId}/requisitions/${pr.id}`);
      setPoSourcePr({ id: detail.id, requisitionNumber: detail.requisitionNumber });
      setPoNumber(makeRef('PO'));
      setPoOrderDate(todayIso());
      setPoExpectedDate(detail.requiredByDate ?? '');
      setPoSupplierName('');
      setPoSupplierPhone('');
      setPoSupplierGst('');
      setPoGstPercent('18');
      setPoNotes(detail.purpose ? `From ${detail.requisitionNumber}: ${detail.purpose}` : `From ${detail.requisitionNumber}`);
      setPoLines(
        detail.lines.map((l) => {
          const mat = materials.find((m) => m.id === l.materialId);
          return {
            key: makeIdempotencyKey(),
            materialId: l.materialId,
            orderedQuantity: String(l.requestedQuantity),
            unitRate: String(mat?.standardRate ?? 0)
          };
        })
      );
      setShowNewPo(true);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not load requisition lines.');
    }
  }

  async function handleCreatePo(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId) return;
    const matIds = poLines.map((l) => l.materialId);
    if (new Set(matIds).size !== matIds.length) {
      setError('Duplicate materials are not allowed in a single purchase order.');
      return;
    }
    const payload = {
      requisitionId: poSourcePr?.id ?? null,
      poNumber: poNumber.trim().toUpperCase(),
      orderDate: poOrderDate,
      expectedDeliveryDate: poExpectedDate || null,
      supplierName: poSupplierName.trim(),
      supplierPhone: poSupplierPhone.trim() || null,
      supplierGstNumber: poSupplierGst.trim().toUpperCase() || null,
      gstPercent: Number(poGstPercent || 0),
      notes: poNotes.trim() || null,
      lines: poLines.map((l) => ({
        materialId: l.materialId,
        orderedQuantity: Number(l.orderedQuantity),
        unitRate: Number(l.unitRate || 0)
      }))
    };
    const ok = await runAction(
      () => apiRequest(`/api/sites/${selectedSiteId}/purchase-orders`, { method: 'POST', body: JSON.stringify(payload) }),
      `Created draft PO ${payload.poNumber}${poSourcePr ? ` from ${poSourcePr.requisitionNumber}` : ''}.`
    );
    if (ok) {
      setShowNewPo(false);
      setPoSourcePr(null);
      setTab('pos');
    }
  }

  async function handleCancelPo(p: PurchaseOrderSummary) {
    if (!selectedSiteId) return;
    if (!window.confirm(`Cancel purchase order ${p.poNumber}?`)) return;
    await runAction(
      () => apiRequest(`/api/sites/${selectedSiteId}/purchase-orders/${p.id}/cancel`, { method: 'POST' }),
      `${p.poNumber} cancelled.`
    );
  }

  // --- GRN handlers ---
  function resetGrnCommon() {
    setGrnNumber(makeRef('GRN'));
    setGrnDate(todayIso());
    setGrnIdemKey(makeIdempotencyKey());
    setGrnSupplier('');
    setGrnChallan('');
    setGrnVehicle('');
    setGrnChallanDocId('');
    setGrnRemarks('');
    void loadChallanDocs();
  }

  async function openGrnModal(poId: string) {
    if (!selectedSiteId) return;
    setError(null);
    try {
      const detail = await apiRequest<PurchaseOrderDetail>(`/api/sites/${selectedSiteId}/purchase-orders/${poId}`);
      const initialQty: Record<string, string> = {};
      const initialBatch: Record<string, string> = {};
      detail.lines.forEach((l) => {
        if (l.pendingQuantity > 0) initialQty[l.id] = String(l.pendingQuantity);
        initialBatch[l.id] = '';
      });
      setGrnQuantities(initialQty);
      setGrnBatches(initialBatch);
      resetGrnCommon();
      setShowDirectGrn(false);
      setGrnPo(detail);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not load PO details.');
    }
  }

  function openDirectGrnModal() {
    const firstMat = activeMaterials[0];
    resetGrnCommon();
    setGrnPo(null);
    setDirectGrnLines([emptyDirectGrnLine(firstMat?.id ?? '', String(firstMat?.standardRate ?? 0))]);
    setShowDirectGrn(true);
  }

  async function handleGrnSubmit(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId) return;

    if (grnPo) {
      const lines = grnPo.lines
        .filter((l) => Number(grnQuantities[l.id] || 0) > 0)
        .map((l) => ({
          purchaseOrderLineId: l.id,
          materialId: l.materialId,
          receivedQuantity: Number(grnQuantities[l.id]),
          unitRate: l.unitRate,
          batchOrLot: grnBatches[l.id]?.trim() || null
        }));
      if (lines.length === 0) {
        setError('Enter a received quantity greater than 0 for at least one line.');
        return;
      }
      const ok = await runAction(
        () =>
          apiRequest(`/api/sites/${selectedSiteId}/grns`, {
            method: 'POST',
            body: JSON.stringify({
              purchaseOrderId: grnPo.id,
              grnNumber: grnNumber.trim().toUpperCase(),
              receivedDate: grnDate,
              supplierName: null,
              challanNumber: grnChallan.trim() || null,
              vehicleNumber: grnVehicle.trim() || null,
              challanDocumentId: grnChallanDocId || null,
              remarks: grnRemarks.trim() || null,
              idempotencyKey: grnIdemKey,
              lines
            })
          }),
        `GRN ${grnNumber.trim().toUpperCase()} posted and stock updated.`
      );
      if (ok) setGrnPo(null);
      return;
    }

    if (showDirectGrn) {
      if (!grnSupplier.trim()) {
        setError('Supplier name is required for a direct GRN.');
        return;
      }
      const ok = await runAction(
        () =>
          apiRequest(`/api/sites/${selectedSiteId}/grns`, {
            method: 'POST',
            body: JSON.stringify({
              purchaseOrderId: null,
              grnNumber: grnNumber.trim().toUpperCase(),
              receivedDate: grnDate,
              supplierName: grnSupplier.trim(),
              challanNumber: grnChallan.trim() || null,
              vehicleNumber: grnVehicle.trim() || null,
              challanDocumentId: grnChallanDocId || null,
              remarks: grnRemarks.trim() || null,
              idempotencyKey: grnIdemKey,
              lines: directGrnLines.map((l) => ({
                purchaseOrderLineId: null,
                materialId: l.materialId,
                receivedQuantity: Number(l.receivedQuantity),
                unitRate: Number(l.unitRate || 0),
                batchOrLot: l.batchOrLot.trim() || null
              }))
            })
          }),
        `Direct GRN ${grnNumber.trim().toUpperCase()} posted and stock updated.`
      );
      if (ok) {
        setShowDirectGrn(false);
        setTab('grns');
      }
    }
  }

  // --- Consumption & Transfer ---
  function openConsumeModal() {
    setConIdemKey(makeIdempotencyKey());
    setConQty('1');
    setConZone('');
    setShowConsume(true);
  }

  async function handleConsumeSubmit(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId) return;
    const conNo = makeRef('CON');
    const ok = await runAction(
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
            idempotencyKey: conIdemKey || makeIdempotencyKey()
          })
        }),
      `Consumption ${conNo} recorded.`
    );
    if (ok) setShowConsume(false);
  }

  function openTransferModal() {
    setTrIdemKey(makeIdempotencyKey());
    setTrQty('1');
    setTrVehicle('');
    setShowTransfer(true);
  }

  async function handleTransferSubmit(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId || !trToSite) return;
    const trNo = makeRef('TRN');
    const ok = await runAction(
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
            idempotencyKey: trIdemKey || makeIdempotencyKey()
          })
        }),
      `Transfer ${trNo} dispatched.`
    );
    if (ok) setShowTransfer(false);
  }

  // --- Materials Master ---
  function openNewMaterial() {
    setMCode(makeRef('MAT'));
    setMName('');
    setMCategory('Cement');
    setMUnit('Bags');
    setMReorder('0');
    setMRate('0');
    setMHsn('');
    setMActive(true);
    setEditingMat('new');
  }

  function openEditMaterial(m: MaterialItem) {
    setMCode(m.materialCode);
    setMName(m.name);
    setMCategory(m.category);
    setMUnit(m.unit);
    setMReorder(String(m.reorderLevel));
    setMRate(String(m.standardRate));
    setMHsn(m.hsnCode ?? '');
    setMActive(m.isActive);
    setEditingMat(m);
  }

  async function handleSaveMaterial(e: FormEvent) {
    e.preventDefault();
    if (!editingMat) return;
    const payload = {
      materialCode: mCode.trim().toUpperCase(),
      name: mName.trim(),
      category: mCategory.trim(),
      unit: mUnit.trim(),
      reorderLevel: Number(mReorder || 0),
      standardRate: Number(mRate || 0),
      hsnCode: mHsn.trim() || null,
      isActive: mActive
    };
    const ok = await runAction(
      () =>
        editingMat === 'new'
          ? apiRequest('/api/materials', { method: 'POST', body: JSON.stringify(payload) })
          : apiRequest(`/api/materials/${editingMat.id}`, { method: 'PUT', body: JSON.stringify(payload) }),
      editingMat === 'new' ? `Added material ${payload.materialCode}.` : `Updated material ${payload.materialCode}.`
    );
    if (ok) setEditingMat(null);
  }

  async function handleDeleteMaterial(m: MaterialItem) {
    if (!window.confirm(`Delete material "${m.materialCode} — ${m.name}"?`)) return;
    await runAction(
      () => apiRequest(`/api/materials/${m.id}`, { method: 'DELETE' }),
      `Deleted material ${m.materialCode}.`
    );
  }

  const poSubTotal = round2(poLines.reduce((sum, l) => sum + round2(Number(l.orderedQuantity || 0) * Number(l.unitRate || 0)), 0));
  const poGstAmount = round2((poSubTotal * Number(poGstPercent || 0)) / 100);
  const poTotal = round2(poSubTotal + poGstAmount);

  const filteredMaterials = materials.filter((m) => {
    const q = matSearch.trim().toLowerCase();
    if (!q) return true;
    return (
      m.materialCode.toLowerCase().includes(q) ||
      m.name.toLowerCase().includes(q) ||
      m.category.toLowerCase().includes(q)
    );
  });

  return (
    <>
      <div className="page-header">
        <div>
          <h1>Materials & Inventory</h1>
          <p>{selectedSite?.name} · PR → PO → GRN, stock ledger, transfers & materials master</p>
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
          {canFieldWrite && (
            <>
              <button type="button" className="btn" onClick={openDirectGrnModal} disabled={activeMaterials.length === 0}>
                <PackagePlus size={15} /> Direct GRN
              </button>
              <button type="button" className="btn" onClick={openConsumeModal} disabled={!stock?.items.length}>
                <PackageMinus size={15} /> Consume
              </button>
              <button type="button" className="btn btn-primary" onClick={openTransferModal} disabled={sites.length < 2 || !stock?.items.length}>
                <ArrowLeftRight size={15} /> Transfer
              </button>
            </>
          )}
        </div>
      </div>

      {error && <div className="alert alert-error"><span>{error}</span><button type="button" className="btn btn-sm" onClick={() => setError(null)}>Dismiss</button></div>}
      {notice && <div className="alert alert-ok"><span>{notice}</span><button type="button" className="btn btn-sm" onClick={() => setNotice(null)}>OK</button></div>}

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
          <button type="button" className={`tab-btn ${tab === 'prs' ? 'active' : ''}`} onClick={() => setTab('prs')}>Requisitions ({prs.length})</button>
          <button type="button" className={`tab-btn ${tab === 'pos' ? 'active' : ''}`} onClick={() => setTab('pos')}>Purchase Orders ({pos.length})</button>
          <button type="button" className={`tab-btn ${tab === 'grns' ? 'active' : ''}`} onClick={() => setTab('grns')}>GRNs ({grns.length})</button>
          <button type="button" className={`tab-btn ${tab === 'transfers' ? 'active' : ''}`} onClick={() => setTab('transfers')}>Transfers ({transfers.length})</button>
          <button type="button" className={`tab-btn ${tab === 'ledger' ? 'active' : ''}`} onClick={() => setTab('ledger')}>Stock Ledger</button>
          <button type="button" className={`tab-btn ${tab === 'materials' ? 'active' : ''}`} onClick={() => setTab('materials')}>Materials Master ({materials.length})</button>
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

        {tab === 'prs' && (
          <>
            {canFieldWrite && (
              <div style={{ display: 'flex', justifyContent: 'flex-end', marginBottom: 10 }}>
                <button type="button" className="btn btn-primary btn-sm" onClick={openNewPrModal} disabled={activeMaterials.length === 0}>
                  <Plus size={14} /> New Requisition (PR)
                </button>
              </div>
            )}
            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th>PR #</th>
                    <th>Dates</th>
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
                        <td>
                          {r.requestDate}
                          {r.requiredByDate && <div className="kpi-sub">Req by: {r.requiredByDate}</div>}
                        </td>
                        <td>
                          {r.purpose ?? '—'}
                          {r.rejectionReason && <div className="kpi-sub" style={{ color: '#b91c1c' }}>Rejected: {r.rejectionReason}</div>}
                        </td>
                        <td className="num">{r.lineCount}</td>
                        <td><span className={statusBadgeClass(r.status)}>{r.status}</span></td>
                        <td>
                          <div className="btn-group">
                            {r.status === 'Draft' && canFieldWrite && (
                              <button
                                type="button"
                                className="btn btn-sm"
                                disabled={busy}
                                onClick={() =>
                                  void runAction(
                                    () => apiRequest(`/api/sites/${selectedSiteId}/requisitions/${r.id}/submit`, { method: 'POST' }),
                                    `${r.requisitionNumber} submitted.`
                                  )
                                }
                              >
                                Submit
                              </button>
                            )}
                            {r.status === 'Submitted' && isManagement && (
                              <>
                                <button
                                  type="button"
                                  className="btn btn-sm btn-success"
                                  disabled={busy || isMaker}
                                  title={isMaker ? 'Maker-checker: cannot approve your own requisition' : undefined}
                                  onClick={() =>
                                    void runAction(
                                      () => apiRequest(`/api/sites/${selectedSiteId}/requisitions/${r.id}/approve`, { method: 'POST' }),
                                      `${r.requisitionNumber} approved.`
                                    )
                                  }
                                >
                                  <CheckCircle2 size={13} /> Approve
                                </button>
                                <button
                                  type="button"
                                  className="btn btn-sm btn-danger"
                                  disabled={busy}
                                  onClick={() => {
                                    setRejectReason('');
                                    setRejectPr(r);
                                  }}
                                >
                                  <XCircle size={13} /> Reject
                                </button>
                              </>
                            )}
                            {r.status === 'Approved' && isManagement && (
                              <button
                                type="button"
                                className="btn btn-sm btn-primary"
                                disabled={busy}
                                onClick={() => void openPoFromPr(r)}
                              >
                                <Plus size={13} /> Convert to PO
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
          </>
        )}

        {tab === 'pos' && (
          <>
            {isManagement && (
              <div style={{ display: 'flex', justifyContent: 'flex-end', marginBottom: 10 }}>
                <button type="button" className="btn btn-primary btn-sm" onClick={openNewPoModal} disabled={activeMaterials.length === 0}>
                  <Plus size={14} /> New Purchase Order
                </button>
              </div>
            )}
            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th>PO #</th>
                    <th>Dates</th>
                    <th>Supplier</th>
                    <th className="num">SubTotal / GST</th>
                    <th className="num">Total</th>
                    <th>Status</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {pos.length === 0 ? (
                    <tr><td colSpan={7} className="empty-state">No purchase orders found.</td></tr>
                  ) : pos.map((p) => (
                    <tr key={p.id}>
                      <td className="mono">{p.poNumber}</td>
                      <td>
                        {p.orderDate}
                        {p.expectedDeliveryDate && <div className="kpi-sub">ETA: {p.expectedDeliveryDate}</div>}
                      </td>
                      <td>
                        {p.supplierName}
                        <div className="kpi-sub">{p.lineCount} line{p.lineCount === 1 ? '' : 's'} · {p.grnCount} GRN</div>
                      </td>
                      <td className="num">
                        {formatMoney(p.subTotalAmount)}
                        <div className="kpi-sub">GST {p.gstPercent}% ({formatMoney(p.gstAmount)})</div>
                      </td>
                      <td className="num"><strong>{formatMoney(p.totalAmount)}</strong></td>
                      <td><span className={statusBadgeClass(p.status)}>{p.status}</span></td>
                      <td>
                        <div className="btn-group">
                          {p.status === 'Draft' && isManagement && (
                            <button
                              type="button"
                              className="btn btn-sm btn-success"
                              disabled={busy}
                              onClick={() =>
                                void runAction(
                                  () => apiRequest(`/api/sites/${selectedSiteId}/purchase-orders/${p.id}/issue`, { method: 'POST' }),
                                  `${p.poNumber} issued.`
                                )
                              }
                            >
                              <CheckCircle2 size={13} /> Issue
                            </button>
                          )}
                          {(p.status === 'Issued' || p.status === 'PartiallyReceived') && canFieldWrite && (
                            <button type="button" className="btn btn-sm btn-primary" disabled={busy} onClick={() => void openGrnModal(p.id)}>
                              Receive GRN
                            </button>
                          )}
                          {isManagement && (p.status === 'Draft' || (p.status === 'Issued' && p.grnCount === 0)) && (
                            <button type="button" className="btn btn-sm btn-danger" disabled={busy} onClick={() => void handleCancelPo(p)}>
                              <XCircle size={13} /> Cancel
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
          </>
        )}

        {tab === 'grns' && (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>GRN #</th>
                  <th>Received</th>
                  <th>Source</th>
                  <th>Supplier</th>
                  <th>Challan / Vehicle</th>
                  <th>Lines</th>
                </tr>
              </thead>
              <tbody>
                {grns.length === 0 ? (
                  <tr><td colSpan={6} className="empty-state">No GRNs posted yet.</td></tr>
                ) : grns.map((g) => (
                  <tr key={g.id}>
                    <td className="mono">{g.grnNumber}</td>
                    <td>{g.receivedDate}</td>
                    <td>{g.poNumber ? <span className="mono">{g.poNumber}</span> : <span className="badge badge-neutral">Direct</span>}</td>
                    <td>{g.supplierName}</td>
                    <td>
                      {g.challanNumber ?? '—'}
                      {g.vehicleNumber && <div className="kpi-sub mono">{g.vehicleNumber}</div>}
                    </td>
                    <td>
                      {g.lines.map((l, idx) => (
                        <div key={`${g.id}-${l.materialId}-${idx}`} className="kpi-sub">
                          <span className="mono">{l.materialCode}</span>: {formatQty(l.receivedQuantity)} {l.unit} @ {formatMoney(l.unitRate)}
                          {l.batchOrLot ? ` (Lot ${l.batchOrLot})` : ''}
                        </div>
                      ))}
                    </td>
                  </tr>
                ))}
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
                  const canReceiveHere =t.status === 'Dispatched' &&(role === 'Owner' || role === 'Accountant' || (canFieldWrite && t.toSiteId === selectedSiteId));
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
                            disabled={busy}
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

        {tab === 'materials' && (
          <>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 10, marginBottom: 10, flexWrap: 'wrap' }}>
              <input
                className="input"
                style={{ maxWidth: 280 }}
                value={matSearch}
                onChange={(e) => setMatSearch(e.target.value)}
                placeholder="Search code, name, or category..."
              />
              {isManagement && (
                <button type="button" className="btn btn-primary btn-sm" onClick={openNewMaterial}>
                  <Plus size={14} /> New Material
                </button>
              )}
            </div>
            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th>Code</th>
                    <th>Name</th>
                    <th>Category</th>
                    <th>Unit</th>
                    <th>HSN</th>
                    <th className="num">Reorder Level</th>
                    <th className="num">Std Rate</th>
                    <th>Status</th>
                    {isManagement && <th>Actions</th>}
                  </tr>
                </thead>
                <tbody>
                  {filteredMaterials.length === 0 ? (
                    <tr><td colSpan={isManagement ? 9 : 8} className="empty-state">No materials found.</td></tr>
                  ) : filteredMaterials.map((m) => (
                    <tr key={m.id}>
                      <td className="mono">{m.materialCode}</td>
                      <td><strong>{m.name}</strong></td>
                      <td>{m.category}</td>
                      <td>{m.unit}</td>
                      <td className="mono">{m.hsnCode ?? '—'}</td>
                      <td className="num">{formatQty(m.reorderLevel)}</td>
                      <td className="num">{formatMoney(m.standardRate)}</td>
                      <td><span className={m.isActive ? 'badge badge-ok' : 'badge badge-neutral'}>{m.isActive ? 'Active' : 'Inactive'}</span></td>
                      {isManagement && (
                        <td>
                          <div className="btn-group">
                            <button type="button" className="btn btn-sm" onClick={() => openEditMaterial(m)}>
                              <Pencil size={13} />
                            </button>
                            {isOwner && (
                              <button type="button" className="btn btn-sm btn-danger" onClick={() => void handleDeleteMaterial(m)}>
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

      {/* New PR Modal */}
      {showNewPr && (
        <div className="modal-backdrop">
          <div className="modal-card" style={{ maxWidth: 760 }}>
            <div className="card-header">
              <h3>New Material Requisition (PR)</h3>
              <button type="button" className="btn btn-sm" onClick={() => setShowNewPr(false)} disabled={busy}><X size={15} /></button>
            </div>
            <form onSubmit={handleCreatePr}>
              <div className="form-grid">
                <div className="field">
                  <label>PR # *</label>
                  <input className="input" maxLength={40} value={prNumber} onChange={(e) => setPrNumber(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Request Date *</label>
                  <input type="date" className="input" value={prDate} onChange={(e) => setPrDate(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Required By</label>
                  <input type="date" className="input" value={prRequiredBy} onChange={(e) => setPrRequiredBy(e.target.value)} />
                </div>
              </div>
              <div className="field">
                <label>Purpose</label>
                <input className="input" value={prPurpose} onChange={(e) => setPrPurpose(e.target.value)} placeholder="Slab casting week 4" />
              </div>
              <div className="card-header" style={{ marginTop: 10 }}>
                <h3>Requested Materials</h3>
                <button
                  type="button"
                  className="btn btn-sm"
                  onClick={() => {
                    const unused = activeMaterials.find((m) => !prLines.some((l) => l.materialId === m.id));
                    setPrLines((prev) => [...prev, emptyPrLine(unused?.id ?? '')]);
                  }}
                >
                  <Plus size={13} /> Add Line
                </button>
              </div>
              {prLines.map((line) => (
                <div key={line.key} style={{ border: '1px solid var(--border-light)', borderRadius: 8, padding: 10, marginBottom: 8 }}>
                  <div className="form-grid">
                    <div className="field">
                      <label>Material *</label>
                      <select
                        className="select"
                        value={line.materialId}
                        onChange={(e) => setPrLines((prev) => prev.map((x) => (x.key === line.key ? { ...x, materialId: e.target.value } : x)))}
                        required
                      >
                        <option value="">Select material...</option>
                        {activeMaterials.map((m) => (
                          <option key={m.id} value={m.id}>{m.materialCode} — {m.name} ({m.unit})</option>
                        ))}
                      </select>
                    </div>
                    <div className="field">
                      <label>Requested Qty *</label>
                      <input
                        className="input"
                        type="number"
                        step="0.001"
                        min="0.001"
                        value={line.requestedQuantity}
                        onChange={(e) => setPrLines((prev) => prev.map((x) => (x.key === line.key ? { ...x, requestedQuantity: e.target.value } : x)))}
                        required
                      />
                    </div>
                    <div className="field">
                      <label>Notes</label>
                      <input
                        className="input"
                        value={line.notes}
                        onChange={(e) => setPrLines((prev) => prev.map((x) => (x.key === line.key ? { ...x, notes: e.target.value } : x)))}
                      />
                    </div>
                  </div>
                  {prLines.length > 1 && (
                    <button type="button" className="btn btn-sm btn-danger" onClick={() => setPrLines((prev) => prev.filter((x) => x.key !== line.key))}>
                      <Trash2 size={13} /> Remove
                    </button>
                  )}
                </div>
              ))}
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setShowNewPr(false)} disabled={busy}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>Save Draft PR</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Reject PR Modal */}
      {rejectPr && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>Reject {rejectPr.requisitionNumber}</h3>
              <button type="button" className="btn btn-sm" onClick={() => setRejectPr(null)} disabled={busy}><X size={15} /></button>
            </div>
            <form onSubmit={handleRejectPr}>
              <div className="field">
                <label>Reason *</label>
                <textarea className="textarea" value={rejectReason} onChange={(e) => setRejectReason(e.target.value)} required />
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setRejectPr(null)} disabled={busy}>Cancel</button>
                <button type="submit" className="btn btn-danger" disabled={busy}>Reject PR</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* New PO Modal */}
      {showNewPo && (
        <div className="modal-backdrop">
          <div className="modal-card" style={{ maxWidth: 820 }}>
            <div className="card-header">
              <h3>{poSourcePr ? `Create PO from ${poSourcePr.requisitionNumber}` : 'New Purchase Order (PO)'}</h3>
              <button type="button" className="btn btn-sm" onClick={() => setShowNewPo(false)} disabled={busy}><X size={15} /></button>
            </div>
            <form onSubmit={handleCreatePo}>
              <div className="form-grid">
                <div className="field">
                  <label>PO # *</label>
                  <input className="input" maxLength={40} value={poNumber} onChange={(e) => setPoNumber(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Order Date *</label>
                  <input type="date" className="input" value={poOrderDate} onChange={(e) => setPoOrderDate(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Expected Delivery</label>
                  <input type="date" className="input" value={poExpectedDate} onChange={(e) => setPoExpectedDate(e.target.value)} />
                </div>
                <div className="field">
                  <label>Supplier Name *</label>
                  <input className="input" maxLength={160} value={poSupplierName} onChange={(e) => setPoSupplierName(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Supplier Phone</label>
                  <input className="input" value={poSupplierPhone} onChange={(e) => setPoSupplierPhone(e.target.value)} />
                </div>
                <div className="field">
                  <label>Supplier GST #</label>
                  <input className="input" value={poSupplierGst} onChange={(e) => setPoSupplierGst(e.target.value)} />
                </div>
                <div className="field">
                  <label>GST % (0–28) *</label>
                  <input className="input" type="number" step="0.01" min="0" max="28" value={poGstPercent} onChange={(e) => setPoGstPercent(e.target.value)} required />
                </div>
              </div>
              <div className="field">
                <label>Notes</label>
                <input className="input" value={poNotes} onChange={(e) => setPoNotes(e.target.value)} />
              </div>

              <div className="card-header" style={{ marginTop: 10 }}>
                <h3>Order Lines</h3>
                <button
                  type="button"
                  className="btn btn-sm"
                  onClick={() => {
                    const unused = activeMaterials.find((m) => !poLines.some((l) => l.materialId === m.id));
                    setPoLines((prev) => [...prev, emptyPoLine(unused?.id ?? '', String(unused?.standardRate ?? 0))]);
                  }}
                >
                  <Plus size={13} /> Add Line
                </button>
              </div>
              {poLines.map((line) => {
                const lineTotal = round2(Number(line.orderedQuantity || 0) * Number(line.unitRate || 0));
                return (
                  <div key={line.key} style={{ border: '1px solid var(--border-light)', borderRadius: 8, padding: 10, marginBottom: 8 }}>
                    <div className="form-grid">
                      <div className="field">
                        <label>Material *</label>
                        <select
                          className="select"
                          value={line.materialId}
                          onChange={(e) => {
                            const mat = activeMaterials.find((m) => m.id === e.target.value);
                            setPoLines((prev) =>
                              prev.map((x) =>
                                x.key === line.key
                                  ? { ...x, materialId: e.target.value, unitRate: String(mat?.standardRate ?? x.unitRate) }
                                  : x
                              )
                            );
                          }}
                          required
                        >
                          <option value="">Select material...</option>
                          {activeMaterials.map((m) => (
                            <option key={m.id} value={m.id}>{m.materialCode} — {m.name} ({m.unit})</option>
                          ))}
                        </select>
                      </div>
                      <div className="field">
                        <label>Ordered Qty *</label>
                        <input
                          className="input"
                          type="number"
                          step="0.001"
                          min="0.001"
                          value={line.orderedQuantity}
                          onChange={(e) => setPoLines((prev) => prev.map((x) => (x.key === line.key ? { ...x, orderedQuantity: e.target.value } : x)))}
                          required
                        />
                      </div>
                      <div className="field">
                        <label>Unit Rate *</label>
                        <input
                          className="input"
                          type="number"
                          step="0.01"
                          min="0"
                          value={line.unitRate}
                          onChange={(e) => setPoLines((prev) => prev.map((x) => (x.key === line.key ? { ...x, unitRate: e.target.value } : x)))}
                          required
                        />
                      </div>
                    </div>
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                      <span className="kpi-sub">Line Subtotal: <strong>{formatMoney(lineTotal)}</strong></span>
                      {poLines.length > 1 && (
                        <button type="button" className="btn btn-sm btn-danger" onClick={() => setPoLines((prev) => prev.filter((x) => x.key !== line.key))}>
                          <Trash2 size={13} /> Remove
                        </button>
                      )}
                    </div>
                  </div>
                );
              })}

              <div className="kpi-sub" style={{ marginBottom: 10 }}>
                Subtotal: <strong>{formatMoney(poSubTotal)}</strong> · GST ({poGstPercent || 0}%): <strong>{formatMoney(poGstAmount)}</strong> · Total: <strong>{formatMoney(poTotal)}</strong>
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setShowNewPo(false)} disabled={busy}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>Save Draft PO</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* GRN Modal (PO-linked or Direct) */}
      {(grnPo || showDirectGrn) && (
        <div className="modal-backdrop">
          <div className="modal-card" style={{ maxWidth: 780 }}>
            <div className="card-header">
              <h3>{grnPo ? `Receive GRN — ${grnPo.poNumber}` : 'Direct GRN (Without PO)'}</h3>
              <button
                type="button"
                className="btn btn-sm"
                disabled={busy}
                onClick={() => {
                  setGrnPo(null);
                  setShowDirectGrn(false);
                }}
              >
                <X size={15} />
              </button>
            </div>
            <form onSubmit={handleGrnSubmit}>
              <div className="form-grid">
                <div className="field">
                  <label>GRN # *</label>
                  <input className="input" maxLength={40} value={grnNumber} onChange={(e) => setGrnNumber(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Received Date *</label>
                  <input type="date" className="input" value={grnDate} onChange={(e) => setGrnDate(e.target.value)} required />
                </div>
                {showDirectGrn && (
                  <div className="field">
                    <label>Supplier Name *</label>
                    <input className="input" value={grnSupplier} onChange={(e) => setGrnSupplier(e.target.value)} required />
                  </div>
                )}
                <div className="field">
                  <label>Challan Number</label>
                  <input className="input" value={grnChallan} onChange={(e) => setGrnChallan(e.target.value)} />
                </div>
                <div className="field">
                  <label>Vehicle Number</label>
                  <input className="input" value={grnVehicle} onChange={(e) => setGrnVehicle(e.target.value)} placeholder="MH-04-AB-1122" />
                </div>
                <div className="field">
                  <label>Challan Document (optional)</label>
                  <select className="select" value={grnChallanDocId} onChange={(e) => setGrnChallanDocId(e.target.value)}>
                    <option value="">None</option>
                    {challanDocs.map((d) => (
                      <option key={d.id} value={d.id}>{d.fileName}</option>
                    ))}
                  </select>
                </div>
              </div>
              <div className="field">
                <label>Remarks</label>
                <input className="input" value={grnRemarks} onChange={(e) => setGrnRemarks(e.target.value)} />
              </div>

              {grnPo &&
                grnPo.lines.map((l) => (
                  <div className="form-grid" key={l.id} style={{ border: '1px solid var(--border-light)', borderRadius: 8, padding: 10, marginBottom: 8 }}>
                    <div className="field">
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
                    <div className="field">
                      <label>Batch / Lot (optional)</label>
                      <input
                        className="input"
                        value={grnBatches[l.id] ?? ''}
                        onChange={(e) => setGrnBatches((prev) => ({ ...prev, [l.id]: e.target.value }))}
                      />
                    </div>
                  </div>
                ))}

              {showDirectGrn && (
                <>
                  <div className="card-header" style={{ marginTop: 10 }}>
                    <h3>Received Lines</h3>
                    <button
                      type="button"
                      className="btn btn-sm"
                      onClick={() => {
                        const first = activeMaterials[0];
                        setDirectGrnLines((prev) => [...prev, emptyDirectGrnLine(first?.id ?? '', String(first?.standardRate ?? 0))]);
                      }}
                    >
                      <Plus size={13} /> Add Line
                    </button>
                  </div>
                  {directGrnLines.map((line) => (
                    <div key={line.key} style={{ border: '1px solid var(--border-light)', borderRadius: 8, padding: 10, marginBottom: 8 }}>
                      <div className="form-grid">
                        <div className="field">
                          <label>Material *</label>
                          <select
                            className="select"
                            value={line.materialId}
                            onChange={(e) => {
                              const mat = activeMaterials.find((m) => m.id === e.target.value);
                              setDirectGrnLines((prev) =>
                                prev.map((x) =>
                                  x.key === line.key
                                    ? { ...x, materialId: e.target.value, unitRate: String(mat?.standardRate ?? x.unitRate) }
                                    : x
                                )
                              );
                            }}
                            required
                          >
                            <option value="">Select material...</option>
                            {activeMaterials.map((m) => (
                              <option key={m.id} value={m.id}>{m.materialCode} — {m.name} ({m.unit})</option>
                            ))}
                          </select>
                        </div>
                        <div className="field">
                          <label>Received Qty *</label>
                          <input
                            className="input"
                            type="number"
                            step="0.001"
                            min="0.001"
                            value={line.receivedQuantity}
                            onChange={(e) => setDirectGrnLines((prev) => prev.map((x) => (x.key === line.key ? { ...x, receivedQuantity: e.target.value } : x)))}
                            required
                          />
                        </div>
                        <div className="field">
                          <label>Unit Rate *</label>
                          <input
                            className="input"
                            type="number"
                            step="0.01"
                            min="0"
                            value={line.unitRate}
                            onChange={(e) => setDirectGrnLines((prev) => prev.map((x) => (x.key === line.key ? { ...x, unitRate: e.target.value } : x)))}
                            required
                          />
                        </div>
                        <div className="field">
                          <label>Batch / Lot</label>
                          <input
                            className="input"
                            value={line.batchOrLot}
                            onChange={(e) => setDirectGrnLines((prev) => prev.map((x) => (x.key === line.key ? { ...x, batchOrLot: e.target.value } : x)))}
                          />
                        </div>
                      </div>
                      {directGrnLines.length > 1 && (
                        <button type="button" className="btn btn-sm btn-danger" onClick={() => setDirectGrnLines((prev) => prev.filter((x) => x.key !== line.key))}>
                          <Trash2 size={13} /> Remove
                        </button>
                      )}
                    </div>
                  ))}
                </>
              )}

              <div className="form-actions">
                <button
                  type="button"
                  className="btn"
                  disabled={busy}
                  onClick={() => {
                    setGrnPo(null);
                    setShowDirectGrn(false);
                  }}
                >
                  Cancel
                </button>
                <button type="submit" className="btn btn-primary" disabled={busy}>Post GRN</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Consumption Modal */}
      {showConsume && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>Record Material Consumption</h3>
              <button type="button" className="btn btn-sm" onClick={() => setShowConsume(false)} disabled={busy}><X size={15} /></button>
            </div>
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
                <button type="button" className="btn" onClick={() => setShowConsume(false)} disabled={busy}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>Save Consumption</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Inter-Site Transfer Modal */}
      {showTransfer && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>Dispatch Inter-Site Transfer</h3>
              <button type="button" className="btn btn-sm" onClick={() => setShowTransfer(false)} disabled={busy}><X size={15} /></button>
            </div>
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
                <button type="button" className="btn" onClick={() => setShowTransfer(false)} disabled={busy}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>Dispatch</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Material Master Modal */}
      {editingMat && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>{editingMat === 'new' ? 'New Material' : `Edit Material — ${editingMat.materialCode}`}</h3>
              <button type="button" className="btn btn-sm" onClick={() => setEditingMat(null)} disabled={busy}><X size={15} /></button>
            </div>
            <form onSubmit={handleSaveMaterial}>
              <div className="form-grid">
                <div className="field">
                  <label>Material Code *</label>
                  <input className="input" maxLength={32} value={mCode} onChange={(e) => setMCode(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Category *</label>
                  <input className="input" maxLength={80} value={mCategory} onChange={(e) => setMCategory(e.target.value)} placeholder="Cement / Steel / Aggregates" required />
                </div>
              </div>
              <div className="field">
                <label>Material Name *</label>
                <input className="input" maxLength={160} value={mName} onChange={(e) => setMName(e.target.value)} placeholder="OPC 53 Grade Cement (50kg)" required />
              </div>
              <div className="form-grid">
                <div className="field">
                  <label>Unit *</label>
                  <input className="input" maxLength={24} value={mUnit} onChange={(e) => setMUnit(e.target.value)} placeholder="Bags / MT / Cum" required />
                </div>
                <div className="field">
                  <label>Reorder Level *</label>
                  <input className="input" type="number" step="0.001" min="0" value={mReorder} onChange={(e) => setMReorder(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Standard Rate *</label>
                  <input className="input" type="number" step="0.01" min="0" value={mRate} onChange={(e) => setMRate(e.target.value)} required />
                </div>
                <div className="field">
                  <label>HSN Code</label>
                  <input className="input" maxLength={20} value={mHsn} onChange={(e) => setMHsn(e.target.value)} placeholder="2523" />
                </div>
              </div>
              <label style={{ display: 'inline-flex', alignItems: 'center', gap: 6, marginBottom: 10, cursor: 'pointer' }}>
                <input type="checkbox" checked={mActive} onChange={(e) => setMActive(e.target.checked)} />
                Active material
              </label>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setEditingMat(null)} disabled={busy}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>{editingMat === 'new' ? 'Create Material' : 'Save Changes'}</button>
              </div>
            </form>
          </div>
        </div>
      )}
    </>
  );
}