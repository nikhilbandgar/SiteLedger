using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;

namespace SiteLedger.Api.Infrastructure;

public sealed partial class SiteLedgerDbContext
{
    public DbSet<Equipment> Equipments => Set<Equipment>();
    public DbSet<EquipmentDeployment> EquipmentDeployments => Set<EquipmentDeployment>();
    public DbSet<EquipmentUsageLog> EquipmentUsageLogs => Set<EquipmentUsageLog>();
    public DbSet<EquipmentMaintenanceLog> EquipmentMaintenanceLogs => Set<EquipmentMaintenanceLog>();

    private static void ConfigureEquipmentPhase5(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Equipment>(e =>
        {
            e.HasIndex(x => new { x.CompanyId, x.EquipmentCode }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.CurrentSiteId, x.Status });
            e.Property(x => x.EquipmentCode).HasMaxLength(40).IsRequired();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.Category).HasMaxLength(80).IsRequired();
            e.Property(x => x.MakeModel).HasMaxLength(120);
            e.Property(x => x.RegistrationNumber).HasMaxLength(60);
            e.Property(x => x.RentalVendorName).HasMaxLength(160);
            e.Property(x => x.Notes).HasMaxLength(1000);

            e.Property(x => x.PurchaseCost).HasPrecision(18, 2);
            e.Property(x => x.HourlyRate).HasPrecision(18, 2);
            e.Property(x => x.DailyRentalRate).HasPrecision(18, 2);
            e.Property(x => x.CurrentMeterHours).HasPrecision(12, 2);
            e.Property(x => x.NextServiceDueHours).HasPrecision(12, 2);

            e.HasOne(x => x.CurrentSite)
                .WithMany()
                .HasForeignKey(x => x.CurrentSiteId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<EquipmentDeployment>(e =>
        {
            e.HasIndex(x => new { x.CompanyId, x.EquipmentId, x.DeployedFrom });
            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.DeployedTo });
            e.Property(x => x.OperatorName).HasMaxLength(120);
            e.Property(x => x.DailyRateSnapshot).HasPrecision(18, 2);
            e.Property(x => x.Notes).HasMaxLength(500);

            e.HasOne(x => x.Equipment)
                .WithMany(eq => eq.Deployments)
                .HasForeignKey(x => x.EquipmentId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.Site)
                .WithMany()
                .HasForeignKey(x => x.SiteId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<EquipmentUsageLog>(e =>
        {
            e.HasIndex(x => new { x.CompanyId, x.SiteId, x.LogDate });
            e.HasIndex(x => new { x.CompanyId, x.EquipmentId, x.LogDate });
            e.Property(x => x.StartMeterHours).HasPrecision(12, 2);
            e.Property(x => x.EndMeterHours).HasPrecision(12, 2);
            e.Property(x => x.RunningHours).HasPrecision(10, 2);
            e.Property(x => x.IdleHours).HasPrecision(10, 2);
            e.Property(x => x.FuelLiters).HasPrecision(10, 2);
            e.Property(x => x.FuelRatePerLiter).HasPrecision(12, 2);
            e.Property(x => x.FuelCost).HasPrecision(18, 2);
            e.Property(x => x.UsageOrRentalCost).HasPrecision(18, 2);
            e.Property(x => x.OperatorName).HasMaxLength(120);
            e.Property(x => x.WorkDescription).HasMaxLength(500);

            e.HasOne(x => x.Equipment)
                .WithMany(eq => eq.UsageLogs)
                .HasForeignKey(x => x.EquipmentId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.Site)
                .WithMany()
                .HasForeignKey(x => x.SiteId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<EquipmentMaintenanceLog>(e =>
        {
            e.HasIndex(x => new { x.CompanyId, x.EquipmentId, x.ServiceDate });
            e.HasIndex(x => new { x.CompanyId, x.Status });
            e.Property(x => x.MeterHoursAtService).HasPrecision(12, 2);
            e.Property(x => x.NextDueHours).HasPrecision(12, 2);
            e.Property(x => x.Cost).HasPrecision(18, 2);
            e.Property(x => x.WorkshopOrVendor).HasMaxLength(160);
            e.Property(x => x.Description).HasMaxLength(600).IsRequired();

            e.HasOne(x => x.Equipment)
                .WithMany(eq => eq.MaintenanceLogs)
                .HasForeignKey(x => x.EquipmentId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.Site)
                .WithMany()
                .HasForeignKey(x => x.SiteId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }
}