namespace SiteLedger.Api.Domain;

public sealed class Material : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public required string MaterialCode { get; set; }
    public required string Name { get; set; }
    public required string Category { get; set; }
    public required string Unit { get; set; }
    public decimal ReorderLevel { get; set; }
    public decimal StandardRate { get; set; }
    public string? HsnCode { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
}

public sealed class SiteStockBalance : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public Guid MaterialId { get; set; }
    public decimal QuantityOnHand { get; set; }
    public decimal? ReorderLevelOverride { get; set; }
    public decimal AverageUnitCost { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public uint Version { get; set; }

    public Site Site { get; set; } = null!;
    public Material Material { get; set; } = null!;
}

// Append-only stock ledger: never edited or deleted.
public sealed class StockLedgerEntry : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public Guid MaterialId { get; set; }
    public StockMovementType MovementType { get; set; }
    public decimal QuantityDelta { get; set; }
    public decimal BalanceAfter { get; set; }
    public decimal UnitCost { get; set; }
    public DateOnly MovementDate { get; set; }
    public required string ReferenceType { get; set; }
    public Guid ReferenceId { get; set; }
    public required string ReferenceNumber { get; set; }
    public string? Remarks { get; set; }
    public Guid RecordedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Site Site { get; set; } = null!;
    public Material Material { get; set; } = null!;
}

public sealed class MaterialRequisition : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public required string RequisitionNumber { get; set; }
    public DateOnly RequestDate { get; set; }
    public DateOnly? RequiredByDate { get; set; }
    public string? Purpose { get; set; }
    public MaterialRequisitionStatus Status { get; set; } = MaterialRequisitionStatus.Draft;
    public Guid RequestedByUserId { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public string? RejectionReason { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
    public uint Version { get; set; }

    public Site Site { get; set; } = null!;
    public ICollection<MaterialRequisitionLine> Lines { get; set; } = [];
}

public sealed class MaterialRequisitionLine : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid MaterialRequisitionId { get; set; }
    public Guid MaterialId { get; set; }
    public decimal RequestedQuantity { get; set; }
    public string? Notes { get; set; }

    public MaterialRequisition Requisition { get; set; } = null!;
    public Material Material { get; set; } = null!;
}

public sealed class PurchaseOrder : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public Guid? RequisitionId { get; set; }
    public required string PoNumber { get; set; }
    public DateOnly OrderDate { get; set; }
    public DateOnly? ExpectedDeliveryDate { get; set; }
    public required string SupplierName { get; set; }
    public string? SupplierPhone { get; set; }
    public string? SupplierGstNumber { get; set; }
    public decimal GstPercent { get; set; }
    public decimal SubTotalAmount { get; set; }
    public decimal GstAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public PurchaseOrderStatus Status { get; set; } = PurchaseOrderStatus.Draft;
    public string? Notes { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTime? IssuedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
    public uint Version { get; set; }

    public Site Site { get; set; } = null!;
    public MaterialRequisition? Requisition { get; set; }
    public Vendor? Vendor { get; set; }
    public VendorQuotation? Quotation { get; set; }
    public ICollection<PurchaseOrderLine> Lines { get; set; } = [];
    public ICollection<GoodsReceiptNote> Grns { get; set; } = [];
    public Guid? VendorId { get; set; }
    public Guid? QuotationId { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public string? RejectionReason { get; set; }
}

public sealed class PurchaseOrderLine : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid PurchaseOrderId { get; set; }
    public Guid MaterialId { get; set; }
    public decimal OrderedQuantity { get; set; }
    public decimal ReceivedQuantity { get; set; }
    public decimal UnitRate { get; set; }

    public PurchaseOrder PurchaseOrder { get; set; } = null!;
    public Material Material { get; set; } = null!;
}

public sealed class GoodsReceiptNote : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public Guid? PurchaseOrderId { get; set; }
    public required string GrnNumber { get; set; }
    public DateOnly ReceivedDate { get; set; }
    public required string SupplierName { get; set; }
    public string? ChallanNumber { get; set; }
    public string? VehicleNumber { get; set; }
    public Guid? ChallanDocumentId { get; set; }
    public string? Remarks { get; set; }
    public required string IdempotencyKey { get; set; }
    public Guid ReceivedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Site Site { get; set; } = null!;
    public PurchaseOrder? PurchaseOrder { get; set; }
    public SiteDocument? ChallanDocument { get; set; }
    public ICollection<GoodsReceiptLine> Lines { get; set; } = [];
}

public sealed class GoodsReceiptLine : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid GoodsReceiptNoteId { get; set; }
    public Guid? PurchaseOrderLineId { get; set; }
    public Guid MaterialId { get; set; }
    public decimal ReceivedQuantity { get; set; }
    public decimal UnitRate { get; set; }
    public string? BatchOrLot { get; set; }

    public GoodsReceiptNote Grn { get; set; } = null!;
    public PurchaseOrderLine? PurchaseOrderLine { get; set; }
    public Material Material { get; set; } = null!;
}

public sealed class MaterialConsumption : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public Guid MaterialId { get; set; }
    public Guid? ContractorId { get; set; }
    public required string ConsumptionNumber { get; set; }
    public DateOnly ConsumptionDate { get; set; }
    public decimal Quantity { get; set; }
    public string? WorkZoneOrFloor { get; set; }
    public string? Purpose { get; set; }
    public required string IdempotencyKey { get; set; }
    public Guid RecordedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Site Site { get; set; } = null!;
    public Material Material { get; set; } = null!;
    public Contractor? Contractor { get; set; }
}

public sealed class StockTransfer : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public required string TransferNumber { get; set; }
    public Guid FromSiteId { get; set; }
    public Guid ToSiteId { get; set; }
    public Guid MaterialId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public DateOnly TransferDate { get; set; }
    public string? VehicleNumber { get; set; }
    public string? ChallanNumber { get; set; }
    public string? Remarks { get; set; }
    public StockTransferStatus Status { get; set; } = StockTransferStatus.Dispatched;
    public required string IdempotencyKey { get; set; }
    public Guid DispatchedByUserId { get; set; }
    public Guid? ReceivedByUserId { get; set; }
    public DateTime? ReceivedAtUtc { get; set; }
    public Guid? CancelledByUserId { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public uint Version { get; set; }

    public Site FromSite { get; set; } = null!;
    public Site ToSite { get; set; } = null!;
    public Material Material { get; set; } = null!;
}