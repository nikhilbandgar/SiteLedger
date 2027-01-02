namespace SiteLedger.Api.Domain;

public enum EquipmentOwnershipType
{
    Owned = 1,
    Rented = 2
}

public enum EquipmentStatus
{
    Available = 1,
    Deployed = 2,
    UnderMaintenance = 3,
    OutOfService = 4,
    Retired = 5
}

public enum EquipmentMaintenanceType
{
    Preventive = 1,
    Breakdown = 2,
    Inspection = 3,
    Calibration = 4
}

public enum EquipmentMaintenanceStatus
{
    Scheduled = 1,
    InProgress = 2,
    Completed = 3,
    Cancelled = 4
}

public sealed class Equipment : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }

    public string EquipmentCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string? MakeModel { get; set; }
    public string? RegistrationNumber { get; set; }

    public EquipmentOwnershipType OwnershipType { get; set; } = EquipmentOwnershipType.Owned;
    public Guid? RentalVendorId { get; set; }
    public string? RentalVendorName { get; set; }

    public DateOnly? PurchaseDate { get; set; }
    public decimal PurchaseCost { get; set; }
    public decimal HourlyRate { get; set; }
    public decimal DailyRentalRate { get; set; }

    public EquipmentStatus Status { get; set; } = EquipmentStatus.Available;
    public Guid? CurrentSiteId { get; set; }
    public decimal CurrentMeterHours { get; set; }

    public DateOnly? LastServiceDate { get; set; }
    public DateOnly? NextServiceDueDate { get; set; }
    public decimal? NextServiceDueHours { get; set; }

    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public Site? CurrentSite { get; set; }
    public ICollection<EquipmentDeployment> Deployments { get; set; } = new List<EquipmentDeployment>();
    public ICollection<EquipmentUsageLog> UsageLogs { get; set; } = new List<EquipmentUsageLog>();
    public ICollection<EquipmentMaintenanceLog> MaintenanceLogs { get; set; } = new List<EquipmentMaintenanceLog>();
}

public sealed class EquipmentDeployment : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }

    public Guid EquipmentId { get; set; }
    public Guid SiteId { get; set; }

    public DateOnly DeployedFrom { get; set; }
    public DateOnly? DeployedTo { get; set; }
    public string? OperatorName { get; set; }
    public decimal DailyRateSnapshot { get; set; }
    public string? Notes { get; set; }

    public Guid RecordedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public Equipment Equipment { get; set; } = null!;
    public Site Site { get; set; } = null!;
}

public sealed class EquipmentUsageLog : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }

    public Guid EquipmentId { get; set; }
    public Guid SiteId { get; set; }
    public DateOnly LogDate { get; set; }

    public decimal? StartMeterHours { get; set; }
    public decimal? EndMeterHours { get; set; }
    public decimal RunningHours { get; set; }
    public decimal IdleHours { get; set; }

    public decimal FuelLiters { get; set; }
    public decimal FuelRatePerLiter { get; set; }
    public decimal FuelCost { get; set; }
    public decimal UsageOrRentalCost { get; set; }

    public string? OperatorName { get; set; }
    public string? WorkDescription { get; set; }

    public Guid RecordedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public Equipment Equipment { get; set; } = null!;
    public Site Site { get; set; } = null!;
}

public sealed class EquipmentMaintenanceLog : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }

    public Guid EquipmentId { get; set; }
    public Guid? SiteId { get; set; }

    public EquipmentMaintenanceType MaintenanceType { get; set; } = EquipmentMaintenanceType.Preventive;
    public EquipmentMaintenanceStatus Status { get; set; } = EquipmentMaintenanceStatus.Scheduled;

    public DateOnly ServiceDate { get; set; }
    public DateOnly? CompletedDate { get; set; }
    public decimal MeterHoursAtService { get; set; }
    public DateOnly? NextDueDate { get; set; }
    public decimal? NextDueHours { get; set; }

    public string? WorkshopOrVendor { get; set; }
    public decimal Cost { get; set; }
    public string Description { get; set; } = string.Empty;

    public Guid RecordedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public Equipment Equipment { get; set; } = null!;
    public Site? Site { get; set; }
}