using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;

namespace SiteLedger.Api.Infrastructure;

public sealed partial class SiteLedgerDbContext
{
    partial void ConfigurePhase7(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Vendor>(e =>
        {
            e.ToTable("vendors");
            e.HasKey(x => x.Id);
            e.Property(x => x.VendorCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.ContactPerson).HasMaxLength(120);
            e.Property(x => x.Phone).HasMaxLength(20);
            e.Property(x => x.Email).HasMaxLength(160);
            e.Property(x => x.Gstin).HasMaxLength(15);
            e.Property(x => x.Pan).HasMaxLength(10);
            e.Property(x => x.Address).HasMaxLength(400);
            e.Property(x => x.City).HasMaxLength(100);
            e.Property(x => x.State).HasMaxLength(100);
            e.Property(x => x.Pincode).HasMaxLength(12);
            e.Property(x => x.BankName).HasMaxLength(120);
            e.Property(x => x.BankAccountNumber).HasMaxLength(40);
            e.Property(x => x.BankIfsc).HasMaxLength(20);
            e.Property(x => x.Notes).HasMaxLength(1000);

            e.HasIndex(x => new { x.CompanyId, x.VendorCode })
                .IsUnique()
                .HasFilter("\"IsDeleted\" = false");
            e.HasIndex(x => new { x.CompanyId, x.Gstin })
                .IsUnique()
                .HasFilter("\"Gstin\" IS NOT NULL AND \"IsDeleted\" = false");

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<VendorQuotation>(e =>
        {
            e.ToTable("vendor_quotations");
            e.HasKey(x => x.Id);
            e.Property(x => x.QuotationNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.PaymentTerms).HasMaxLength(200);
            e.Property(x => x.SubTotal).HasPrecision(18, 2);
            e.Property(x => x.GstAmount).HasPrecision(18, 2);
            e.Property(x => x.FreightAmount).HasPrecision(18, 2);
            e.Property(x => x.DiscountAmount).HasPrecision(18, 2);
            e.Property(x => x.TotalAmount).HasPrecision(18, 2);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.Notes).HasMaxLength(1000);

            e.HasIndex(x => new { x.CompanyId, x.QuotationNumber })
                .IsUnique()
                .HasFilter("\"IsDeleted\" = false");
            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.MaterialRequisitionId });

            e.HasOne<Site>()
                .WithMany()
                .HasForeignKey(x => x.SiteId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Vendor)
                .WithMany(v => v.Quotations)
                .HasForeignKey(x => x.VendorId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.MaterialRequisition)
                .WithMany()
                .HasForeignKey(x => x.MaterialRequisitionId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SiteDocument>()
                .WithMany()
                .HasForeignKey(x => x.SupportingDocumentId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<VendorQuotationLine>(e =>
        {
            e.ToTable("vendor_quotation_lines");
            e.HasKey(x => x.Id);
            e.Property(x => x.ItemDescription).HasMaxLength(300).IsRequired();
            e.Property(x => x.Unit).HasMaxLength(24).IsRequired();
            e.Property(x => x.Quantity).HasPrecision(18, 3);
            e.Property(x => x.UnitRate).HasPrecision(18, 2);
            e.Property(x => x.GstPercent).HasPrecision(5, 2);
            e.Property(x => x.TaxAmount).HasPrecision(18, 2);
            e.Property(x => x.LineTotal).HasPrecision(18, 2);

            e.HasOne(x => x.VendorQuotation)
                .WithMany(q => q.Lines)
                .HasForeignKey(x => x.VendorQuotationId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Material)
                .WithMany()
                .HasForeignKey(x => x.MaterialId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<VendorInvoice>(e =>
        {
            e.ToTable("vendor_invoices");
            e.HasKey(x => x.Id);
            e.Property(x => x.InvoiceNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.VendorBillRef).HasMaxLength(64);
            e.Property(x => x.TaxableAmount).HasPrecision(18, 2);
            e.Property(x => x.GstAmount).HasPrecision(18, 2);
            e.Property(x => x.OtherChargesAmount).HasPrecision(18, 2);
            e.Property(x => x.DiscountAmount).HasPrecision(18, 2);
            e.Property(x => x.TotalAmount).HasPrecision(18, 2);
            e.Property(x => x.TdsPercent).HasPrecision(5, 2);
            e.Property(x => x.TdsAmount).HasPrecision(18, 2);
            e.Property(x => x.NetPayableAmount).HasPrecision(18, 2);
            e.Property(x => x.PaidAmount).HasPrecision(18, 2);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.Notes).HasMaxLength(1000);

            e.HasIndex(x => new { x.CompanyId, x.InvoiceNumber })
                .IsUnique()
                .HasFilter("\"IsDeleted\" = false");
            e.HasIndex(x => new { x.CompanyId, x.VendorId, x.VendorBillRef })
                .IsUnique()
                .HasFilter("\"VendorBillRef\" IS NOT NULL AND \"IsDeleted\" = false");

            e.HasOne<Site>()
                .WithMany()
                .HasForeignKey(x => x.SiteId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Vendor)
                .WithMany(v => v.Invoices)
                .HasForeignKey(x => x.VendorId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.PurchaseOrder)
                .WithMany()
                .HasForeignKey(x => x.PurchaseOrderId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.GoodsReceiptNote)
                .WithMany()
                .HasForeignKey(x => x.GoodsReceiptNoteId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SiteDocument>()
                .WithMany()
                .HasForeignKey(x => x.SupportingDocumentId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<VendorPayment>(e =>
        {
            e.ToTable("vendor_payments");
            e.HasKey(x => x.Id);
            e.Property(x => x.VoucherNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.PaymentMode).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.PaymentReference).HasMaxLength(120);
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.IdempotencyKey).HasMaxLength(80).IsRequired();

            e.HasIndex(x => new { x.CompanyId, x.VoucherNumber }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.IdempotencyKey }).IsUnique();

            e.HasOne<Site>()
                .WithMany()
                .HasForeignKey(x => x.SiteId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Vendor)
                .WithMany()
                .HasForeignKey(x => x.VendorId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.VendorInvoice)
                .WithMany(i => i.Payments)
                .HasForeignKey(x => x.VendorInvoiceId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });
    }
}