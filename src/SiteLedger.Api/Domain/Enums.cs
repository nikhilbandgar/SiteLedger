namespace SiteLedger.Api.Domain;

public enum UserRole
{
    Owner = 1,
    ProjectManager = 2,
    SiteEngineer = 3,
    Accountant = 4,
    Storekeeper = 5, // Displayed as Store Manager in UI
    ClientViewer = 6,
    SuperAdmin = 7,
    PurchaseManager = 8,
    HrAdmin = 9
}

public enum SiteStatus
{
    Planning = 0,
    Active = 1,
    OnHold = 2,
    Completed = 3
}

public enum DocumentCategory
{
    Drawing = 1,
    WorkOrder = 2,
    Challan = 3,
    Invoice = 4,
    Permit = 5,
    SitePhoto = 6,
    Other = 99
}

public enum DocumentUploadStatus
{
    PendingUpload = 0,
    Uploaded = 1
}

public enum DrawingRevisionStatus
{
    Current = 1,
    Superseded = 2
}
public enum WorkOrderStatus
{
    Draft = 0,
    Active = 1,
    Completed = 2,
    Terminated = 3
}

public enum DprStatus
{
    Draft = 0,
    Submitted = 1,
    Verified = 2
}

public enum WeatherCondition
{
    Clear = 1,
    Cloudy = 2,
    LightRain = 3,
    HeavyRain = 4,
    ExtremeHeat = 5
}

public enum LabourTrade
{
    Mason = 1,
    Helper = 2,
    BarBender = 3,
    Carpenter = 4,
    Electrician = 5,
    Plumber = 6,
    Painter = 7,
    Welder = 8,
    Operator = 9,
    Supervisor = 10,
    Other = 99
}

public enum LabourSkillLevel
{
    Unskilled = 1,
    SemiSkilled = 2,
    Skilled = 3
}

public enum SnagSeverity
{
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4
}

public enum SnagStatus
{
    Open = 1,
    Assigned = 2,
    Rectified = 3,
    Verified = 4,
    Reopened = 5
}
public enum PaymentMode
{
    BankTransfer = 1,
    Upi = 2,
    Cheque = 3,
    Cash = 4
}

public enum RaBillStatus
{
    Draft = 0,
    Submitted = 1,
    Verified = 2,
    Approved = 3,
    PartiallyPaid = 4,
    Paid = 5,
    Rejected = 6
}

public enum ExpenseStatus
{
    PendingApproval = 1,
    Approved = 2,
    Rejected = 3,
    Reversed = 4
}

public enum ClientInvoiceStatus
{
    Issued = 1,
    PartiallyPaid = 2,
    Paid = 3,
    Voided = 4
}

public enum LedgerEntryType
{
    AdvancePaid = 1,
    AdvanceRecovered = 2,
    RaBillCertified = 3,
    RetentionHeld = 4,
    RetentionReleased = 5,
    TdsWithheld = 6,
    ContractorPaymentReleased = 7,
    SiteExpenseApproved = 8,
    ExpenseReversal = 9,
    ClientInvoiceIssued = 10,
    ClientInvoiceVoided = 11,
    ClientReceiptReceived = 12
}
public enum MaterialRequisitionStatus
{
    Draft = 0,
    Submitted = 1,
    Approved = 2,
    Rejected = 3,
    ConvertedToPo = 4
}



public enum StockMovementType
{
    GrnReceipt = 1,
    Consumption = 2,
    TransferOut = 3,
    TransferIn = 4,
    AdjustmentIn = 5,
    AdjustmentOut = 6
}

public enum StockTransferStatus
{
    Dispatched = 1,
    Received = 2,
    Cancelled = 3
}
public enum AuditScope
{
    FinanceLedger = 1,
    StockLedger = 2
}
public enum PurchaseOrderStatus
{
    Draft = 0,
    Issued = 1,
    PartiallyReceived = 2,
    Received = 3,
    Cancelled = 4,
    PendingApproval = 5,
    Approved = 6,
    Rejected = 7
}