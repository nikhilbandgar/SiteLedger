namespace SiteLedger.Api.Domain;

public interface ITenantEntity
{
    Guid CompanyId { get; set; }
}

public interface ISoftDeletable
{
    bool IsDeleted { get; set; }
    DateTime? DeletedAtUtc { get; set; }
}

public sealed class Company : ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string CompanyCode { get; set; }
    public required string Name { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    public CompanySettings? Settings { get; set; }
}

public sealed class CompanySettings : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public required string DisplayName { get; set; }
    public string? LogoObjectKey { get; set; }
    public string? TaxRegistrationNumber { get; set; }
    public string? Address { get; set; }
    public string? ContactPhone { get; set; }
    public string CurrencyCode { get; set; } = "INR";
    public decimal DefaultRetentionPercent { get; set; } = 5.00m;
    public decimal DefaultTdsPercent { get; set; } = 1.00m;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public Company Company { get; set; } = null!;
}

public sealed class AppUser : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public required string FullName { get; set; }
    public required string EmployeeCode { get; set; }
    public string? Email { get; set; }
    public string? Mobile { get; set; }
    public required string PasswordHash { get; set; }
    public UserRole Role { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    public Company Company { get; set; } = null!;
    public ICollection<UserSiteAssignment> SiteAssignments { get; set; } = [];
}

public sealed class RefreshToken : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid UserId { get; set; }
    public Guid FamilyId { get; set; }
    public required string TokenHash { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? RevokedAtUtc { get; set; }
    public string? ReplacedByTokenHash { get; set; }

    public AppUser User { get; set; } = null!;
}

public sealed class Site : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public required string SiteCode { get; set; }
    public required string Name { get; set; }
    public string? ClientName { get; set; }
    public string? Location { get; set; }
    public SiteStatus Status { get; set; } = SiteStatus.Active;
    public decimal ApprovedBudget { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? TargetEndDate { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    public ICollection<UserSiteAssignment> UserAssignments { get; set; } = [];
    public ICollection<BoqItem> BoqItems { get; set; } = [];
    public ICollection<SiteDocument> Documents { get; set; } = [];
    public string? ClientContactPhone { get; set; }
    public Guid? ProjectId { get; set; }
    public Project? Project { get; set; }
}

public sealed class UserSiteAssignment : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid UserId { get; set; }
    public Guid SiteId { get; set; }
    public Guid AssignedByUserId { get; set; }
    public DateTime AssignedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    public AppUser User { get; set; } = null!;
    public Site Site { get; set; } = null!;
}

public sealed class BoqItem : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public required string ItemCode { get; set; }
    public required string CostHead { get; set; }
    public required string Description { get; set; }
    public required string Unit { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitRate { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    public Site Site { get; set; } = null!;
}

public sealed class SiteDocument : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public required string FileName { get; set; }
    public required string ContentType { get; set; }
    public required string ObjectKey { get; set; }
    public long SizeBytes { get; set; }
    public DocumentCategory Category { get; set; }
    public DocumentUploadStatus UploadStatus { get; set; } = DocumentUploadStatus.PendingUpload;
    public string? DrawingCode { get; set; }
    public int? RevisionNumber { get; set; }
    public DrawingRevisionStatus? RevisionStatus { get; set; }
    public string? Notes { get; set; }
    public Guid UploadedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UploadedAtUtc { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    public Site Site { get; set; } = null!;
}