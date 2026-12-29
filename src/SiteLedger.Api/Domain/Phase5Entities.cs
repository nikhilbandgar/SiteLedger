namespace SiteLedger.Api.Domain;

public sealed class AuditCheckpoint : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid SiteId { get; set; }
    public AuditScope Scope { get; set; }
    public int EntryCount { get; set; }
    public Guid LastEntryId { get; set; }
    public required string PreviousSealHash { get; set; }
    public required string ChainHash { get; set; }
    public Guid SealedByUserId { get; set; }
    public DateTime SealedAtUtc { get; set; } = DateTime.UtcNow;

    public Site Site { get; set; } = null!;
}