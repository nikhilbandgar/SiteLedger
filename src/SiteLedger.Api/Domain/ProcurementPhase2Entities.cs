namespace SiteLedger.Api.Domain;

public enum VendorQuotationStatus
{
    Draft = 0,
    Received = 1,
    Shortlisted = 2,
    Selected = 3,
    Rejected = 4
}

public enum VendorInvoiceStatus
{
    Pending = 0,
    PartiallyPaid = 1,
    Paid = 2,
    Disputed = 3,
    Cancelled = 4
}

public sealed class Vendor : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public required string VendorCode { get; set; }
    public required string Name { get; set; }
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Gstin { get; set; }
    public string? Pan { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? Pincode { get; set; }
    public string? BankName { get; set; }
    public string? BankAccountNumber { get; set; }
    public string? BankIfsc { get; set; }
    public int PaymentTermsDays { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    public ICollection<VendorQuotation> Quotations { get; set; } = [];
    public ICollection<VendorInvoice> Invoices { get; set; } = [];
}

public sealed class VendorQuotation : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public Guid VendorId { get; set; }
    public Guid? MaterialRequisitionId { get; set; }
    public required string QuotationNumber { get; set; }
    public DateOnly QuotationDate { get; set; }
    public DateOnly? ValidUntil { get; set; }
    public int? DeliveryDays { get; set; }
    public string? PaymentTerms { get; set; }
    public decimal SubTotal { get; set; }
    public decimal GstAmount { get; set; }
    public decimal FreightAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public VendorQuotationStatus Status { get; set; } = VendorQuotationStatus.Received;
    public Guid? SupportingDocumentId { get; set; }
    public string? Notes { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    public Vendor Vendor { get; set; } = null!;
    public ICollection<VendorQuotationLine> Lines { get; set; } = [];
    public MaterialRequisition? MaterialRequisition { get; set; }
}

public sealed class VendorQuotationLine : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid VendorQuotationId { get; set; }
    public Guid? MaterialId { get; set; }
    public required string ItemDescription { get; set; }
    public required string Unit { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitRate { get; set; }
    public decimal GstPercent { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    public VendorQuotation VendorQuotation { get; set; } = null!;
    public Material? Material { get; set; }
}

public sealed class VendorInvoice : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public Guid VendorId { get; set; }
    public Guid? PurchaseOrderId { get; set; }
    public Guid? GoodsReceiptNoteId { get; set; }
    public required string InvoiceNumber { get; set; }
    public string? VendorBillRef { get; set; }
    public DateOnly InvoiceDate { get; set; }
    public DateOnly? DueDate { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal GstAmount { get; set; }
    public decimal OtherChargesAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal TdsPercent { get; set; }
    public decimal TdsAmount { get; set; }
    public decimal NetPayableAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public VendorInvoiceStatus Status { get; set; } = VendorInvoiceStatus.Pending;
    public Guid? SupportingDocumentId { get; set; }
    public string? Notes { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    public Vendor Vendor { get; set; } = null!;
    public ICollection<VendorPayment> Payments { get; set; } = [];
    public PurchaseOrder? PurchaseOrder { get; set; }
    public GoodsReceiptNote? GoodsReceiptNote { get; set; }
}

public sealed class VendorPayment : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public Guid VendorId { get; set; }
    public Guid VendorInvoiceId { get; set; }
    public required string VoucherNumber { get; set; }
    public DateOnly PaidDate { get; set; }
    public decimal Amount { get; set; }
    public PaymentMode PaymentMode { get; set; }
    public string? PaymentReference { get; set; }
    public string? Notes { get; set; }
    public required string IdempotencyKey { get; set; }
    public Guid RecordedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Vendor Vendor { get; set; } = null!;
    public VendorInvoice VendorInvoice { get; set; } = null!;
}