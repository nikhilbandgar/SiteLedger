namespace SiteLedger.Api.Domain;

public sealed class Contractor : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public required string ContractorCode { get; set; }
    public required string Name { get; set; }
    public required string TradeSpecialty { get; set; }
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? TaxRegistrationNumber { get; set; }
    public string? PanNumber { get; set; }
    public string? Address { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    public ICollection<WorkOrder> WorkOrders { get; set; } = [];
}

public sealed class WorkOrder : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public Guid ContractorId { get; set; }
    public required string WorkOrderNumber { get; set; }
    public required string ScopeSummary { get; set; }
    public WorkOrderStatus Status { get; set; } = WorkOrderStatus.Draft;
    public decimal RetentionPercent { get; set; } = 5.00m;
    public DateOnly? StartDate { get; set; }
    public DateOnly? TargetEndDate { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    public Site Site { get; set; } = null!;
    public Contractor Contractor { get; set; } = null!;
    public ICollection<WorkOrderLine> Lines { get; set; } = [];
}

public sealed class WorkOrderLine : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid WorkOrderId { get; set; }
    public Guid? BoqItemId { get; set; }
    public required string Description { get; set; }
    public required string Unit { get; set; }
    public decimal Quantity { get; set; }
    public decimal AgreedRate { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    public WorkOrder WorkOrder { get; set; } = null!;
    public BoqItem? BoqItem { get; set; }
}

public sealed class DailyProgressReport : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public DateOnly ReportDate { get; set; }
    public WeatherCondition Weather { get; set; } = WeatherCondition.Clear;
    public required string WorkSummary { get; set; }
    public string? ZoneOrFloor { get; set; }
    public decimal? ProgressPercentDelta { get; set; }
    public string? MachineryNotes { get; set; }
    public string? BlockersOrDelays { get; set; }
    public DprStatus Status { get; set; } = DprStatus.Draft;
    public Guid CreatedByUserId { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public Guid? VerifiedByUserId { get; set; }
    public DateTime? VerifiedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    public Site Site { get; set; } = null!;
    public ICollection<DprAttachment> Attachments { get; set; } = [];
}

public sealed class DprAttachment : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid DprId { get; set; }
    public Guid SiteDocumentId { get; set; }
    public DateTime AttachedAtUtc { get; set; } = DateTime.UtcNow;

    public DailyProgressReport Dpr { get; set; } = null!;
    public SiteDocument SiteDocument { get; set; } = null!;
}

public sealed class LabourMusterEntry : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public Guid ContractorId { get; set; }
    public DateOnly WorkDate { get; set; }
    public LabourTrade Trade { get; set; }
    public LabourSkillLevel SkillLevel { get; set; }
    public int WorkerCount { get; set; }
    public decimal DailyWageRate { get; set; }
    public decimal OvertimeHours { get; set; }
    public string? Remarks { get; set; }
    public Guid RecordedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    public Site Site { get; set; } = null!;
    public Contractor Contractor { get; set; } = null!;
}

public sealed class SnagItem : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public required string SnagNumber { get; set; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public string? ZoneOrFloor { get; set; }
    public SnagSeverity Severity { get; set; } = SnagSeverity.Medium;
    public SnagStatus Status { get; set; } = SnagStatus.Open;
    public Guid? AssignedContractorId { get; set; }
    public Guid? BeforeDocumentId { get; set; }
    public Guid? AfterDocumentId { get; set; }
    public DateOnly? TargetDate { get; set; }
    public string? ResolutionNotes { get; set; }
    public Guid RaisedByUserId { get; set; }
    public Guid? VerifiedByUserId { get; set; }
    public DateTime? RectifiedAtUtc { get; set; }
    public DateTime? VerifiedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    public Site Site { get; set; } = null!;
    public Contractor? AssignedContractor { get; set; }
    public SiteDocument? BeforeDocument { get; set; }
    public SiteDocument? AfterDocument { get; set; }
}