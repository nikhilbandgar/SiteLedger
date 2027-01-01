export type UserRole =
  | 'Owner'
  | 'ProjectManager'
  | 'SiteEngineer'
  | 'Accountant'
  | 'Storekeeper'
  | 'ClientViewer'
  | 'Storekeeper'
  | 'ClientViewer'
  | 'SuperAdmin'
  | 'PurchaseManager'
  | 'HrAdmin';

export interface CompanySummary {
  id: string;
  companyCode: string;
  name: string;
}

export interface UserSummary {
  id: string;
  fullName: string;
  employeeCode: string;
  email: string | null;
  mobile: string | null;
  role: UserRole;
}

export interface AuthSession {
  company: CompanySummary;
  user: UserSummary;
  accessToken: string;
  accessTokenExpiresAtUtc: string;
  refreshToken: string;
}

export interface SiteItem {
  id: string;
  siteCode: string;
  name: string;
  clientName: string | null;
  location: string | null;
  status: string;
  approvedBudget: number;
  startDate: string | null;
  targetEndDate: string | null;
  boqItemCount: number;
  documentCount: number;
  clientContactPhone?: string | null;
}

export interface BoqResponse {
  siteId: string;
  totalPlannedAmount: number;
  items: {
    id: string;
    itemCode: string;
    costHead: string;
    description: string;
    unit: string;
    quantity: number;
    unitRate: number;
    plannedAmount: number;
  }[];
}

export interface SiteDocumentItem {
  id: string;
  fileName: string;
  category: string;
  sizeBytes: number;
  drawingCode: string | null;
  revisionNumber: number | null;
  revisionStatus: string | null;
  notes: string | null;
  uploadedAtUtc: string | null;
}

export interface ContractorItem {
  id: string;
  contractorCode: string;
  name: string;
  tradeSpecialty: string;
  contactPerson: string | null;
  phone: string | null;
  isActive: boolean;
  workOrderCount: number;
}

export interface WorkOrderItem {
  id: string;
  workOrderNumber: string;
  contractorId: string;
  contractorName: string;
  scopeSummary: string;
  status: string;
  retentionPercent: number;
  startDate: string | null;
  targetEndDate: string | null;
  lineCount: number;
  totalContractValue: number;
}

export interface DprItem {
  id: string;
  reportDate: string;
  weather: string;
  zoneOrFloor: string | null;
  workSummary: string;
  progressPercentDelta: number | null;
  status: string;
  attachmentCount: number;
  createdByUserId: string;
  submittedAtUtc: string | null;
  verifiedAtUtc: string | null;
}

export interface MusterResponse {
  siteId: string;
  totalManDays: number;
  totalBaseWageAmount: number;
  totalOvertimeHours: number;
  byTrade: { trade: string; manDays: number; baseWageAmount: number; overtimeHours: number }[];
  byContractor: {
    contractorId: string;
    contractorName: string;
    manDays: number;
    baseWageAmount: number;
    overtimeHours: number;
  }[];
  entries: {
    id: string;
    workDate: string;
    contractorId: string;
    contractorName: string;
    trade: string;
    skillLevel: string;
    workerCount: number;
    dailyWageRate: number;
    baseWageAmount: number;
    overtimeHours: number;
    remarks: string | null;
  }[];
}

export interface SnagItem {
  id: string;
  snagNumber: string;
  title: string;
  description: string;
  zoneOrFloor: string | null;
  severity: string;
  status: string;
  assignedContractorId: string | null;
  assignedContractorName: string | null;
  targetDate: string | null;
  resolutionNotes: string | null;
  createdAtUtc: string;
}

export interface FinanceSummary {
  site: { id: string; siteCode: string; name: string; approvedBudget: number };
  currency: string;
  budgetVsActual: {
    approvedBudget: number;
    earnedContractorCost: number;
    siteExpenses: number;
    totalAccruedCost: number;
    remainingBudget: number;
    utilizationPercent: number;
  };
  cashflow: {
    clientBilled: number;
    clientReceived: number;
    clientReceivable: number;
    cashOutflow: number;
    netCashflow: number;
  };
  contractorTotals: {
    unrecoveredAdvances: number;
    netPayableDue: number;
    retentionHeldBalance: number;
    tdsWithheld: number;
  };
  pendingApprovals: { raBills: number; expenses: number };
  byCostHead: { costHead: string; amount: number }[];
}

export interface RaBillItem {
  id: string;
  billNumber: string;
  billDate: string;
  contractorId: string;
  contractorName: string;
  workOrderId: string;
  workOrderNumber: string;
  grossWorkAmount: number;
  retentionAmount: number;
  advanceRecoveryAmount: number;
  otherDeductionsAmount: number;
  gstAmount: number;
  tdsAmount: number;
  netPayableAmount: number;
  paidAmount: number;
  balanceDue: number;
  status: string;
  createdByUserId: string;
  verifiedByUserId: string | null;
  approvedByUserId: string | null;
}

export interface SiteExpenseItem {
  id: string;
  expenseNumber: string;
  expenseDate: string;
  costHead: string;
  vendorName: string | null;
  description: string;
  amount: number;
  paymentMode: string;
  paymentReference: string | null;
  status: string;
  createdByUserId: string;
  approvedByUserId: string | null;
  rejectionOrReversalReason: string | null;
}

export interface ClientInvoiceItem {
  id: string;
  invoiceNumber: string;
  invoiceDate: string;
  dueDate: string | null;
  milestoneTitle: string;
  baseAmount: number;
  gstPercent: number;
  gstAmount: number;
  totalAmount: number;
  receivedAmount: number;
  outstandingAmount: number;
  status: string;
}

export interface LedgerEntryItem {
  id: string;
  entryDate: string;
  entryType: string;
  amount: number;
  costHead: string | null;
  contractorName: string | null;
  referenceType: string;
  referenceNumber: string;
  description: string;
  createdAtUtc: string;
}

export interface MaterialItem {
  id: string;
  materialCode: string;
  name: string;
  category: string;
  unit: string;
  reorderLevel: number;
  standardRate: number;
  hsnCode: string | null;
  isActive: boolean;
}

export interface StockResponse {
  siteId: string;
  totalStockValue: number;
  lowStockCount: number;
  items: {
    materialId: string;
    materialCode: string;
    materialName: string;
    category: string;
    unit: string;
    quantityOnHand: number;
    effectiveReorderLevel: number;
    averageUnitCost: number;
    stockValue: number;
    isLowStock: boolean;
    updatedAtUtc: string;
  }[];
}

export interface StockAlertItem {
  materialId: string;
  materialCode: string;
  materialName: string;
  unit: string;
  quantityOnHand: number;
  reorderLevel: number;
  shortfall: number;
  onOrderQuantity: number;
}

// Replace RequisitionItem with:
export interface RequisitionItem {
  id: string;
  requisitionNumber: string;
  requestDate: string;
  requiredByDate: string | null;
  purpose: string | null;
  status: string;
  lineCount: number;
  requestedByUserId: string;
  approvedByUserId: string | null;
  rejectionReason: string | null;
}

// Replace PurchaseOrderSummary with:
export interface PurchaseOrderSummary {
  id: string;
  poNumber: string;
  orderDate: string;
  expectedDeliveryDate: string | null;
  supplierName: string;
  subTotalAmount: number;
  gstPercent: number;
  gstAmount: number;
  totalAmount: number;
  status: string;
  lineCount: number;
  grnCount: number;
}

export interface PurchaseOrderDetail {
  id: string;
  poNumber: string;
  supplierName: string;
  status: string;
  lines: {
    id: string;
    materialId: string;
    materialCode: string;
    materialName: string;
    unit: string;
    orderedQuantity: number;
    receivedQuantity: number;
    pendingQuantity: number;
    unitRate: number;
  }[];
}

export interface StockLedgerItem {
  id: string;
  movementDate: string;
  materialCode: string;
  materialName: string;
  unit: string;
  movementType: string;
  quantityDelta: number;
  balanceAfter: number;
  unitCost: number;
  referenceType: string;
  referenceNumber: string;
  remarks: string | null;
}

export interface StockTransferItem {
  id: string;
  transferNumber: string;
  transferDate: string;
  fromSiteId: string;
  fromSiteCode: string;
  toSiteId: string;
  toSiteCode: string;
  materialId: string;
  materialCode: string;
  materialName: string;
  unit: string;
  quantity: number;
  unitCost: number;
  vehicleNumber: string | null;
  status: string;
  receivedAtUtc: string | null;
}

export interface AuditTrailItem {
  occurredAtUtc: string;
  module: string;
  referenceNumber: string;
  action: string;
  actor: string;
  detail: string;
}

export interface AuditVerifyResponse {
  siteId: string;
  verifiedAtUtc: string;
  isValid: boolean;
  scopes: {
    scope: string;
    isValid: boolean;
    checkpointCount: number;
    sealedEntryCount: number;
    currentEntryCount: number;
    currentHeadHash: string;
    failedCheckpointId: string | null;
    failureReason: string | null;
  }[];
}

export const WEATHER_OPTIONS = [
  { value: 1, label: 'Clear' },
  { value: 2, label: 'Cloudy' },
  { value: 3, label: 'Light Rain' },
  { value: 4, label: 'Heavy Rain' },
  { value: 5, label: 'Extreme Heat' }
] as const;

export const LABOUR_TRADES = [
  { value: 1, label: 'Mason' },
  { value: 2, label: 'Helper' },
  { value: 3, label: 'Bar Bender' },
  { value: 4, label: 'Carpenter' },
  { value: 5, label: 'Electrician' },
  { value: 6, label: 'Plumber' },
  { value: 7, label: 'Painter' },
  { value: 8, label: 'Welder' },
  { value: 9, label: 'Operator' },
  { value: 10, label: 'Supervisor' },
  { value: 99, label: 'Other' }
] as const;

export const SKILL_LEVELS = [
  { value: 1, label: 'Unskilled' },
  { value: 2, label: 'Semi-Skilled' },
  { value: 3, label: 'Skilled' }
] as const;

export const SNAG_SEVERITIES = [
  { value: 1, label: 'Low' },
  { value: 2, label: 'Medium' },
  { value: 3, label: 'High' },
  { value: 4, label: 'Critical' }
] as const;

export const PAYMENT_MODES = [
  { value: 1, label: 'Bank Transfer' },
  { value: 2, label: 'UPI' },
  { value: 3, label: 'Cheque' },
  { value: 4, label: 'Cash' }
] as const;
// Add ArchivedSiteItem right after SiteItem:
export interface ArchivedSiteItem {
  id: string;
  siteCode: string;
  name: string;
  deletedAtUtc: string | null;
}

// Replace ContractorItem with:
export interface ContractorItem {
  id: string;
  contractorCode: string;
  name: string;
  tradeSpecialty: string;
  contactPerson: string | null;
  phone: string | null;
  taxRegistrationNumber: string | null;
  panNumber: string | null;
  address: string | null;
  isActive: boolean;
  workOrderCount: number;
}

// Append at the bottom of src/types.ts:
export const SITE_STATUSES = [
  { value: 0, label: 'Planning' },
  { value: 1, label: 'Active' },
  { value: 2, label: 'On Hold' },
  { value: 3, label: 'Completed' }
] as const;

export const SITE_STATUS_VALUES: Record<string, number> = {
  Planning: 0,
  Active: 1,
  OnHold: 2,
  Completed: 3
};

export const WORK_ORDER_STATUS_VALUES = {
  Draft: 0,
  Active: 1,
  Completed: 2,
  Terminated: 3
} as const;

export const DOCUMENT_CATEGORIES = [
  { value: 1, label: 'Drawing', isDrawing: true },
  { value: 2, label: 'Work Order', isDrawing: false },
  { value: 3, label: 'Challan', isDrawing: false },
  { value: 4, label: 'Invoice', isDrawing: false },
  { value: 5, label: 'Permit', isDrawing: false },
  { value: 6, label: 'Site Photo', isDrawing: false },
  { value: 99, label: 'Other', isDrawing: false }
] as const;

// Append at the bottom of src/types.ts:
export interface RequisitionDetail extends RequisitionItem {
  submittedAtUtc: string | null;
  approvedAtUtc: string | null;
  lines: {
    id: string;
    materialId: string;
    materialCode: string;
    materialName: string;
    unit: string;
    requestedQuantity: number;
    notes: string | null;
  }[];
}

export interface GrnItem {
  id: string;
  grnNumber: string;
  receivedDate: string;
  purchaseOrderId: string | null;
  poNumber: string | null;
  supplierName: string;
  challanNumber: string | null;
  vehicleNumber: string | null;
  challanDocumentId: string | null;
  lines: {
    materialId: string;
    materialCode: string;
    materialName: string;
    unit: string;
    receivedQuantity: number;
    unitRate: number;
    batchOrLot: string | null;
  }[];
}

// export const PAYMENT_MODES = [
//   { value: 1, label: 'Bank Transfer' },
//   { value: 2, label: 'UPI' },
//   { value: 3, label: 'Cheque' },
//   { value: 4, label: 'Cash' }
// ] as const;


export interface ContractorAdvanceItem {
  id: string;
  voucherNumber: string;
  paidDate: string;
  contractorId: string;
  contractorName: string;
  contractorPhone?: string | null;
  workOrderId: string | null;
  workOrderNumber: string | null;
  amount: number;
  paymentMode: string;
  paymentReference: string | null;
  notes: string | null;
}

export const USER_ROLES = [
  { value: 1, key: 'Owner', label: 'Owner', scopeNote: 'All sites · Full control & audit sealing' },
  { value: 2, key: 'ProjectManager', label: 'Project Manager', scopeNote: 'Assigned sites · Verify DPR, approve PR, manage WOs' },
  { value: 3, key: 'SiteEngineer', label: 'Site Engineer (Site Manager)', scopeNote: 'Assigned sites · DPR, muster, snags, PR, GRN' },
  { value: 4, key: 'Accountant', label: 'Accountant', scopeNote: 'All sites · Approve/pay RA bills, advances, invoices' },
  { value: 5, key: 'Storekeeper', label: 'Storekeeper', scopeNote: 'Assigned sites · PR, GRN, consumption, transfers' },
  { value: 6, key: 'ClientViewer', label: 'Client Viewer', scopeNote: 'Assigned sites · Read-only progress & drawings' }
] as const;

export interface SiteAssignedUser {
  userId: string;
  fullName: string;
  employeeCode: string;
  role: string;
}

export interface SiteDetailItem {
  id: string;
  siteCode: string;
  name: string;
  clientName: string | null;
  location: string | null;
  status: string;
  approvedBudget: number;
  startDate: string | null;
  targetEndDate: string | null;
  assignedUsers: SiteAssignedUser[];
}

export interface UserAccountItem {
  id: string;
  employeeCode: string;
  fullName: string;
  email: string | null;
  mobile: string | null;
  role: string;
  isActive: boolean;
  createdAtUtc?: string | null;
}

export interface CompanySettings {
  displayName: string;
  taxRegistrationNumber: string | null;
  address: string | null;
  contactPhone: string | null;
  currencyCode: string;
  defaultRetentionPercent: number;
  defaultTdsPercent: number;
  updatedAtUtc?: string | null;
}
