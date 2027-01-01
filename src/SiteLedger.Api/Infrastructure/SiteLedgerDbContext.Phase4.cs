using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;

namespace SiteLedger.Api.Infrastructure;

public sealed partial class SiteLedgerDbContext
{
    public DbSet<Material> Materials => Set<Material>();
    public DbSet<SiteStockBalance> SiteStockBalances => Set<SiteStockBalance>();
    public DbSet<StockLedgerEntry> StockLedgerEntries => Set<StockLedgerEntry>();
    public DbSet<MaterialRequisition> MaterialRequisitions => Set<MaterialRequisition>();
    public DbSet<MaterialRequisitionLine> MaterialRequisitionLines => Set<MaterialRequisitionLine>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderLine> PurchaseOrderLines => Set<PurchaseOrderLine>();
    public DbSet<GoodsReceiptNote> GoodsReceiptNotes => Set<GoodsReceiptNote>();
    public DbSet<GoodsReceiptLine> GoodsReceiptLines => Set<GoodsReceiptLine>();
    public DbSet<MaterialConsumption> MaterialConsumptions => Set<MaterialConsumption>();
    public DbSet<StockTransfer> StockTransfers => Set<StockTransfer>();

    partial void ConfigurePhase4(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Material>(e =>
        {
            e.ToTable("materials");
            e.HasKey(x => x.Id);
            e.Property(x => x.MaterialCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.Category).HasMaxLength(80).IsRequired();
            e.Property(x => x.Unit).HasMaxLength(24).IsRequired();
            e.Property(x => x.ReorderLevel).HasPrecision(18, 3);
            e.Property(x => x.StandardRate).HasPrecision(18, 2);
            e.Property(x => x.HsnCode).HasMaxLength(20);

            e.HasIndex(x => new { x.CompanyId, x.MaterialCode }).IsUnique();
            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<SiteStockBalance>(e =>
        {
            e.ToTable("site_stock_balances");
            e.HasKey(x => x.Id);
            e.Property(x => x.QuantityOnHand).HasPrecision(18, 3);
            e.Property(x => x.ReorderLevelOverride).HasPrecision(18, 3);
            e.Property(x => x.AverageUnitCost).HasPrecision(18, 2);
            e.Property(x => x.Version).IsRowVersion();

            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.MaterialId }).IsUnique();

            e.HasOne(x => x.Site).WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Material).WithMany().HasForeignKey(x => x.MaterialId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });

        modelBuilder.Entity<StockLedgerEntry>(e =>
        {
            e.ToTable("stock_ledger_entries");
            e.HasKey(x => x.Id);
            e.Property(x => x.MovementType).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.QuantityDelta).HasPrecision(18, 3);
            e.Property(x => x.BalanceAfter).HasPrecision(18, 3);
            e.Property(x => x.UnitCost).HasPrecision(18, 2);
            e.Property(x => x.ReferenceType).HasMaxLength(40).IsRequired();
            e.Property(x => x.ReferenceNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.Remarks).HasMaxLength(400);

            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.MaterialId, x.MovementDate });
            e.HasIndex(x => new { x.CompanyId, x.ReferenceType, x.ReferenceId });

            e.HasOne(x => x.Site).WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Material).WithMany().HasForeignKey(x => x.MaterialId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });

        modelBuilder.Entity<MaterialRequisition>(e =>
        {
            e.ToTable("material_requisitions");
            e.HasKey(x => x.Id);
            e.Property(x => x.RequisitionNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.Purpose).HasMaxLength(400);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.RejectionReason).HasMaxLength(400);
            e.Property(x => x.Version).IsRowVersion();

            e.HasIndex(x => new { x.CompanyId, x.RequisitionNumber }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.Status });

            e.HasOne(x => x.Site).WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<MaterialRequisitionLine>(e =>
        {
            e.ToTable("material_requisition_lines");
            e.HasKey(x => x.Id);
            e.Property(x => x.RequestedQuantity).HasPrecision(18, 3);
            e.Property(x => x.Notes).HasMaxLength(300);

            e.HasIndex(x => new { x.MaterialRequisitionId, x.MaterialId }).IsUnique();

            e.HasOne(x => x.Requisition).WithMany(r => r.Lines).HasForeignKey(x => x.MaterialRequisitionId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Material).WithMany().HasForeignKey(x => x.MaterialId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });

        modelBuilder.Entity<PurchaseOrder>(e =>
        {
            e.ToTable("purchase_orders");
            e.HasKey(x => x.Id);
            e.Property(x => x.PoNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.SupplierName).HasMaxLength(160).IsRequired();
            e.Property(x => x.SupplierPhone).HasMaxLength(24);
            e.Property(x => x.SupplierGstNumber).HasMaxLength(40);
            e.Property(x => x.GstPercent).HasPrecision(5, 2);
            e.Property(x => x.SubTotalAmount).HasPrecision(18, 2);
            e.Property(x => x.GstAmount).HasPrecision(18, 2);
            e.Property(x => x.TotalAmount).HasPrecision(18, 2);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.Version).IsRowVersion();

            e.HasIndex(x => new { x.CompanyId, x.PoNumber }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.Status });

            e.HasOne(x => x.Site).WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Requisition).WithMany().HasForeignKey(x => x.RequisitionId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
            e.Property(x => x.RejectionReason).HasMaxLength(400);
            e.HasIndex(x => new { x.CompanyId, x.VendorId });
            e.HasOne(x => x.Vendor).WithMany().HasForeignKey(x => x.VendorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Quotation).WithMany().HasForeignKey(x => x.QuotationId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PurchaseOrderLine>(e =>
        {
            e.ToTable("purchase_order_lines");
            e.HasKey(x => x.Id);
            e.Property(x => x.OrderedQuantity).HasPrecision(18, 3);
            e.Property(x => x.ReceivedQuantity).HasPrecision(18, 3);
            e.Property(x => x.UnitRate).HasPrecision(18, 2);

            e.HasIndex(x => new { x.PurchaseOrderId, x.MaterialId }).IsUnique();

            e.HasOne(x => x.PurchaseOrder).WithMany(p => p.Lines).HasForeignKey(x => x.PurchaseOrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Material).WithMany().HasForeignKey(x => x.MaterialId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });

        modelBuilder.Entity<GoodsReceiptNote>(e =>
        {
            e.ToTable("goods_receipt_notes");
            e.HasKey(x => x.Id);
            e.Property(x => x.GrnNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.SupplierName).HasMaxLength(160).IsRequired();
            e.Property(x => x.ChallanNumber).HasMaxLength(60);
            e.Property(x => x.VehicleNumber).HasMaxLength(30);
            e.Property(x => x.Remarks).HasMaxLength(400);
            e.Property(x => x.IdempotencyKey).HasMaxLength(80).IsRequired();

            e.HasIndex(x => new { x.CompanyId, x.GrnNumber }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.IdempotencyKey }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.ReceivedDate });

            e.HasOne(x => x.Site).WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.PurchaseOrder).WithMany(p => p.Grns).HasForeignKey(x => x.PurchaseOrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ChallanDocument).WithMany().HasForeignKey(x => x.ChallanDocumentId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });

        modelBuilder.Entity<GoodsReceiptLine>(e =>
        {
            e.ToTable("goods_receipt_lines");
            e.HasKey(x => x.Id);
            e.Property(x => x.ReceivedQuantity).HasPrecision(18, 3);
            e.Property(x => x.UnitRate).HasPrecision(18, 2);
            e.Property(x => x.BatchOrLot).HasMaxLength(60);

            e.HasOne(x => x.Grn).WithMany(g => g.Lines).HasForeignKey(x => x.GoodsReceiptNoteId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.PurchaseOrderLine).WithMany().HasForeignKey(x => x.PurchaseOrderLineId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Material).WithMany().HasForeignKey(x => x.MaterialId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });

        modelBuilder.Entity<MaterialConsumption>(e =>
        {
            e.ToTable("material_consumptions");
            e.HasKey(x => x.Id);
            e.Property(x => x.ConsumptionNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.Quantity).HasPrecision(18, 3);
            e.Property(x => x.WorkZoneOrFloor).HasMaxLength(120);
            e.Property(x => x.Purpose).HasMaxLength(300);
            e.Property(x => x.IdempotencyKey).HasMaxLength(80).IsRequired();

            e.HasIndex(x => new { x.CompanyId, x.ConsumptionNumber }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.IdempotencyKey }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.MaterialId, x.ConsumptionDate });

            e.HasOne(x => x.Site).WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Material).WithMany().HasForeignKey(x => x.MaterialId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Contractor).WithMany().HasForeignKey(x => x.ContractorId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });

        modelBuilder.Entity<StockTransfer>(e =>
        {
            e.ToTable("stock_transfers");
            e.HasKey(x => x.Id);
            e.Property(x => x.TransferNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.Quantity).HasPrecision(18, 3);
            e.Property(x => x.UnitCost).HasPrecision(18, 2);
            e.Property(x => x.VehicleNumber).HasMaxLength(30);
            e.Property(x => x.ChallanNumber).HasMaxLength(60);
            e.Property(x => x.Remarks).HasMaxLength(400);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.IdempotencyKey).HasMaxLength(80).IsRequired();
            e.Property(x => x.Version).IsRowVersion();

            e.HasIndex(x => new { x.CompanyId, x.TransferNumber }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.IdempotencyKey }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.FromSiteId, x.ToSiteId, x.Status });

            e.HasOne(x => x.FromSite).WithMany().HasForeignKey(x => x.FromSiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ToSite).WithMany().HasForeignKey(x => x.ToSiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Material).WithMany().HasForeignKey(x => x.MaterialId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });
    }
}