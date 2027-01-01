using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;

namespace SiteLedger.Api.Infrastructure;

public sealed partial class SiteLedgerDbContext
{
    partial void ConfigurePhase6(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Project>(e =>
        {
            e.ToTable("projects");
            e.HasKey(x => x.Id);
            e.Property(x => x.ProjectCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.ClientName).HasMaxLength(160);
            e.Property(x => x.ClientContactPhone).HasMaxLength(20);
            e.Property(x => x.ClientEmail).HasMaxLength(160);
            e.Property(x => x.Location).HasMaxLength(200);
            e.Property(x => x.Address).HasMaxLength(400);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.ApprovedBudget).HasPrecision(18, 2);
            e.Property(x => x.CompletionPercent).HasPrecision(5, 2);

            e.HasIndex(x => new { x.CompanyId, x.ProjectCode }).IsUnique();
            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<ProjectMilestone>(e =>
        {
            e.ToTable("project_milestones");
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.WeightPercent).HasPrecision(5, 2);
            e.Property(x => x.CompletionPercent).HasPrecision(5, 2);

            e.HasOne(x => x.Project)
                .WithMany(p => p.Milestones)
                .HasForeignKey(x => x.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<ProjectAssignment>(e =>
        {
            e.ToTable("project_assignments");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.CompanyId, x.ProjectId, x.UserId }).IsUnique();

            e.HasOne(x => x.Project)
                .WithMany(p => p.Assignments)
                .HasForeignKey(x => x.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<ExpenseCategory>(e =>
        {
            e.ToTable("expense_categories");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Description).HasMaxLength(300);

            e.HasIndex(x => new { x.CompanyId, x.Name })
                .IsUnique()
                .HasFilter("\"IsDeleted\" = false");

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<ModulePermission>(e =>
        {
            e.ToTable("module_permissions");
            e.HasKey(x => x.Id);
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.ModuleKey).HasMaxLength(50).IsRequired();

            e.HasIndex(x => new { x.CompanyId, x.Role, x.ModuleKey }).IsUnique();
            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });

        modelBuilder.Entity<Site>(e =>
        {
            e.HasOne(x => x.Project)
                .WithMany(p => p.Sites)
                .HasForeignKey(x => x.ProjectId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }
}