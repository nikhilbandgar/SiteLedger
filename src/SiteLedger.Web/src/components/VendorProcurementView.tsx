import { useCallback, useEffect, useState, type FormEvent } from 'react';
import {
  CheckCircle2,
  Download,
  Eye,
  MessageCircle,
  Plus,
  Printer,
  Scale,
  Trash2,
  X
} from 'lucide-react';
import { apiRequest, downloadProtectedFile, openProtectedFile } from '../api';
import { useAuth } from '../AuthContext';
import { formatMoney, statusBadgeClass } from '../format';
import { formatWhatsAppBillMessage } from '../whatsapp';
import { WhatsAppShareModal, type WhatsAppSharePayload } from './FinanceModals';

type SubTab = 'quotations' | 'pos' | 'invoices';

interface VendorOption {
  id: string;
  vendorCode: string;
  name: string;
  phone: string | null;
  gstin: string | null;
  paymentTermsDays: number;
}

interface RequisitionOption {
  id: string;
  requisitionNumber: string;
  status: string;
  requestDate: string;
}

interface MaterialOption {
  id: string;
  materialCode: string;
  name: string;
  unit: string;
  standardRate: number;
}

interface DocOption {
  id: string;
  fileName: string;
  uploadStatus?: string;
}

interface GrnOption {
  id: string;
  grnNumber: string;
  purchaseOrderId: string | null;
  supplierName: string;
}

interface QuotationLine {
  id: string;
  materialId: string | null;
  materialCode: string | null;
  itemDescription: string;
  unit: string;
  quantity: number;
  unitRate: number;
  gstPercent: number;
  taxAmount: number;
  lineTotal: number;
}

interface QuotationItem {
  id: string;
  quotationNumber: string;
  quotationDate: string;
  validUntil: string | null;
  vendorId: string;
  vendorCode: string;
  vendorName: string;
  materialRequisitionId: string | null;
  requisitionNumber: string | null;
  deliveryDays: number | null;
  paymentTerms: string | null;
  subTotal: number;
  gstAmount: number;
  freightAmount: number;
  discountAmount: number;
  totalAmount: number;
  status: string;
  lines: QuotationLine[];
}

interface CompareResult {
  materialRequisitionId: string;
  quotations: {
    rank: number;
    id: string;
    quotationNumber: string;
    vendorName: string;
    deliveryDays: number | null;
    paymentTerms: string | null;
    subTotal: number;
    gstAmount: number;
    freightAmount: number;
    discountAmount: number;
    totalAmount: number;
    status: string;
    isLowestTotal: boolean;
  }[];
  lineComparison: {
    materialId: string | null;
    itemDescription: string;
    unit: string;
    minUnitRate: number;
    offers: {
      quotationId: string;
      vendorName: string;
      quantity: number;
      unitRate: number;
      gstPercent: number;
      lineTotal: number;
      isLowestRate: boolean;
    }[];
  }[];
}

interface PoItem {
  id: string;
  poNumber: string;
  requisitionId: string | null;
  requisitionNumber: string | null;
  vendorId: string | null;
  vendorCode: string | null;
  quotationNumber: string | null;
  orderDate: string;
  expectedDeliveryDate: string | null;
  supplierName: string;
  subTotalAmount: number;
  gstPercent: number;
  gstAmount: number;
  totalAmount: number;
  status: string;
  createdByUserId: string;
  rejectionReason: string | null;
  lineCount: number;
  grnCount: number;
}

interface PoDetail {
  id: string;
  poNumber: string;
  requisitionNumber: string | null;
  vendorId: string | null;
  vendorCode: string | null;
  quotationNumber: string | null;
  orderDate: string;
  expectedDeliveryDate: string | null;
  supplierName: string;
  supplierPhone: string | null;
  supplierGstNumber: string | null;
  gstPercent: number;
  subTotalAmount: number;
  gstAmount: number;
  totalAmount: number;
  status: string;
  notes: string | null;
  lines: {
    id: string;
    materialCode: string;
    materialName: string;
    unit: string;
    orderedQuantity: number;
    receivedQuantity: number;
    unitRate: number;
    lineAmount: number;
  }[];
  grns: {
    id: string;
    grnNumber: string;
    receivedDate: string;
    challanNumber: string | null;
    vehicleNumber: string | null;
  }[];
}

interface VendorPaymentItem {
  id: string;
  voucherNumber: string;
  paidDate: string;
  amount: number;
  paymentMode: string;
  paymentReference: string | null;
}

interface VendorInvoiceItem {
  id: string;
  invoiceNumber: string;
  vendorBillRef: string | null;
  invoiceDate: string;
  dueDate: string | null;
  vendorId: string;
  vendorCode: string;
  vendorName: string;
  purchaseOrderId: string | null;
  poNumber: string | null;
  goodsReceiptNoteId: string | null;
  grnNumber: string | null;
  taxableAmount: number;
  gstAmount: number;
  otherChargesAmount: number;
  discountAmount: number;
  totalAmount: number;
  tdsPercent: number;
  tdsAmount: number;
  netPayableAmount: number;
  paidAmount: number;
  balanceDue: number;
  status: string;
  payments: VendorPaymentItem[];
}

interface DraftQuoteLine {
  materialId: string;
  itemDescription: string;
  unit: string;
  quantity: string;
  unitRate: string;
  gstPercent: string;
}

interface DraftPoLine {
  materialId: string;
  orderedQuantity: string;
  unitRate: string;
}

const PAYMENT_MODES = [
  { value: 1, label: 'Bank Transfer' },
  { value: 2, label: 'UPI' },
  { value: 3, label: 'Cheque' },
  { value: 4, label: 'Cash' }
];

const round2 = (n: number) => Math.round((n + Number.EPSILON) * 100) / 100;
const todayIso = () => new Date().toISOString().slice(0, 10);
const makeRef = (prefix: string) =>
  `${prefix}-${Math.random().toString(36).slice(2, 7).toUpperCase()}`;
const makeIdemKey = () =>
  typeof crypto !== 'undefined' && 'randomUUID' in crypto
    ? crypto.randomUUID()
    : `${Date.now()}-${Math.random().toString(36).slice(2)}`;

export function VendorProcurementView() {
  const { session, selectedSiteId, selectedSite } = useAuth();
  const role = session?.user.role;
  const isOwner = role === 'Owner' || role === 'SuperAdmin';
  const canManagePo = isOwner || role === 'ProjectManager' || role === 'PurchaseManager';
  const canAddInvoice = isOwner || role === 'Accountant' || role === 'PurchaseManager';
  const canPay = isOwner || role === 'Accountant';

  const companyLabel = (() => {
    const s = session as unknown as {
      company?: { name?: string; displayName?: string };
      companyName?: string;
      user?: { companyName?: string };
    } | null;
    return (
      s?.company?.displayName ??
      s?.company?.name ??
      s?.companyName ??
      s?.user?.companyName ??
      selectedSite?.name ??
      'SiteLedger'
    );
  })();
  const siteLabel = selectedSite ? `${selectedSite.name} (${selectedSite.siteCode})` : 'Site';

  const [tab, setTab] = useState<SubTab>('quotations');
  const [vendors, setVendors] = useState<VendorOption[]>([]);
  const [prs, setPrs] = useState<RequisitionOption[]>([]);
  const [materials, setMaterials] = useState<MaterialOption[]>([]);
  const [docs, setDocs] = useState<DocOption[]>([]);
  const [grns, setGrns] = useState<GrnOption[]>([]);
  const [quotes, setQuotes] = useState<QuotationItem[]>([]);
  const [pos, setPos] = useState<PoItem[]>([]);
  const [invoices, setInvoices] = useState<VendorInvoiceItem[]>([]);

  const [comparePrId, setComparePrId] = useState('');
  const [comparison, setComparison] = useState<CompareResult | null>(null);

  const [loading, setLoading] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // Modals
  const [showQuoteModal, setShowQuoteModal] = useState(false);
  const [showPoModal, setShowPoModal] = useState(false);
  const [showInvModal, setShowInvModal] = useState(false);
  const [payTarget, setPayTarget] = useState<VendorInvoiceItem | null>(null);
  const [viewPo, setViewPo] = useState<PoDetail | null>(null);
  const [viewInv, setViewInv] = useState<VendorInvoiceItem | null>(null);
  const [waPayload, setWaPayload] = useState<WhatsAppSharePayload | null>(null);

  // Quote form state
  const [qVendorId, setQVendorId] = useState('');
  const [qPrId, setQPrId] = useState('');
  const [qNumber, setQNumber] = useState('');
  const [qDate, setQDate] = useState(todayIso);
  const [qValidUntil, setQValidUntil] = useState('');
  const [qDeliveryDays, setQDeliveryDays] = useState('');
  const [qPaymentTerms, setQPaymentTerms] = useState('');
  const [qFreight, setQFreight] = useState('0');
  const [qDiscount, setQDiscount] = useState('0');
  const [qDocId, setQDocId] = useState('');
  const [qNotes, setQNotes] = useState('');
  const [qLines, setQLines] = useState<DraftQuoteLine[]>([]);

  // PO form state
  const [poVendorId, setPoVendorId] = useState('');
  const [poPrId, setPoPrId] = useState('');
  const [poNumber, setPoNumber] = useState('');
  const [poOrderDate, setPoOrderDate] = useState(todayIso);
  const [poDeliveryDate, setPoDeliveryDate] = useState('');
  const [poGstPercent, setPoGstPercent] = useState('18');
  const [poNotes, setPoNotes] = useState('');
  const [poLines, setPoLines] = useState<DraftPoLine[]>([]);

  // Vendor invoice form state
  const [invVendorId, setInvVendorId] = useState('');
  const [invPoId, setInvPoId] = useState('');
  const [invGrnId, setInvGrnId] = useState('');
  const [invNumber, setInvNumber] = useState('');
  const [invBillRef, setInvBillRef] = useState('');
  const [invDate, setInvDate] = useState(todayIso);
  const [invDueDate, setInvDueDate] = useState('');
  const [invTaxable, setInvTaxable] = useState('');
  const [invGst, setInvGst] = useState('0');
  const [invOther, setInvOther] = useState('0');
  const [invDiscount, setInvDiscount] = useState('0');
  const [invTdsPct, setInvTdsPct] = useState('0');
  const [invDocId, setInvDocId] = useState('');
  const [invNotes, setInvNotes] = useState('');

  // Vendor payment form state
  const [payVoucher, setPayVoucher] = useState('');
  const [payDate, setPayDate] = useState(todayIso);
  const [payAmount, setPayAmount] = useState('');
  const [payMode, setPayMode] = useState(1);
  const [payRef, setPayRef] = useState('');
  const [payNotes, setPayNotes] = useState('');
  const [payIdemKey, setPayIdemKey] = useState('');

  const loadAll = useCallback(async () => {
    if (!selectedSiteId) return;
    setLoading(true);
    setError(null);
    try {
      const [vList, prList, matList, docList, grnList, qList, poList, invList] = await Promise.all([
        apiRequest<VendorOption[]>('/api/vendors?activeOnly=true').catch(() => []),
        apiRequest<RequisitionOption[]>(`/api/sites/${selectedSiteId}/requisitions`).catch(() => []),
        apiRequest<MaterialOption[]>('/api/materials').catch(() => []),
        apiRequest<DocOption[]>(`/api/sites/${selectedSiteId}/documents`).catch(() => []),
        apiRequest<GrnOption[]>(`/api/sites/${selectedSiteId}/grns`).catch(() => []),
        apiRequest<QuotationItem[]>(`/api/sites/${selectedSiteId}/vendor-quotations`),
        apiRequest<PoItem[]>(`/api/sites/${selectedSiteId}/purchase-orders`),
        apiRequest<VendorInvoiceItem[]>(`/api/sites/${selectedSiteId}/vendor-invoices`)
      ]);
      setVendors(vList);
      setPrs(prList);
      setMaterials(matList);
      setDocs(docList.filter((d) => !d.uploadStatus || d.uploadStatus === 'Uploaded'));
      setGrns(grnList);
      setQuotes(qList);
      setPos(poList);
      setInvoices(invList);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load procurement data.');
    } finally {
      setLoading(false);
    }
  }, [selectedSiteId]);

  useEffect(() => {
    setComparison(null);
    setViewPo(null);
    setViewInv(null);
    void loadAll();
  }, [loadAll]);

  function vendorPhoneById(vendorId: string | null): string {
    if (!vendorId) return '';
    return vendors.find((v) => v.id === vendorId)?.phone ?? '';
  }

  async function handlePrintPdf(pdfUrl: string, filename: string) {
    setBusy(true);
    setError(null);
    try {
      await openProtectedFile(`${pdfUrl}?inline=true`, filename);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to open PDF for printing.');
    } finally {
      setBusy(false);
    }
  }

  async function handleDownloadPdf(pdfUrl: string, filename: string) {
    setBusy(true);
    setError(null);
    try {
      await downloadProtectedFile(pdfUrl, filename);
      setNotice(`Downloaded ${filename}.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to download PDF.');
    } finally {
      setBusy(false);
    }
  }

  function openQuotationWhatsApp(q: QuotationItem) {
    if (!selectedSiteId) return;
    setWaPayload({
      title: `Share Quotation — ${q.quotationNumber}`,
      subtitle: `${q.vendorName} · ${q.status}`,
      defaultPhone: vendorPhoneById(q.vendorId),
      defaultMessage: formatWhatsAppBillMessage({
        companyName: companyLabel,
        siteLabel,
        docTitle: 'VENDOR QUOTATION',
        docNumber: q.quotationNumber,
        partyLabel: 'Vendor',
        partyName: q.vendorName,
        amount: formatMoney(q.totalAmount),
        status: q.status,
        date: q.quotationDate,
        extraLines: [
          ...(q.requisitionNumber ? [`PR Ref: ${q.requisitionNumber}`] : []),
          ...(q.validUntil ? [`Valid Until: ${q.validUntil}`] : []),
          ...(q.deliveryDays != null ? [`Delivery: ${q.deliveryDays} days`] : []),
          ...(q.paymentTerms ? [`Payment Terms: ${q.paymentTerms}`] : []),
          `Items: ${q.lines.length} line(s)`
        ]
      }),
      pdfUrl: `/api/sites/${selectedSiteId}/exports/vendor-quotations/${q.id}/pdf`,
      pdfFilename: `${q.quotationNumber}.pdf`
    });
  }

  function openPoWhatsApp(p: {
    id: string;
    poNumber: string;
    vendorId: string | null;
    supplierName: string;
    supplierPhone?: string | null;
    requisitionNumber: string | null;
    quotationNumber: string | null;
    orderDate: string;
    expectedDeliveryDate: string | null;
    totalAmount: number;
    status: string;
    lineCount: number;
  }) {
    if (!selectedSiteId) return;
    setWaPayload({
      title: `Share Purchase Order — ${p.poNumber}`,
      subtitle: `${p.supplierName} · ${p.status}`,
      defaultPhone: p.supplierPhone || vendorPhoneById(p.vendorId),
      defaultMessage: formatWhatsAppBillMessage({
        companyName: companyLabel,
        siteLabel,
        docTitle: 'PURCHASE ORDER',
        docNumber: p.poNumber,
        partyLabel: 'Supplier / Vendor',
        partyName: p.supplierName,
        amount: formatMoney(p.totalAmount),
        status: p.status,
        date: p.orderDate,
        extraLines: [
          ...(p.requisitionNumber ? [`PR Ref: ${p.requisitionNumber}`] : []),
          ...(p.quotationNumber ? [`Quotation Ref: ${p.quotationNumber}`] : []),
          ...(p.expectedDeliveryDate ? [`Expected Delivery: ${p.expectedDeliveryDate}`] : []),
          `Items: ${p.lineCount} line(s)`
        ]
      }),
      pdfUrl: `/api/sites/${selectedSiteId}/exports/purchase-orders/${p.id}/pdf`,
      pdfFilename: `${p.poNumber}.pdf`
    });
  }

  function openInvoiceWhatsApp(inv: VendorInvoiceItem) {
    if (!selectedSiteId) return;
    const lastPayment = inv.payments.length > 0 ? inv.payments[inv.payments.length - 1] : null;
    setWaPayload({
      title: `Share Vendor Invoice — ${inv.invoiceNumber}`,
      subtitle: `${inv.vendorName} · ${inv.status}`,
      defaultPhone: vendorPhoneById(inv.vendorId),
      defaultMessage: formatWhatsAppBillMessage({
        companyName: companyLabel,
        siteLabel,
        docTitle: inv.status === 'Paid' ? 'VENDOR PAYMENT RECEIPT' : 'VENDOR INVOICE & PAYMENT SUMMARY',
        docNumber: inv.invoiceNumber,
        partyLabel: 'Vendor',
        partyName: inv.vendorName,
        amount: formatMoney(inv.netPayableAmount),
        status: inv.status,
        date: inv.invoiceDate,
        extraLines: [
          ...(inv.vendorBillRef ? [`Vendor Bill Ref: ${inv.vendorBillRef}`] : []),
          ...(inv.poNumber ? [`PO Ref: ${inv.poNumber}`] : []),
          ...(inv.grnNumber ? [`GRN Ref: ${inv.grnNumber}`] : []),
          `Paid: ${formatMoney(inv.paidAmount)}`,
          `Balance Due: ${formatMoney(inv.balanceDue)}`,
          ...(lastPayment
            ? [
                `Last Payment: ${lastPayment.voucherNumber} (${lastPayment.paymentMode}${
                  lastPayment.paymentReference ? ` · ${lastPayment.paymentReference}` : ''
                }) on ${lastPayment.paidDate}`
              ]
            : [])
        ]
      }),
      pdfUrl: `/api/sites/${selectedSiteId}/exports/vendor-invoices/${inv.id}/pdf`,
      pdfFilename: `${inv.invoiceNumber}.pdf`
    });
  }

  async function openPoDetail(poId: string) {
    if (!selectedSiteId) return;
    setBusy(true);
    setError(null);
    try {
      const detail = await apiRequest<PoDetail>(`/api/sites/${selectedSiteId}/purchase-orders/${poId}`);
      setViewPo(detail);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load PO details.');
    } finally {
      setBusy(false);
    }
  }

  function openNewQuote() {
    setQVendorId(vendors[0]?.id ?? '');
    setQPrId(comparePrId || '');
    setQNumber('');
    setQDate(todayIso());
    setQValidUntil('');
    setQDeliveryDays('');
    setQPaymentTerms('');
    setQFreight('0');
    setQDiscount('0');
    setQDocId('');
    setQNotes('');
    setQLines([{ materialId: '', itemDescription: '', unit: 'Bags', quantity: '1', unitRate: '0', gstPercent: '18' }]);
    setShowQuoteModal(true);
  }

  function openNewPo() {
    setPoVendorId(vendors[0]?.id ?? '');
    setPoPrId('');
    setPoNumber(makeRef('PO'));
    setPoOrderDate(todayIso());
    setPoDeliveryDate('');
    setPoGstPercent('18');
    setPoNotes('');
    setPoLines([{ materialId: materials[0]?.id ?? '', orderedQuantity: '1', unitRate: String(materials[0]?.standardRate ?? 0) }]);
    setShowPoModal(true);
  }

  function openNewInvoice() {
    setInvVendorId(vendors[0]?.id ?? '');
    setInvPoId('');
    setInvGrnId('');
    setInvNumber('');
    setInvBillRef('');
    setInvDate(todayIso());
    setInvDueDate('');
    setInvTaxable('');
    setInvGst('0');
    setInvOther('0');
    setInvDiscount('0');
    setInvTdsPct('0');
    setInvDocId('');
    setInvNotes('');
    setShowInvModal(true);
  }

  function openPayModal(inv: VendorInvoiceItem) {
    setPayTarget(inv);
    setPayVoucher(makeRef('VPAY'));
    setPayDate(todayIso());
    setPayAmount(inv.balanceDue.toFixed(2));
    setPayMode(1);
    setPayRef('');
    setPayNotes('');
    setPayIdemKey(makeIdemKey());
  }

  async function handleCompare() {
    if (!selectedSiteId || !comparePrId) return;
    setBusy(true);
    setError(null);
    try {
      const res = await apiRequest<CompareResult>(
        `/api/sites/${selectedSiteId}/vendor-quotations/compare?materialRequisitionId=${comparePrId}`
      );
      setComparison(res);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to compare quotations.');
    } finally {
      setBusy(false);
    }
  }

  async function handleSaveQuote(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const res = await apiRequest<{ quotationNumber: string }>(`/api/sites/${selectedSiteId}/vendor-quotations`, {
        method: 'POST',
        body: JSON.stringify({
          vendorId: qVendorId,
          materialRequisitionId: qPrId || null,
          quotationNumber: qNumber.trim() || null,
          quotationDate: qDate,
          validUntil: qValidUntil || null,
          deliveryDays: qDeliveryDays.trim() === '' ? null : Number(qDeliveryDays),
          paymentTerms: qPaymentTerms.trim() || null,
          freightAmount: Number(qFreight || 0),
          discountAmount: Number(qDiscount || 0),
          supportingDocumentId: qDocId || null,
          notes: qNotes.trim() || null,
          lines: qLines.map((l) => ({
            materialId: l.materialId || null,
            itemDescription: l.itemDescription.trim(),
            unit: l.unit.trim(),
            quantity: Number(l.quantity || 0),
            unitRate: Number(l.unitRate || 0),
            gstPercent: Number(l.gstPercent || 0)
          }))
        })
      });
      setShowQuoteModal(false);
      setNotice(`Recorded quotation ${res.quotationNumber}.`);
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to save quotation.');
    } finally {
      setBusy(false);
    }
  }

  async function handleSelectQuote(q: QuotationItem) {
    if (!selectedSiteId) return;
    setBusy(true);
    setError(null);
    try {
      await apiRequest(`/api/sites/${selectedSiteId}/vendor-quotations/${q.id}/select`, { method: 'POST' });
      setNotice(`Selected quotation ${q.quotationNumber} (${q.vendorName}).`);
      await loadAll();
      if (comparePrId && comparePrId === q.materialRequisitionId) await handleCompare();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to select quotation.');
    } finally {
      setBusy(false);
    }
  }

  async function handleCreatePoFromQuote(q: QuotationItem) {
    if (!selectedSiteId) return;
    setBusy(true);
    setError(null);
    try {
      const res = await apiRequest<{ poNumber: string }>(
        `/api/sites/${selectedSiteId}/vendor-quotations/${q.id}/create-po`,
        { method: 'POST' }
      );
      setNotice(`Generated Draft PO ${res.poNumber} from ${q.quotationNumber}.`);
      await loadAll();
      setTab('pos');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to generate PO from quotation.');
    } finally {
      setBusy(false);
    }
  }

  async function handleDeleteQuote(q: QuotationItem) {
    if (!selectedSiteId || !window.confirm(`Delete quotation ${q.quotationNumber}?`)) return;
    setBusy(true);
    setError(null);
    try {
      await apiRequest(`/api/sites/${selectedSiteId}/vendor-quotations/${q.id}`, { method: 'DELETE' });
      setNotice(`Deleted quotation ${q.quotationNumber}.`);
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to delete quotation.');
    } finally {
      setBusy(false);
    }
  }

  async function handleCreatePo(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId) return;
    setBusy(true);
    setError(null);
    try {
      const vendor = vendors.find((v) => v.id === poVendorId);
      const res = await apiRequest<{ poNumber: string }>(`/api/sites/${selectedSiteId}/purchase-orders`, {
        method: 'POST',
        body: JSON.stringify({
          requisitionId: poPrId || null,
          vendorId: poVendorId,
          poNumber: poNumber.trim().toUpperCase(),
          orderDate: poOrderDate,
          expectedDeliveryDate: poDeliveryDate || null,
          supplierName: vendor?.name ?? '',
          supplierPhone: vendor?.phone ?? null,
          supplierGstNumber: vendor?.gstin ?? null,
          gstPercent: Number(poGstPercent || 0),
          notes: poNotes.trim() || null,
          lines: poLines.map((l) => ({
            materialId: l.materialId,
            orderedQuantity: Number(l.orderedQuantity || 0),
            unitRate: Number(l.unitRate || 0)
          }))
        })
      });
      setShowPoModal(false);
      setNotice(`Created Draft PO ${res.poNumber}.`);
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to create PO.');
    } finally {
      setBusy(false);
    }
  }

  async function handlePoAction(po: PoItem, action: 'submit' | 'approve' | 'reject' | 'issue' | 'cancel') {
    if (!selectedSiteId) return;
    let body: string | undefined;
    if (action === 'reject') {
      const reason = window.prompt(`Rejection reason for ${po.poNumber}:`);
      if (reason === null) return;
      body = JSON.stringify({ reason });
    }
    if (action === 'cancel' && !window.confirm(`Cancel PO ${po.poNumber}?`)) return;

    setBusy(true);
    setError(null);
    try {
      await apiRequest(`/api/sites/${selectedSiteId}/purchase-orders/${po.id}/${action}`, {
        method: 'POST',
        body
      });
      setNotice(`Updated PO ${po.poNumber} (${action}).`);
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : `Failed to ${action} PO.`);
    } finally {
      setBusy(false);
    }
  }

  async function handleCreateInvoice(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId) return;
    setBusy(true);
    setError(null);
    try {
      const res = await apiRequest<{ invoiceNumber: string }>(`/api/sites/${selectedSiteId}/vendor-invoices`, {
        method: 'POST',
        body: JSON.stringify({
          vendorId: invVendorId,
          purchaseOrderId: invPoId || null,
          goodsReceiptNoteId: invGrnId || null,
          invoiceNumber: invNumber.trim() || null,
          vendorBillRef: invBillRef.trim() || null,
          invoiceDate: invDate,
          dueDate: invDueDate || null,
          taxableAmount: Number(invTaxable || 0),
          gstAmount: Number(invGst || 0),
          otherChargesAmount: Number(invOther || 0),
          discountAmount: Number(invDiscount || 0),
          tdsPercent: Number(invTdsPct || 0),
          supportingDocumentId: invDocId || null,
          notes: invNotes.trim() || null
        })
      });
      setShowInvModal(false);
      setNotice(`Recorded vendor invoice ${res.invoiceNumber}.`);
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to record vendor invoice.');
    } finally {
      setBusy(false);
    }
  }

  async function handleRecordPayment(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId || !payTarget) return;
    setBusy(true);
    setError(null);
    try {
      const res = await apiRequest<{ voucherNumber: string }>(
        `/api/sites/${selectedSiteId}/vendor-invoices/${payTarget.id}/payments`,
        {
          method: 'POST',
          body: JSON.stringify({
            voucherNumber: payVoucher.trim().toUpperCase(),
            paidDate: payDate,
            amount: Number(payAmount || 0),
            paymentMode: payMode,
            paymentReference: payRef.trim() || null,
            notes: payNotes.trim() || null,
            idempotencyKey: payIdemKey
          })
        }
      );
      setPayTarget(null);
      setNotice(`Recorded vendor payment ${res.voucherNumber}.`);
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to record payment.');
    } finally {
      setBusy(false);
    }
  }

  async function handleCancelInvoice(inv: VendorInvoiceItem) {
    if (!selectedSiteId || !window.confirm(`Cancel vendor invoice ${inv.invoiceNumber}?`)) return;
    setBusy(true);
    setError(null);
    try {
      await apiRequest(`/api/sites/${selectedSiteId}/vendor-invoices/${inv.id}/cancel`, { method: 'POST' });
      setNotice(`Cancelled vendor invoice ${inv.invoiceNumber}.`);
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to cancel invoice.');
    } finally {
      setBusy(false);
    }
  }

  const qSub = round2(qLines.reduce((s, l) => s + round2(Number(l.quantity || 0) * Number(l.unitRate || 0)), 0));
  const qGst = round2(
    qLines.reduce((s, l) => s + round2(round2(Number(l.quantity || 0) * Number(l.unitRate || 0)) * (Number(l.gstPercent || 0) / 100)), 0)
  );
  const qTotal = round2(qSub + qGst + Number(qFreight || 0) - Number(qDiscount || 0));

  const invTotalEst = round2(Number(invTaxable || 0) + Number(invGst || 0) + Number(invOther || 0) - Number(invDiscount || 0));
  const invTdsEst = round2(Number(invTaxable || 0) * (Number(invTdsPct || 0) / 100));
  const invNetEst = round2(invTotalEst - invTdsEst);

  const outstandingSum = invoices
    .filter((i) => i.status !== 'Cancelled')
    .reduce((s, i) => s + i.balanceDue, 0);

  return (
    <>
      <div className="page-header">
        <div>
          <h1>Vendor Procurement</h1>
          <p>{selectedSite?.name} · Quotations, side-by-side comparison, PO approvals, vendor invoices & payments</p>
        </div>
        <div className="btn-group">
          {tab === 'quotations' && canManagePo && (
            <button type="button" className="btn btn-primary" disabled={busy || vendors.length === 0} onClick={openNewQuote}>
              <Plus size={15} /> Add Quotation
            </button>
          )}
          {tab === 'pos' && canManagePo && (
            <button type="button" className="btn btn-primary" disabled={busy || vendors.length === 0} onClick={openNewPo}>
              <Plus size={15} /> New PO
            </button>
          )}
          {tab === 'invoices' && canAddInvoice && (
            <button type="button" className="btn btn-primary" disabled={busy || vendors.length === 0} onClick={openNewInvoice}>
              <Plus size={15} /> Record Invoice
            </button>
          )}
        </div>
      </div>

      {vendors.length === 0 && !loading && (
        <div className="alert" style={{ background: '#F1F5F9', border: '1px solid #CBD5E1', marginBottom: 12 }}>
          No active vendors registered yet. Add vendors under the <strong>Vendors</strong> tab first.
        </div>
      )}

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

      <div className="kpi-grid" style={{ marginBottom: 14 }}>
        <div className="kpi-card">
          <div className="kpi-label">Quotations</div>
          <div className="kpi-value">{quotes.length}</div>
          <div className="kpi-sub">{quotes.filter((q) => q.status === 'Selected').length} selected</div>
        </div>
        <div className="kpi-card">
          <div className="kpi-label">Pending PO Approvals</div>
          <div className="kpi-value">{pos.filter((p) => p.status === 'PendingApproval').length}</div>
          <div className="kpi-sub">{pos.length} total POs on site</div>
        </div>
        <div className="kpi-card">
          <div className="kpi-label">Vendor Balance Due</div>
          <div className="kpi-value">{formatMoney(outstandingSum)}</div>
          <div className="kpi-sub">{invoices.filter((i) => i.status === 'Pending' || i.status === 'PartiallyPaid').length} open invoices</div>
        </div>
      </div>

      <div className="card">
        <div className="btn-group" style={{ marginBottom: 14, flexWrap: 'wrap' }}>
          <button type="button" className={`btn ${tab === 'quotations' ? 'btn-primary' : ''}`} onClick={() => setTab('quotations')}>
            Quotations & Compare ({quotes.length})
          </button>
          <button type="button" className={`btn ${tab === 'pos' ? 'btn-primary' : ''}`} onClick={() => setTab('pos')}>
            Purchase Orders ({pos.length})
          </button>
          <button type="button" className={`btn ${tab === 'invoices' ? 'btn-primary' : ''}`} onClick={() => setTab('invoices')}>
            Vendor Invoices & Payments ({invoices.length})
          </button>
        </div>

        {tab === 'quotations' && (
          <>
            <div style={{ display: 'flex', gap: 8, marginBottom: 14, flexWrap: 'wrap', alignItems: 'center' }}>
              <select className="select" style={{ maxWidth: 320 }} value={comparePrId} onChange={(e) => setComparePrId(e.target.value)}>
                <option value="">Select PR to compare vendor quotes...</option>
                {prs.map((r) => (
                  <option key={r.id} value={r.id}>{r.requisitionNumber} ({r.status})</option>
                ))}
              </select>
              <button type="button" className="btn btn-sm btn-primary" disabled={busy || !comparePrId} onClick={() => void handleCompare()}>
                <Scale size={14} /> Compare Quotations
              </button>
            </div>

            {comparison && (
              <div style={{ marginBottom: 16, padding: 12, border: '1px solid #CBD5E1', borderRadius: 8, background: '#F8FAFC' }}>
                <div className="card-header">
                  <h4>Side-by-Side Comparison</h4>
                  <button type="button" className="btn btn-sm" onClick={() => setComparison(null)}>
                    <X size={13} /> Hide
                  </button>
                </div>
                {comparison.quotations.length === 0 ? (
                  <div className="kpi-sub">No quotations linked to this requisition yet.</div>
                ) : (
                  <>
                    <div className="table-wrap" style={{ marginBottom: 12 }}>
                      <table className="table">
                        <thead>
                          <tr>
                            <th>Rank</th>
                            <th>Quote #</th>
                            <th>Vendor</th>
                            <th className="num">Delivery</th>
                            <th className="num">SubTotal</th>
                            <th className="num">GST</th>
                            <th className="num">Freight / Disc</th>
                            <th className="num">Total</th>
                            <th>Status</th>
                          </tr>
                        </thead>
                        <tbody>
                          {comparison.quotations.map((c) => (
                            <tr key={c.id} style={c.isLowestTotal ? { background: '#ECFDF5' } : undefined}>
                              <td>#{c.rank}</td>
                              <td className="mono">{c.quotationNumber}</td>
                              <td>
                                <strong>{c.vendorName}</strong>{' '}
                                {c.isLowestTotal && <span className="badge badge-success">Lowest</span>}
                              </td>
                              <td className="num">{c.deliveryDays != null ? `${c.deliveryDays}d` : '—'}</td>
                              <td className="num">{formatMoney(c.subTotal)}</td>
                              <td className="num">{formatMoney(c.gstAmount)}</td>
                              <td className="num">{formatMoney(c.freightAmount - c.discountAmount)}</td>
                              <td className="num"><strong>{formatMoney(c.totalAmount)}</strong></td>
                              <td><span className={statusBadgeClass(c.status)}>{c.status}</span></td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </div>

                    <div className="table-wrap">
                      <table className="table">
                        <thead>
                          <tr>
                            <th>Item</th>
                            <th>Unit</th>
                            <th>Vendor Offers (Rate / Total)</th>
                          </tr>
                        </thead>
                        <tbody>
                          {comparison.lineComparison.map((row, i) => (
                            <tr key={i}>
                              <td><strong>{row.itemDescription}</strong></td>
                              <td>{row.unit}</td>
                              <td>
                                <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap' }}>
                                  {row.offers.map((o) => (
                                    <span key={o.quotationId} className={`badge ${o.isLowestRate ? 'badge-success' : 'badge-neutral'}`}>
                                      {o.vendorName}: {formatMoney(o.unitRate)}/{row.unit} ({formatMoney(o.lineTotal)})
                                    </span>
                                  ))}
                                </div>
                              </td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </div>
                  </>
                )}
              </div>
            )}

            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th>Quote #</th>
                    <th>Vendor / PR</th>
                    <th>Date / Delivery</th>
                    <th className="num">Total</th>
                    <th>Status</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {loading ? (
                    <tr><td colSpan={6} className="empty-state">Loading quotations...</td></tr>
                  ) : quotes.length === 0 ? (
                    <tr><td colSpan={6} className="empty-state">No vendor quotations recorded for this site yet.</td></tr>
                  ) : quotes.map((q) => {
                    const pdfUrl = `/api/sites/${selectedSiteId}/exports/vendor-quotations/${q.id}/pdf`;
                    const pdfName = `${q.quotationNumber}.pdf`;
                    const linkedPo = pos.find((p) => p.quotationNumber === q.quotationNumber && p.status !== 'Cancelled');
                    return (
                      <tr key={q.id}>
                        <td className="mono">{q.quotationNumber}</td>
                        <td>
                          <strong>{q.vendorName}</strong>
                          <div className="kpi-sub">{q.requisitionNumber ? `PR: ${q.requisitionNumber}` : 'Direct quote'} · {q.lines.length} line(s)</div>
                        </td>
                        <td>
                          <div>{q.quotationDate}</div>
                          <div className="kpi-sub">{q.deliveryDays != null ? `${q.deliveryDays} days` : '—'}</div>
                        </td>
                        <td className="num"><strong>{formatMoney(q.totalAmount)}</strong></td>
                        <td><span className={statusBadgeClass(q.status)}>{q.status}</span></td>
                        <td>
                          <div className="btn-group" style={{ flexWrap: 'wrap' }}>
                            <button type="button" className="btn btn-sm" title="Print" disabled={busy} onClick={() => void handlePrintPdf(pdfUrl, pdfName)}>
                              <Printer size={13} /> Print
                            </button>
                            <button type="button" className="btn btn-sm" title="Download PDF" disabled={busy} onClick={() => void handleDownloadPdf(pdfUrl, pdfName)}>
                              <Download size={13} /> PDF
                            </button>
                            <button type="button" className="btn btn-sm btn-success" title="Share on WhatsApp" disabled={busy} onClick={() => openQuotationWhatsApp(q)}>
                              <MessageCircle size={13} /> WhatsApp
                            </button>
                            {canManagePo && q.status !== 'Selected' && q.status !== 'Rejected' && (
                              <button type="button" className="btn btn-sm btn-success" disabled={busy} onClick={() => void handleSelectQuote(q)}>
                                <CheckCircle2 size={13} /> Select
                              </button>
                            )}
                            {canManagePo && q.status === 'Selected' && (
                              linkedPo ? (
                                <span className="badge badge-neutral">PO: {linkedPo.poNumber}</span>
                              ) : (
                                <button type="button" className="btn btn-sm btn-primary" disabled={busy} onClick={() => void handleCreatePoFromQuote(q)}>
                                  Generate PO
                                </button>
                              )
                            )}
                            {canManagePo && q.status !== 'Selected' && (
                              <button type="button" className="btn btn-sm btn-danger" title="Delete" disabled={busy} onClick={() => void handleDeleteQuote(q)}>
                                <Trash2 size={13} />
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
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>PO #</th>
                  <th>Vendor / Refs</th>
                  <th>Order Date</th>
                  <th className="num">Total</th>
                  <th>Status</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {loading ? (
                  <tr><td colSpan={6} className="empty-state">Loading purchase orders...</td></tr>
                ) : pos.length === 0 ? (
                  <tr><td colSpan={6} className="empty-state">No purchase orders created for this site yet.</td></tr>
                ) : pos.map((p) => {
                  const pdfUrl = `/api/sites/${selectedSiteId}/exports/purchase-orders/${p.id}/pdf`;
                  const pdfName = `${p.poNumber}.pdf`;
                  return (
                    <tr key={p.id}>
                      <td className="mono">{p.poNumber}</td>
                      <td>
                        <strong>{p.supplierName}</strong>
                        <div className="kpi-sub">
                          {[p.requisitionNumber && `PR: ${p.requisitionNumber}`, p.quotationNumber && `QTN: ${p.quotationNumber}`, `${p.lineCount} line(s)`]
                            .filter(Boolean)
                            .join(' · ')}
                        </div>
                        {p.rejectionReason && <div className="kpi-sub" style={{ color: '#b91c1c' }}>Rejected: {p.rejectionReason}</div>}
                      </td>
                      <td>{p.orderDate}</td>
                      <td className="num"><strong>{formatMoney(p.totalAmount)}</strong></td>
                      <td><span className={statusBadgeClass(p.status)}>{p.status}</span></td>
                      <td>
                        <div className="btn-group" style={{ flexWrap: 'wrap' }}>
                          <button type="button" className="btn btn-sm" disabled={busy} onClick={() => void openPoDetail(p.id)}>
                            <Eye size={13} /> View
                          </button>
                          <button type="button" className="btn btn-sm" title="Print" disabled={busy} onClick={() => void handlePrintPdf(pdfUrl, pdfName)}>
                            <Printer size={13} /> Print
                          </button>
                          <button type="button" className="btn btn-sm" title="Download PDF" disabled={busy} onClick={() => void handleDownloadPdf(pdfUrl, pdfName)}>
                            <Download size={13} /> PDF
                          </button>
                          <button type="button" className="btn btn-sm btn-success" title="Share on WhatsApp" disabled={busy} onClick={() => openPoWhatsApp(p)}>
                            <MessageCircle size={13} /> WhatsApp
                          </button>
                          {canManagePo && (p.status === 'Draft' || p.status === 'Rejected') && (
                            <button type="button" className="btn btn-sm btn-primary" disabled={busy} onClick={() => void handlePoAction(p, 'submit')}>
                              Submit
                            </button>
                          )}
                          {canManagePo && p.status === 'PendingApproval' && (
                            <>
                              <button type="button" className="btn btn-sm btn-success" disabled={busy} onClick={() => void handlePoAction(p, 'approve')}>
                                Approve
                              </button>
                              <button type="button" className="btn btn-sm btn-danger" disabled={busy} onClick={() => void handlePoAction(p, 'reject')}>
                                Reject
                              </button>
                            </>
                          )}
                          {canManagePo && p.status === 'Approved' && (
                            <button type="button" className="btn btn-sm btn-primary" disabled={busy} onClick={() => void handlePoAction(p, 'issue')}>
                              Issue
                            </button>
                          )}
                          {canManagePo &&
                            ['Draft', 'PendingApproval', 'Approved', 'Issued', 'Rejected'].includes(p.status) &&
                            p.grnCount === 0 && (
                              <button type="button" className="btn btn-sm btn-danger" disabled={busy} onClick={() => void handlePoAction(p, 'cancel')}>
                                Cancel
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

        {tab === 'invoices' && (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Invoice #</th>
                  <th>Vendor / Refs</th>
                  <th>Date / Due</th>
                  <th className="num">Net Payable</th>
                  <th className="num">Paid</th>
                  <th className="num">Balance</th>
                  <th>Status</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {loading ? (
                  <tr><td colSpan={8} className="empty-state">Loading vendor invoices...</td></tr>
                ) : invoices.length === 0 ? (
                  <tr><td colSpan={8} className="empty-state">No vendor invoices recorded for this site yet.</td></tr>
                ) : invoices.map((inv) => {
                  const pdfUrl = `/api/sites/${selectedSiteId}/exports/vendor-invoices/${inv.id}/pdf`;
                  const pdfName = `${inv.invoiceNumber}.pdf`;
                  return (
                    <tr key={inv.id}>
                      <td>
                        <div className="mono">{inv.invoiceNumber}</div>
                        {inv.vendorBillRef && <div className="kpi-sub">Ref: {inv.vendorBillRef}</div>}
                      </td>
                      <td>
                        <strong>{inv.vendorName}</strong>
                        <div className="kpi-sub">
                          {[inv.poNumber && `PO: ${inv.poNumber}`, inv.grnNumber && `GRN: ${inv.grnNumber}`].filter(Boolean).join(' · ') || 'Direct bill'}
                        </div>
                      </td>
                      <td>
                        <div>{inv.invoiceDate}</div>
                        <div className="kpi-sub">{inv.dueDate ? `Due ${inv.dueDate}` : '—'}</div>
                      </td>
                      <td className="num">{formatMoney(inv.netPayableAmount)}</td>
                      <td className="num">{formatMoney(inv.paidAmount)}</td>
                      <td className="num"><strong>{formatMoney(inv.balanceDue)}</strong></td>
                      <td><span className={statusBadgeClass(inv.status)}>{inv.status}</span></td>
                      <td>
                        <div className="btn-group" style={{ flexWrap: 'wrap' }}>
                          <button type="button" className="btn btn-sm" onClick={() => setViewInv(inv)}>
                            <Eye size={13} /> View
                          </button>
                          <button type="button" className="btn btn-sm" title="Print" disabled={busy} onClick={() => void handlePrintPdf(pdfUrl, pdfName)}>
                            <Printer size={13} /> Print
                          </button>
                          <button type="button" className="btn btn-sm" title="Download PDF" disabled={busy} onClick={() => void handleDownloadPdf(pdfUrl, pdfName)}>
                            <Download size={13} /> PDF
                          </button>
                          <button type="button" className="btn btn-sm btn-success" title="Share on WhatsApp" disabled={busy} onClick={() => openInvoiceWhatsApp(inv)}>
                            <MessageCircle size={13} /> WhatsApp
                          </button>
                          {canPay && (inv.status === 'Pending' || inv.status === 'PartiallyPaid') && (
                            <button type="button" className="btn btn-sm btn-primary" disabled={busy} onClick={() => openPayModal(inv)}>
                              Pay
                            </button>
                          )}
                          {canPay && inv.paidAmount === 0 && inv.status !== 'Cancelled' && (
                            <button type="button" className="btn btn-sm btn-danger" disabled={busy} onClick={() => void handleCancelInvoice(inv)}>
                              Cancel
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
      </div>

      {/* PO Detail Modal */}
      {viewPo && (
        <div className="modal-backdrop">
          <div className="modal-card" style={{ maxWidth: 800 }}>
            <div className="card-header">
              <div>
                <h3>PO Details — {viewPo.poNumber}</h3>
                <div className="kpi-sub">
                  {viewPo.supplierName}
                  {viewPo.vendorCode ? ` (${viewPo.vendorCode})` : ''}
                  {viewPo.supplierGstNumber ? ` · GSTIN: ${viewPo.supplierGstNumber}` : ''}
                </div>
              </div>
              <button type="button" className="btn btn-sm" onClick={() => setViewPo(null)}><X size={15} /></button>
            </div>
            <div className="kpi-sub" style={{ marginBottom: 10 }}>
              Order Date: {viewPo.orderDate}
              {viewPo.expectedDeliveryDate ? ` · Expected: ${viewPo.expectedDeliveryDate}` : ''}
              {viewPo.requisitionNumber ? ` · PR: ${viewPo.requisitionNumber}` : ''}
              {viewPo.quotationNumber ? ` · QTN: ${viewPo.quotationNumber}` : ''}
              {' · '}Status: <strong>{viewPo.status}</strong>
            </div>
            {viewPo.notes && <div className="kpi-sub" style={{ marginBottom: 10 }}>{viewPo.notes}</div>}
            <div className="table-wrap" style={{ marginBottom: 12 }}>
              <table className="table">
                <thead>
                  <tr><th>Material</th><th className="num">Ordered</th><th className="num">Received</th><th className="num">Rate</th><th className="num">Amount</th></tr>
                </thead>
                <tbody>
                  {viewPo.lines.map((l) => (
                    <tr key={l.id}>
                      <td>{l.materialCode} — {l.materialName} ({l.unit})</td>
                      <td className="num">{l.orderedQuantity}</td>
                      <td className="num">{l.receivedQuantity}</td>
                      <td className="num">{formatMoney(l.unitRate)}</td>
                      <td className="num">{formatMoney(l.lineAmount)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <div className="kpi-sub" style={{ textAlign: 'right', marginBottom: 12 }}>
              SubTotal: {formatMoney(viewPo.subTotalAmount)} · GST ({viewPo.gstPercent}%): {formatMoney(viewPo.gstAmount)} · Total:{' '}
              <strong>{formatMoney(viewPo.totalAmount)}</strong>
            </div>
            <h4>Linked GRNs ({viewPo.grns.length})</h4>
            {viewPo.grns.length === 0 ? (
              <div className="kpi-sub" style={{ marginBottom: 12 }}>No GRNs recorded yet.</div>
            ) : (
              <div className="table-wrap" style={{ marginBottom: 12 }}>
                <table className="table">
                  <thead><tr><th>GRN #</th><th>Date</th><th>Challan</th><th>Vehicle</th></tr></thead>
                  <tbody>
                    {viewPo.grns.map((g) => (
                      <tr key={g.id}>
                        <td className="mono">{g.grnNumber}</td>
                        <td>{g.receivedDate}</td>
                        <td>{g.challanNumber ?? '—'}</td>
                        <td>{g.vehicleNumber ?? '—'}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
            <div className="form-actions">
              <button
                type="button"
                className="btn"
                disabled={busy}
                onClick={() => void handlePrintPdf(`/api/sites/${selectedSiteId}/exports/purchase-orders/${viewPo.id}/pdf`, `${viewPo.poNumber}.pdf`)}
              >
                <Printer size={14} /> Print
              </button>
              <button
                type="button"
                className="btn"
                disabled={busy}
                onClick={() => void handleDownloadPdf(`/api/sites/${selectedSiteId}/exports/purchase-orders/${viewPo.id}/pdf`, `${viewPo.poNumber}.pdf`)}
              >
                <Download size={14} /> PDF
              </button>
              <button
                type="button"
                className="btn btn-success"
                disabled={busy}
                onClick={() => openPoWhatsApp({ ...viewPo, lineCount: viewPo.lines.length })}
              >
                <MessageCircle size={14} /> WhatsApp
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Vendor Invoice Detail Modal */}
      {viewInv && (
        <div className="modal-backdrop">
          <div className="modal-card" style={{ maxWidth: 720 }}>
            <div className="card-header">
              <div>
                <h3>Invoice Details — {viewInv.invoiceNumber}</h3>
                <div className="kpi-sub">
                  {viewInv.vendorName} ({viewInv.vendorCode})
                  {viewInv.vendorBillRef ? ` · Bill Ref: ${viewInv.vendorBillRef}` : ''}
                </div>
              </div>
              <button type="button" className="btn btn-sm" onClick={() => setViewInv(null)}><X size={15} /></button>
            </div>
            <div className="kpi-sub" style={{ marginBottom: 10 }}>
              Date: {viewInv.invoiceDate}
              {viewInv.dueDate ? ` · Due: ${viewInv.dueDate}` : ''}
              {viewInv.poNumber ? ` · PO: ${viewInv.poNumber}` : ''}
              {viewInv.grnNumber ? ` · GRN: ${viewInv.grnNumber}` : ''}
              {' · '}Status: <strong>{viewInv.status}</strong>
            </div>
            <div className="kpi-sub" style={{ marginBottom: 12 }}>
              Taxable: {formatMoney(viewInv.taxableAmount)} · GST: {formatMoney(viewInv.gstAmount)} · Other: {formatMoney(viewInv.otherChargesAmount)} · Disc: {formatMoney(viewInv.discountAmount)} · TDS ({viewInv.tdsPercent}%): {formatMoney(viewInv.tdsAmount)}
              <br />
              Net Payable: <strong>{formatMoney(viewInv.netPayableAmount)}</strong> · Paid: <strong>{formatMoney(viewInv.paidAmount)}</strong> · Balance: <strong>{formatMoney(viewInv.balanceDue)}</strong>
            </div>
            <h4>Payment History ({viewInv.payments.length})</h4>
            {viewInv.payments.length === 0 ? (
              <div className="kpi-sub" style={{ marginBottom: 12 }}>No payments recorded yet.</div>
            ) : (
              <div className="table-wrap" style={{ marginBottom: 12 }}>
                <table className="table">
                  <thead><tr><th>Voucher #</th><th>Date</th><th>Mode</th><th>Ref</th><th className="num">Amount</th></tr></thead>
                  <tbody>
                    {viewInv.payments.map((p) => (
                      <tr key={p.id}>
                        <td className="mono">{p.voucherNumber}</td>
                        <td>{p.paidDate}</td>
                        <td>{p.paymentMode}</td>
                        <td>{p.paymentReference ?? '—'}</td>
                        <td className="num">{formatMoney(p.amount)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
            <div className="form-actions">
              <button
                type="button"
                className="btn"
                disabled={busy}
                onClick={() => void handlePrintPdf(`/api/sites/${selectedSiteId}/exports/vendor-invoices/${viewInv.id}/pdf`, `${viewInv.invoiceNumber}.pdf`)}
              >
                <Printer size={14} /> Print
              </button>
              <button
                type="button"
                className="btn"
                disabled={busy}
                onClick={() => void handleDownloadPdf(`/api/sites/${selectedSiteId}/exports/vendor-invoices/${viewInv.id}/pdf`, `${viewInv.invoiceNumber}.pdf`)}
              >
                <Download size={14} /> PDF
              </button>
              <button
                type="button"
                className="btn btn-success"
                disabled={busy}
                onClick={() => openInvoiceWhatsApp(viewInv)}
              >
                <MessageCircle size={14} /> WhatsApp
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Add Quotation Modal */}
      {showQuoteModal && (
        <div className="modal-backdrop">
          <div className="modal-card" style={{ maxWidth: 880 }}>
            <div className="card-header">
              <h3>Add Vendor Quotation</h3>
              <button type="button" className="btn btn-sm" onClick={() => setShowQuoteModal(false)} disabled={busy}><X size={15} /></button>
            </div>
            <form onSubmit={handleSaveQuote}>
              <div className="form-grid">
                <div className="field">
                  <label>Vendor *</label>
                  <select className="select" value={qVendorId} onChange={(e) => setQVendorId(e.target.value)} required>
                    {vendors.map((v) => <option key={v.id} value={v.id}>{v.vendorCode} — {v.name}</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>Purchase Requisition (optional)</label>
                  <select className="select" value={qPrId} onChange={(e) => setQPrId(e.target.value)}>
                    <option value="">None (direct quote)</option>
                    {prs.map((r) => <option key={r.id} value={r.id}>{r.requisitionNumber} ({r.status})</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>Quotation # (blank = auto)</label>
                  <input className="input" value={qNumber} onChange={(e) => setQNumber(e.target.value)} placeholder="Auto QTN-YYYY-NNN" />
                </div>
                <div className="field">
                  <label>Quotation Date *</label>
                  <input type="date" className="input" value={qDate} onChange={(e) => setQDate(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Valid Until</label>
                  <input type="date" className="input" value={qValidUntil} onChange={(e) => setQValidUntil(e.target.value)} />
                </div>
                <div className="field">
                  <label>Delivery Days</label>
                  <input type="number" min="0" max="365" className="input" value={qDeliveryDays} onChange={(e) => setQDeliveryDays(e.target.value)} />
                </div>
                <div className="field">
                  <label>Freight</label>
                  <input type="number" step="0.01" min="0" className="input" value={qFreight} onChange={(e) => setQFreight(e.target.value)} />
                </div>
                <div className="field">
                  <label>Discount</label>
                  <input type="number" step="0.01" min="0" className="input" value={qDiscount} onChange={(e) => setQDiscount(e.target.value)} />
                </div>
                <div className="field">
                  <label>Supporting Doc</label>
                  <select className="select" value={qDocId} onChange={(e) => setQDocId(e.target.value)}>
                    <option value="">None</option>
                    {docs.map((d) => <option key={d.id} value={d.id}>{d.fileName}</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>Payment Terms</label>
                  <input className="input" value={qPaymentTerms} onChange={(e) => setQPaymentTerms(e.target.value)} placeholder="e.g. Net 30" />
                </div>
              </div>

              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', margin: '10px 0 6px' }}>
                <h4>Line Items</h4>
                <button
                  type="button"
                  className="btn btn-sm"
                  onClick={() => setQLines((prev) => [...prev, { materialId: '', itemDescription: '', unit: 'Nos', quantity: '1', unitRate: '0', gstPercent: '18' }])}
                >
                  <Plus size={13} /> Add Line
                </button>
              </div>
              {qLines.map((line, idx) => (
                <div key={idx} className="form-grid" style={{ border: '1px solid #E2E8F0', borderRadius: 6, padding: 8, marginBottom: 8 }}>
                  <div className="field">
                    <label>Material (required to generate PO)</label>
                    <select
                      className="select"
                      value={line.materialId}
                      onChange={(e) => {
                        const mat = materials.find((m) => m.id === e.target.value);
                        setQLines((prev) => prev.map((l, i) => i === idx ? {
                          ...l,
                          materialId: e.target.value,
                          itemDescription: mat ? mat.name : l.itemDescription,
                          unit: mat ? mat.unit : l.unit,
                          unitRate: mat && Number(l.unitRate) === 0 ? String(mat.standardRate) : l.unitRate
                        } : l));
                      }}
                    >
                      <option value="">Custom item</option>
                      {materials.map((m) => <option key={m.id} value={m.id}>{m.materialCode} — {m.name}</option>)}
                    </select>
                  </div>
                  <div className="field">
                    <label>Description *</label>
                    <input className="input" value={line.itemDescription} onChange={(e) => setQLines((prev) => prev.map((l, i) => i === idx ? { ...l, itemDescription: e.target.value } : l))} required />
                  </div>
                  <div className="field">
                    <label>Unit *</label>
                    <input className="input" value={line.unit} onChange={(e) => setQLines((prev) => prev.map((l, i) => i === idx ? { ...l, unit: e.target.value } : l))} required />
                  </div>
                  <div className="field">
                    <label>Qty *</label>
                    <input type="number" step="0.001" min="0.001" className="input" value={line.quantity} onChange={(e) => setQLines((prev) => prev.map((l, i) => i === idx ? { ...l, quantity: e.target.value } : l))} required />
                  </div>
                  <div className="field">
                    <label>Unit Rate *</label>
                    <input type="number" step="0.01" min="0" className="input" value={line.unitRate} onChange={(e) => setQLines((prev) => prev.map((l, i) => i === idx ? { ...l, unitRate: e.target.value } : l))} required />
                  </div>
                  <div className="field">
                    <label>GST %</label>
                    <div style={{ display: 'flex', gap: 6 }}>
                      <input type="number" step="0.01" min="0" max="28" className="input" value={line.gstPercent} onChange={(e) => setQLines((prev) => prev.map((l, i) => i === idx ? { ...l, gstPercent: e.target.value } : l))} />
                      {qLines.length > 1 && (
                        <button type="button" className="btn btn-sm btn-danger" onClick={() => setQLines((prev) => prev.filter((_, i) => i !== idx))}>
                          <Trash2 size={13} />
                        </button>
                      )}
                    </div>
                  </div>
                </div>
              ))}
              <div className="field">
                <label>Notes</label>
                <textarea className="textarea" value={qNotes} onChange={(e) => setQNotes(e.target.value)} />
              </div>
              <div className="kpi-sub" style={{ marginBottom: 10 }}>
                Preview: SubTotal {formatMoney(qSub)} · GST {formatMoney(qGst)} · Total <strong>{formatMoney(qTotal)}</strong>
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setShowQuoteModal(false)} disabled={busy}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>Save Quotation</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* New PO Modal */}
      {showPoModal && (
        <div className="modal-backdrop">
          <div className="modal-card" style={{ maxWidth: 820 }}>
            <div className="card-header">
              <h3>Create Draft Purchase Order</h3>
              <button type="button" className="btn btn-sm" onClick={() => setShowPoModal(false)} disabled={busy}><X size={15} /></button>
            </div>
            <form onSubmit={handleCreatePo}>
              <div className="form-grid">
                <div className="field">
                  <label>Vendor *</label>
                  <select className="select" value={poVendorId} onChange={(e) => setPoVendorId(e.target.value)} required>
                    {vendors.map((v) => <option key={v.id} value={v.id}>{v.vendorCode} — {v.name}</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>PO # *</label>
                  <input className="input" value={poNumber} onChange={(e) => setPoNumber(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Approved PR (optional)</label>
                  <select className="select" value={poPrId} onChange={(e) => setPoPrId(e.target.value)}>
                    <option value="">None (direct PO)</option>
                    {prs.filter((r) => r.status === 'Approved').map((r) => (
                      <option key={r.id} value={r.id}>{r.requisitionNumber}</option>
                    ))}
                  </select>
                </div>
                <div className="field">
                  <label>Order Date *</label>
                  <input type="date" className="input" value={poOrderDate} onChange={(e) => setPoOrderDate(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Expected Delivery</label>
                  <input type="date" className="input" value={poDeliveryDate} onChange={(e) => setPoDeliveryDate(e.target.value)} />
                </div>
                <div className="field">
                  <label>GST % *</label>
                  <input type="number" step="0.01" min="0" max="28" className="input" value={poGstPercent} onChange={(e) => setPoGstPercent(e.target.value)} required />
                </div>
              </div>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', margin: '10px 0 6px' }}>
                <h4>Materials</h4>
                <button type="button" className="btn btn-sm" onClick={() => setPoLines((prev) => [...prev, { materialId: materials[0]?.id ?? '', orderedQuantity: '1', unitRate: String(materials[0]?.standardRate ?? 0) }])}>
                  <Plus size={13} /> Add Line
                </button>
              </div>
              {poLines.map((line, idx) => (
                <div key={idx} className="form-grid" style={{ border: '1px solid #E2E8F0', borderRadius: 6, padding: 8, marginBottom: 8 }}>
                  <div className="field">
                    <label>Material *</label>
                    <select className="select" value={line.materialId} onChange={(e) => setPoLines((prev) => prev.map((l, i) => i === idx ? { ...l, materialId: e.target.value } : l))} required>
                      <option value="">Select material...</option>
                      {materials.map((m) => <option key={m.id} value={m.id}>{m.materialCode} — {m.name} ({m.unit})</option>)}
                    </select>
                  </div>
                  <div className="field">
                    <label>Qty *</label>
                    <input type="number" step="0.001" min="0.001" className="input" value={line.orderedQuantity} onChange={(e) => setPoLines((prev) => prev.map((l, i) => i === idx ? { ...l, orderedQuantity: e.target.value } : l))} required />
                  </div>
                  <div className="field">
                    <label>Unit Rate *</label>
                    <div style={{ display: 'flex', gap: 6 }}>
                      <input type="number" step="0.01" min="0" className="input" value={line.unitRate} onChange={(e) => setPoLines((prev) => prev.map((l, i) => i === idx ? { ...l, unitRate: e.target.value } : l))} required />
                      {poLines.length > 1 && (
                        <button type="button" className="btn btn-sm btn-danger" onClick={() => setPoLines((prev) => prev.filter((_, i) => i !== idx))}>
                          <Trash2 size={13} />
                        </button>
                      )}
                    </div>
                  </div>
                </div>
              ))}
              <div className="field">
                <label>Notes</label>
                <textarea className="textarea" value={poNotes} onChange={(e) => setPoNotes(e.target.value)} />
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setShowPoModal(false)} disabled={busy}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>Create Draft PO</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Record Vendor Invoice Modal */}
      {showInvModal && (
        <div className="modal-backdrop">
          <div className="modal-card" style={{ maxWidth: 800 }}>
            <div className="card-header">
              <h3>Record Vendor Invoice</h3>
              <button type="button" className="btn btn-sm" onClick={() => setShowInvModal(false)} disabled={busy}><X size={15} /></button>
            </div>
            <form onSubmit={handleCreateInvoice}>
              <div className="form-grid">
                <div className="field">
                  <label>Vendor *</label>
                  <select className="select" value={invVendorId} onChange={(e) => setInvVendorId(e.target.value)} required>
                    {vendors.map((v) => <option key={v.id} value={v.id}>{v.vendorCode} — {v.name}</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>PO (optional)</label>
                  <select className="select" value={invPoId} onChange={(e) => setInvPoId(e.target.value)}>
                    <option value="">None</option>
                    {pos.filter((p) => !p.vendorId || p.vendorId === invVendorId).map((p) => (
                      <option key={p.id} value={p.id}>{p.poNumber} ({formatMoney(p.totalAmount)})</option>
                    ))}
                  </select>
                </div>
                <div className="field">
                  <label>GRN (optional)</label>
                  <select className="select" value={invGrnId} onChange={(e) => setInvGrnId(e.target.value)}>
                    <option value="">None</option>
                    {grns.filter((g) => !invPoId || g.purchaseOrderId === invPoId).map((g) => (
                      <option key={g.id} value={g.id}>{g.grnNumber} — {g.supplierName}</option>
                    ))}
                  </select>
                </div>
                <div className="field">
                  <label>Internal Invoice # (blank = auto)</label>
                  <input className="input" value={invNumber} onChange={(e) => setInvNumber(e.target.value)} placeholder="Auto VINV-YYYY-NNN" />
                </div>
                <div className="field">
                  <label>Vendor Bill Ref</label>
                  <input className="input" value={invBillRef} onChange={(e) => setInvBillRef(e.target.value)} />
                </div>
                <div className="field">
                  <label>Invoice Date *</label>
                  <input type="date" className="input" value={invDate} onChange={(e) => setInvDate(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Due Date</label>
                  <input type="date" className="input" value={invDueDate} onChange={(e) => setInvDueDate(e.target.value)} />
                </div>
                <div className="field">
                  <label>Taxable Amount *</label>
                  <input type="number" step="0.01" min="0.01" className="input" value={invTaxable} onChange={(e) => setInvTaxable(e.target.value)} required />
                </div>
                <div className="field">
                  <label>GST Amount</label>
                  <input type="number" step="0.01" min="0" className="input" value={invGst} onChange={(e) => setInvGst(e.target.value)} />
                </div>
                <div className="field">
                  <label>Other Charges</label>
                  <input type="number" step="0.01" min="0" className="input" value={invOther} onChange={(e) => setInvOther(e.target.value)} />
                </div>
                <div className="field">
                  <label>Discount</label>
                  <input type="number" step="0.01" min="0" className="input" value={invDiscount} onChange={(e) => setInvDiscount(e.target.value)} />
                </div>
                <div className="field">
                  <label>TDS %</label>
                  <input type="number" step="0.01" min="0" max="20" className="input" value={invTdsPct} onChange={(e) => setInvTdsPct(e.target.value)} />
                </div>
                <div className="field">
                  <label>Supporting Doc</label>
                  <select className="select" value={invDocId} onChange={(e) => setInvDocId(e.target.value)}>
                    <option value="">None</option>
                    {docs.map((d) => <option key={d.id} value={d.id}>{d.fileName}</option>)}
                  </select>
                </div>
              </div>
              <div className="field">
                <label>Notes</label>
                <textarea className="textarea" value={invNotes} onChange={(e) => setInvNotes(e.target.value)} />
              </div>
              <div className="kpi-sub" style={{ marginBottom: 10 }}>
                Total {formatMoney(invTotalEst)} · TDS {formatMoney(invTdsEst)} · Net Payable <strong>{formatMoney(invNetEst)}</strong>
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setShowInvModal(false)} disabled={busy}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>Record Invoice</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Pay Vendor Invoice Modal */}
      {payTarget && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>Pay Vendor Invoice — {payTarget.invoiceNumber}</h3>
              <button type="button" className="btn btn-sm" onClick={() => setPayTarget(null)} disabled={busy}><X size={15} /></button>
            </div>
            <form onSubmit={handleRecordPayment}>
              <div className="kpi-sub" style={{ marginBottom: 10 }}>
                {payTarget.vendorName} · Balance Due: <strong>{formatMoney(payTarget.balanceDue)}</strong>
              </div>
              <div className="form-grid">
                <div className="field">
                  <label>Voucher # *</label>
                  <input className="input" value={payVoucher} onChange={(e) => setPayVoucher(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Paid Date *</label>
                  <input type="date" className="input" value={payDate} onChange={(e) => setPayDate(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Amount *</label>
                  <input type="number" step="0.01" min="0.01" max={payTarget.balanceDue} className="input" value={payAmount} onChange={(e) => setPayAmount(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Payment Mode</label>
                  <select className="select" value={payMode} onChange={(e) => setPayMode(Number(e.target.value))}>
                    {PAYMENT_MODES.map((m) => <option key={m.value} value={m.value}>{m.label}</option>)}
                  </select>
                </div>
              </div>
              <div className="field">
                <label>Reference / UTR / Cheque #</label>
                <input className="input" value={payRef} onChange={(e) => setPayRef(e.target.value)} />
              </div>
              <div className="field">
                <label>Notes</label>
                <textarea className="textarea" value={payNotes} onChange={(e) => setPayNotes(e.target.value)} />
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setPayTarget(null)} disabled={busy}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>Record Payment</button>
              </div>
            </form>
          </div>
        </div>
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
    </>
  );
}