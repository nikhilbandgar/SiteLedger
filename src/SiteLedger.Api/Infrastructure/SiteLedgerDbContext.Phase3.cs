using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;

namespace SiteLedger.Api.Infrastructure;

public sealed partial class SiteLedgerDbContext
{
    public DbSet<ContractorAdvance> ContractorAdvances => Set<ContractorAdvance>();
    public DbSet<RaBill> RaBills => Set<RaBill>();
    public DbSet<ContractorPayout> ContractorPayouts => Set<ContractorPayout>();
    public DbSet<RetentionRelease> RetentionReleases => Set<RetentionRelease>();
    public DbSet<SiteExpense> SiteExpenses => Set<SiteExpense>();
    public DbSet<ClientInvoice> ClientInvoices => Set<ClientInvoice>();
    public DbSet<ClientReceipt> ClientReceipts => Set<ClientReceipt>();
    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();

    partial void ConfigurePhase3(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ContractorAdvance>(e =>
        {
            e.ToTable("contractor_advances");
            e.HasKey(x => x.Id);
            e.Property(x => x.VoucherNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.PaymentMode).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.PaymentReference).HasMaxLength(100);
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.IdempotencyKey).HasMaxLength(80).IsRequired();

            e.HasIndex(x => new { x.CompanyId, x.VoucherNumber }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.IdempotencyKey }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.ContractorId });

            e.HasOne(x => x.Site).WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Contractor).WithMany().HasForeignKey(x => x.ContractorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.WorkOrder).WithMany().HasForeignKey(x => x.WorkOrderId).OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });

        modelBuilder.Entity<RaBill>(e =>
        {
            e.ToTable("ra_bills");
            e.HasKey(x => x.Id);
            e.Property(x => x.BillNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.GrossWorkAmount).HasPrecision(18, 2);
            e.Property(x => x.RetentionPercent).HasPrecision(5, 2);
            e.Property(x => x.RetentionAmount).HasPrecision(18, 2);
            e.Property(x => x.AdvanceRecoveryAmount).HasPrecision(18, 2);
            e.Property(x => x.OtherDeductionsAmount).HasPrecision(18, 2);
            e.Property(x => x.DeductionNotes).HasMaxLength(400);
            e.Property(x => x.GstPercent).HasPrecision(5, 2);
            e.Property(x => x.GstAmount).HasPrecision(18, 2);
            e.Property(x => x.TdsPercent).HasPrecision(5, 2);
            e.Property(x => x.TdsAmount).HasPrecision(18, 2);
            e.Property(x => x.NetPayableAmount).HasPrecision(18, 2);
            e.Property(x => x.PaidAmount).HasPrecision(18, 2);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.RejectionReason).HasMaxLength(400);
            e.Property(x => x.Version).IsRowVersion();

            e.HasIndex(x => new { x.CompanyId, x.BillNumber }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.ContractorId, x.Status });

            e.HasOne(x => x.Site).WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Contractor).WithMany().HasForeignKey(x => x.ContractorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.WorkOrder).WithMany().HasForeignKey(x => x.WorkOrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.SupportingDocument).WithMany().HasForeignKey(x => x.SupportingDocumentId).OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<ContractorPayout>(e =>
        {
            e.ToTable("contractor_payouts");
            e.HasKey(x => x.Id);
            e.Property(x => x.VoucherNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.PaymentMode).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.PaymentReference).HasMaxLength(100);
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.IdempotencyKey).HasMaxLength(80).IsRequired();

            e.HasIndex(x => new { x.CompanyId, x.VoucherNumber }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.IdempotencyKey }).IsUnique();

            e.HasOne(x => x.RaBill).WithMany(b => b.Payouts).HasForeignKey(x => x.RaBillId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });

        modelBuilder.Entity<RetentionRelease>(e =>
        {
            e.ToTable("retention_releases");
            e.HasKey(x => x.Id);
            e.Property(x => x.VoucherNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.PaymentMode).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.PaymentReference).HasMaxLength(100);
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.IdempotencyKey).HasMaxLength(80).IsRequired();

            e.HasIndex(x => new { x.CompanyId, x.VoucherNumber }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.IdempotencyKey }).IsUnique();

            e.HasOne(x => x.Site).WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Contractor).WithMany().HasForeignKey(x => x.ContractorId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });

        modelBuilder.Entity<SiteExpense>(e =>
        {
            e.ToTable("site_expenses");
            e.HasKey(x => x.Id);
            e.Property(x => x.ExpenseNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.CostHead).HasMaxLength(80).IsRequired();
            e.Property(x => x.VendorName).HasMaxLength(160);
            e.Property(x => x.Description).HasMaxLength(500).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.PaymentMode).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.PaymentReference).HasMaxLength(100);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.RejectionOrReversalReason).HasMaxLength(400);
            e.Property(x => x.Version).IsRowVersion();

            e.HasIndex(x => new { x.CompanyId, x.ExpenseNumber }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.Status });

            e.HasOne(x => x.Site).WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Document).WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<ClientInvoice>(e =>
        {
            e.ToTable("client_invoices");
            e.HasKey(x => x.Id);
            e.Property(x => x.InvoiceNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.MilestoneTitle).HasMaxLength(200).IsRequired();
            e.Property(x => x.BaseAmount).HasPrecision(18, 2);
            e.Property(x => x.GstPercent).HasPrecision(5, 2);
            e.Property(x => x.GstAmount).HasPrecision(18, 2);
            e.Property(x => x.TotalAmount).HasPrecision(18, 2);
            e.Property(x => x.ReceivedAmount).HasPrecision(18, 2);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.Version).IsRowVersion();

            e.HasIndex(x => new { x.CompanyId, x.InvoiceNumber }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.Status });

            e.HasOne(x => x.Site).WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Document).WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });

        modelBuilder.Entity<ClientReceipt>(e =>
        {
            e.ToTable("client_receipts");
            e.HasKey(x => x.Id);
            e.Property(x => x.ReceiptNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.PaymentMode).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.PaymentReference).HasMaxLength(100);
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.IdempotencyKey).HasMaxLength(80).IsRequired();

            e.HasIndex(x => new { x.CompanyId, x.ReceiptNumber }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.IdempotencyKey }).IsUnique();

            e.HasOne(x => x.ClientInvoice).WithMany(i => i.Receipts).HasForeignKey(x => x.ClientInvoiceId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });

        modelBuilder.Entity<LedgerEntry>(e =>
        {
            e.ToTable("ledger_entries");
            e.HasKey(x => x.Id);
            e.Property(x => x.EntryType).HasConversion<string>().HasMaxLength(40);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.CostHead).HasMaxLength(80);
            e.Property(x => x.ReferenceType).HasMaxLength(40).IsRequired();
            e.Property(x => x.ReferenceNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.Description).HasMaxLength(400).IsRequired();

            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.EntryDate });
            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.ContractorId, x.EntryType });
            e.HasIndex(x => new { x.CompanyId, x.ReferenceType, x.ReferenceId });

            e.HasOne(x => x.Site).WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Contractor).WithMany().HasForeignKey(x => x.ContractorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ReversalOfEntry).WithMany().HasForeignKey(x => x.ReversalOfEntryId).OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });
    }
}