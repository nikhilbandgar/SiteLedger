namespace SiteLedger.Api.Domain;

public sealed class ContractorAdvance : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public Guid ContractorId { get; set; }
    public Guid? WorkOrderId { get; set; }
    public required string VoucherNumber { get; set; }
    public DateOnly PaidDate { get; set; }
    public decimal Amount { get; set; }
    public PaymentMode PaymentMode { get; set; }
    public string? PaymentReference { get; set; }
    public string? Notes { get; set; }
    public required string IdempotencyKey { get; set; }
    public Guid RecordedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Site Site { get; set; } = null!;
    public Contractor Contractor { get; set; } = null!;
    public WorkOrder? WorkOrder { get; set; }
}

public sealed class RaBill : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public Guid ContractorId { get; set; }
    public Guid WorkOrderId { get; set; }
    public required string BillNumber { get; set; }
    public DateOnly BillDate { get; set; }
    public DateOnly? PeriodFrom { get; set; }
    public DateOnly? PeriodTo { get; set; }
    public decimal GrossWorkAmount { get; set; }
    public decimal RetentionPercent { get; set; }
    public decimal RetentionAmount { get; set; }
    public decimal AdvanceRecoveryAmount { get; set; }
    public decimal OtherDeductionsAmount { get; set; }
    public string? DeductionNotes { get; set; }
    public decimal GstPercent { get; set; }
    public decimal GstAmount { get; set; }
    public decimal TdsPercent { get; set; }
    public decimal TdsAmount { get; set; }
    public decimal NetPayableAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public RaBillStatus Status { get; set; } = RaBillStatus.Draft;
    public Guid? SupportingDocumentId { get; set; }
    public string? Notes { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public Guid? VerifiedByUserId { get; set; }
    public DateTime? VerifiedAtUtc { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public string? RejectionReason { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
    public uint Version { get; set; }

    public Site Site { get; set; } = null!;
    public Contractor Contractor { get; set; } = null!;
    public WorkOrder WorkOrder { get; set; } = null!;
    public SiteDocument? SupportingDocument { get; set; }
    public ICollection<ContractorPayout> Payouts { get; set; } = [];
}

public sealed class ContractorPayout : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public Guid ContractorId { get; set; }
    public Guid RaBillId { get; set; }
    public required string VoucherNumber { get; set; }
    public DateOnly PaidDate { get; set; }
    public decimal Amount { get; set; }
    public PaymentMode PaymentMode { get; set; }
    public string? PaymentReference { get; set; }
    public string? Notes { get; set; }
    public required string IdempotencyKey { get; set; }
    public Guid RecordedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public RaBill RaBill { get; set; } = null!;
}

public sealed class RetentionRelease : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public Guid ContractorId { get; set; }
    public required string VoucherNumber { get; set; }
    public DateOnly PaidDate { get; set; }
    public decimal Amount { get; set; }
    public PaymentMode PaymentMode { get; set; }
    public string? PaymentReference { get; set; }
    public string? Notes { get; set; }
    public required string IdempotencyKey { get; set; }
    public Guid RecordedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Site Site { get; set; } = null!;
    public Contractor Contractor { get; set; } = null!;
}

public sealed class SiteExpense : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public required string ExpenseNumber { get; set; }
    public DateOnly ExpenseDate { get; set; }
    public required string CostHead { get; set; }
    public string? VendorName { get; set; }
    public required string Description { get; set; }
    public decimal Amount { get; set; }
    public PaymentMode PaymentMode { get; set; }
    public string? PaymentReference { get; set; }
    public Guid? DocumentId { get; set; }
    public ExpenseStatus Status { get; set; } = ExpenseStatus.PendingApproval;
    public Guid CreatedByUserId { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public string? RejectionOrReversalReason { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
    public uint Version { get; set; }

    public Site Site { get; set; } = null!;
    public SiteDocument? Document { get; set; }
}

public sealed class ClientInvoice : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public required string InvoiceNumber { get; set; }
    public DateOnly InvoiceDate { get; set; }
    public DateOnly? DueDate { get; set; }
    public required string MilestoneTitle { get; set; }
    public decimal BaseAmount { get; set; }
    public decimal GstPercent { get; set; }
    public decimal GstAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal ReceivedAmount { get; set; }
    public ClientInvoiceStatus Status { get; set; } = ClientInvoiceStatus.Issued;
    public Guid? DocumentId { get; set; }
    public string? Notes { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public uint Version { get; set; }

    public Site Site { get; set; } = null!;
    public SiteDocument? Document { get; set; }
    public ICollection<ClientReceipt> Receipts { get; set; } = [];
}

public sealed class ClientReceipt : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public Guid ClientInvoiceId { get; set; }
    public required string ReceiptNumber { get; set; }
    public DateOnly ReceivedDate { get; set; }
    public decimal Amount { get; set; }
    public PaymentMode PaymentMode { get; set; }
    public string? PaymentReference { get; set; }
    public string? Notes { get; set; }
    public required string IdempotencyKey { get; set; }
    public Guid RecordedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ClientInvoice ClientInvoice { get; set; } = null!;
}

// Append-only financial ledger: never updated or deleted; corrections post a reversal row.
public sealed class LedgerEntry : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public Guid? ContractorId { get; set; }
    public LedgerEntryType EntryType { get; set; }
    public decimal Amount { get; set; }
    public DateOnly EntryDate { get; set; }
    public string? CostHead { get; set; }
    public required string ReferenceType { get; set; }
    public Guid ReferenceId { get; set; }
    public required string ReferenceNumber { get; set; }
    public required string Description { get; set; }
    public Guid? ReversalOfEntryId { get; set; }
    public Guid RecordedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Site Site { get; set; } = null!;
    public Contractor? Contractor { get; set; }
    public LedgerEntry? ReversalOfEntry { get; set; }
}