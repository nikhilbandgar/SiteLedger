using SiteLedger.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace SiteLedger.Api.Infrastructure;

public sealed partial class SiteLedgerDbContext(
    DbContextOptions<SiteLedgerDbContext> options,
    ITenantContext tenantContext) : DbContext(options)
{
    private Guid CurrentCompanyId => tenantContext.CompanyId ?? Guid.Empty;

    public DbSet<Company> Companies => Set<Company>();
    public DbSet<CompanySettings> CompanySettings => Set<CompanySettings>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Site> Sites => Set<Site>();
    public DbSet<UserSiteAssignment> UserSiteAssignments => Set<UserSiteAssignment>();
    public DbSet<BoqItem> BoqItems => Set<BoqItem>();
    public DbSet<SiteDocument> SiteDocuments => Set<SiteDocument>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectMilestone> ProjectMilestones => Set<ProjectMilestone>();
    public DbSet<ProjectAssignment> ProjectAssignments => Set<ProjectAssignment>();
    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();
    public DbSet<ModulePermission> ModulePermissions => Set<ModulePermission>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<VendorQuotation> VendorQuotations => Set<VendorQuotation>();
    public DbSet<VendorQuotationLine> VendorQuotationLines => Set<VendorQuotationLine>();
    public DbSet<VendorInvoice> VendorInvoices => Set<VendorInvoice>();
    public DbSet<VendorPayment> VendorPayments => Set<VendorPayment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Company>(e =>
        {
            e.ToTable("companies");
            e.HasKey(x => x.Id);
            e.Property(x => x.CompanyCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.HasIndex(x => x.CompanyCode).IsUnique();
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<CompanySettings>(e =>
        {
            e.ToTable("company_settings");
            e.HasKey(x => x.Id);
            e.Property(x => x.DisplayName).HasMaxLength(160).IsRequired();
            e.Property(x => x.LogoObjectKey).HasMaxLength(512);
            e.Property(x => x.TaxRegistrationNumber).HasMaxLength(40);
            e.Property(x => x.Address).HasMaxLength(500);
            e.Property(x => x.ContactPhone).HasMaxLength(24);
            e.Property(x => x.CurrencyCode).HasMaxLength(8).IsRequired();
            e.Property(x => x.DefaultRetentionPercent).HasPrecision(5, 2);
            e.Property(x => x.DefaultTdsPercent).HasPrecision(5, 2);
            e.HasIndex(x => x.CompanyId).IsUnique();
            e.HasOne(x => x.Company)
                .WithOne(c => c.Settings)
                .HasForeignKey<CompanySettings>(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });

        modelBuilder.Entity<AppUser>(e =>
        {
            e.ToTable("users");
            e.HasKey(x => x.Id);
            e.Property(x => x.FullName).HasMaxLength(120).IsRequired();
            e.Property(x => x.EmployeeCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Email).HasMaxLength(160);
            e.Property(x => x.Mobile).HasMaxLength(20);
            e.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(32);

            e.HasIndex(x => new { x.CompanyId, x.EmployeeCode }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.Email }).IsUnique().HasFilter("\"Email\" IS NOT NULL");
            e.HasIndex(x => new { x.CompanyId, x.Mobile }).IsUnique().HasFilter("\"Mobile\" IS NOT NULL");

            e.HasOne(x => x.Company)
                .WithMany()
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.ToTable("refresh_tokens");
            e.HasKey(x => x.Id);
            e.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            e.Property(x => x.ReplacedByTokenHash).HasMaxLength(128);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.UserId, x.FamilyId });

            e.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });

        modelBuilder.Entity<Site>(e =>
        {
            e.ToTable("sites");
            e.HasKey(x => x.Id);
            e.Property(x => x.SiteCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.ClientName).HasMaxLength(160);
            e.Property(x => x.ClientContactPhone).HasMaxLength(20);
            e.Property(x => x.Location).HasMaxLength(250);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.ApprovedBudget).HasPrecision(18, 2);

            e.HasIndex(x => new { x.CompanyId, x.SiteCode }).IsUnique();
            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<UserSiteAssignment>(e =>
        {
            e.ToTable("user_site_assignments");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.CompanyId, x.UserId, x.SiteId }).IsUnique();

            e.HasOne(x => x.User)
                .WithMany(u => u.SiteAssignments)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Site)
                .WithMany(s => s.UserAssignments)
                .HasForeignKey(x => x.SiteId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<BoqItem>(e =>
        {
            e.ToTable("boq_items");
            e.HasKey(x => x.Id);
            e.Property(x => x.ItemCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.CostHead).HasMaxLength(80).IsRequired();
            e.Property(x => x.Description).HasMaxLength(400).IsRequired();
            e.Property(x => x.Unit).HasMaxLength(24).IsRequired();
            e.Property(x => x.Quantity).HasPrecision(18, 3);
            e.Property(x => x.UnitRate).HasPrecision(18, 2);

            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.ItemCode }).IsUnique();
            e.HasOne(x => x.Site)
                .WithMany(s => s.BoqItems)
                .HasForeignKey(x => x.SiteId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<SiteDocument>(e =>
        {
            e.ToTable("site_documents");
            e.HasKey(x => x.Id);
            e.Property(x => x.FileName).HasMaxLength(255).IsRequired();
            e.Property(x => x.ContentType).HasMaxLength(128).IsRequired();
            e.Property(x => x.ObjectKey).HasMaxLength(512).IsRequired();
            e.Property(x => x.Category).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.UploadStatus).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.DrawingCode).HasMaxLength(64);
            e.Property(x => x.RevisionStatus).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.Notes).HasMaxLength(500);

            e.HasIndex(x => x.ObjectKey).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.DrawingCode, x.RevisionNumber });
            e.HasOne(x => x.Site)
                .WithMany(s => s.Documents)
                .HasForeignKey(x => x.SiteId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });
        ConfigurePhase2(modelBuilder);
        ConfigurePhase3(modelBuilder);
        ConfigurePhase4(modelBuilder);
        ConfigurePhase5(modelBuilder);
        ConfigurePhase6(modelBuilder);
        ConfigurePhase7(modelBuilder);
        ConfigurePhase8(modelBuilder);
        ConfigurePhase9(modelBuilder);
        ConfigureEquipmentPhase5(modelBuilder);
    }
    partial void ConfigurePhase2(ModelBuilder modelBuilder);
    partial void ConfigurePhase3(ModelBuilder modelBuilder);
    partial void ConfigurePhase4(ModelBuilder modelBuilder);
    partial void ConfigurePhase5(ModelBuilder modelBuilder);
    partial void ConfigurePhase6(ModelBuilder modelBuilder);
    partial void ConfigurePhase7(ModelBuilder modelBuilder);
    partial void ConfigurePhase8(ModelBuilder modelBuilder);
    partial void ConfigurePhase9(ModelBuilder modelBuilder);
}