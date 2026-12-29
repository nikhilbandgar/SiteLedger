using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;

namespace SiteLedger.Api.Infrastructure;

public sealed partial class SiteLedgerDbContext
{
    public DbSet<AuditCheckpoint> AuditCheckpoints => Set<AuditCheckpoint>();

    partial void ConfigurePhase5(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditCheckpoint>(e =>
        {
            e.ToTable("audit_checkpoints");
            e.HasKey(x => x.Id);
            e.Property(x => x.Scope).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.PreviousSealHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.ChainHash).HasMaxLength(64).IsRequired();

            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.Scope, x.SealedAtUtc });

            e.HasOne(x => x.Site)
                .WithMany()
                .HasForeignKey(x => x.SiteId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });
    }
}