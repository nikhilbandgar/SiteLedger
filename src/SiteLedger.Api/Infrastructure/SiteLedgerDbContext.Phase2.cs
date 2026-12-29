using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;

namespace SiteLedger.Api.Infrastructure;

public sealed partial class SiteLedgerDbContext
{
    public DbSet<Contractor> Contractors => Set<Contractor>();
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<WorkOrderLine> WorkOrderLines => Set<WorkOrderLine>();
    public DbSet<DailyProgressReport> DailyProgressReports => Set<DailyProgressReport>();
    public DbSet<DprAttachment> DprAttachments => Set<DprAttachment>();
    public DbSet<LabourMusterEntry> LabourMusterEntries => Set<LabourMusterEntry>();
    public DbSet<SnagItem> SnagItems => Set<SnagItem>();

    partial void ConfigurePhase2(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Contractor>(e =>
        {
            e.ToTable("contractors");
            e.HasKey(x => x.Id);
            e.Property(x => x.ContractorCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.TradeSpecialty).HasMaxLength(80).IsRequired();
            e.Property(x => x.ContactPerson).HasMaxLength(120);
            e.Property(x => x.Phone).HasMaxLength(24);
            e.Property(x => x.TaxRegistrationNumber).HasMaxLength(40);
            e.Property(x => x.PanNumber).HasMaxLength(20);
            e.Property(x => x.Address).HasMaxLength(400);

            e.HasIndex(x => new { x.CompanyId, x.ContractorCode }).IsUnique();
            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<WorkOrder>(e =>
        {
            e.ToTable("work_orders");
            e.HasKey(x => x.Id);
            e.Property(x => x.WorkOrderNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.ScopeSummary).HasMaxLength(500).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.RetentionPercent).HasPrecision(5, 2);

            e.HasIndex(x => new { x.CompanyId, x.WorkOrderNumber }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.ContractorId });

            e.HasOne(x => x.Site)
                .WithMany()
                .HasForeignKey(x => x.SiteId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Contractor)
                .WithMany(c => c.WorkOrders)
                .HasForeignKey(x => x.ContractorId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<WorkOrderLine>(e =>
        {
            e.ToTable("work_order_lines");
            e.HasKey(x => x.Id);
            e.Property(x => x.Description).HasMaxLength(400).IsRequired();
            e.Property(x => x.Unit).HasMaxLength(24).IsRequired();
            e.Property(x => x.Quantity).HasPrecision(18, 3);
            e.Property(x => x.AgreedRate).HasPrecision(18, 2);

            e.HasOne(x => x.WorkOrder)
                .WithMany(w => w.Lines)
                .HasForeignKey(x => x.WorkOrderId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.BoqItem)
                .WithMany()
                .HasForeignKey(x => x.BoqItemId)
                .OnDelete(DeleteBehavior.SetNull);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<DailyProgressReport>(e =>
        {
            e.ToTable("daily_progress_reports");
            e.HasKey(x => x.Id);
            e.Property(x => x.Weather).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.WorkSummary).HasMaxLength(2000).IsRequired();
            e.Property(x => x.ZoneOrFloor).HasMaxLength(120);
            e.Property(x => x.ProgressPercentDelta).HasPrecision(5, 2);
            e.Property(x => x.MachineryNotes).HasMaxLength(500);
            e.Property(x => x.BlockersOrDelays).HasMaxLength(1000);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);

            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.ReportDate }).IsUnique();
            e.HasOne(x => x.Site)
                .WithMany()
                .HasForeignKey(x => x.SiteId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<DprAttachment>(e =>
        {
            e.ToTable("dpr_attachments");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.DprId, x.SiteDocumentId }).IsUnique();

            e.HasOne(x => x.Dpr)
                .WithMany(d => d.Attachments)
                .HasForeignKey(x => x.DprId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.SiteDocument)
                .WithMany()
                .HasForeignKey(x => x.SiteDocumentId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });

        modelBuilder.Entity<LabourMusterEntry>(e =>
        {
            e.ToTable("labour_muster_entries");
            e.HasKey(x => x.Id);
            e.Property(x => x.Trade).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.SkillLevel).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.DailyWageRate).HasPrecision(18, 2);
            e.Property(x => x.OvertimeHours).HasPrecision(6, 2);
            e.Property(x => x.Remarks).HasMaxLength(300);

            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.ContractorId, x.WorkDate, x.Trade, x.SkillLevel }).IsUnique();

            e.HasOne(x => x.Site)
                .WithMany()
                .HasForeignKey(x => x.SiteId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Contractor)
                .WithMany()
                .HasForeignKey(x => x.ContractorId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<SnagItem>(e =>
        {
            e.ToTable("snag_items");
            e.HasKey(x => x.Id);
            e.Property(x => x.SnagNumber).HasMaxLength(24).IsRequired();
            e.Property(x => x.Title).HasMaxLength(160).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000).IsRequired();
            e.Property(x => x.ZoneOrFloor).HasMaxLength(120);
            e.Property(x => x.Severity).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.ResolutionNotes).HasMaxLength(1000);

            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.SnagNumber }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.Status });

            e.HasOne(x => x.Site)
                .WithMany()
                .HasForeignKey(x => x.SiteId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.AssignedContractor)
                .WithMany()
                .HasForeignKey(x => x.AssignedContractorId)
                .OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.BeforeDocument)
                .WithMany()
                .HasForeignKey(x => x.BeforeDocumentId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AfterDocument)
                .WithMany()
                .HasForeignKey(x => x.AfterDocumentId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });
    }
}