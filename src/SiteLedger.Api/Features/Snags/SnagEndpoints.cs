using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Snags;

public sealed record CreateSnagRequest(
    string Title,
    string Description,
    string? ZoneOrFloor,
    SnagSeverity Severity,
    Guid? AssignedContractorId = null,
    Guid? BeforeDocumentId = null,
    DateOnly? TargetDate = null);

public sealed record AssignSnagRequest(Guid ContractorId, DateOnly? TargetDate = null);
public sealed record RectifySnagRequest(string? ResolutionNotes, Guid? AfterDocumentId = null);
public sealed record ReopenSnagRequest(string Reason);

public sealed class CreateSnagValidator : AbstractValidator<CreateSnagRequest>
{
    public CreateSnagValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.ZoneOrFloor).MaximumLength(120);
        RuleFor(x => x.Severity).IsInEnum();
    }
}

public static class SnagEndpoints
{
    public static IEndpointRouteBuilder MapSnagEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sites/{siteId:guid}/snags")
            .WithTags("Snag List")
            .RequireAuthorization();

        group.MapGet("/", async (
            Guid siteId,
            SnagStatus? status,
            SnagSeverity? severity,
            Guid? contractorId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var query = db.SnagItems.AsNoTracking().Where(s => s.SiteId == siteId);
            if (status.HasValue) query = query.Where(s => s.Status == status.Value);
            if (severity.HasValue) query = query.Where(s => s.Severity == severity.Value);
            if (contractorId.HasValue) query = query.Where(s => s.AssignedContractorId == contractorId.Value);

            var items = await query
                .OrderByDescending(s => s.Severity)
                .ThenByDescending(s => s.CreatedAtUtc)
                .Select(s => new
                {
                    s.Id,
                    s.SnagNumber,
                    s.Title,
                    s.Description,
                    s.ZoneOrFloor,
                    severity = s.Severity.ToString(),
                    status = s.Status.ToString(),
                    s.AssignedContractorId,
                    assignedContractorName = s.AssignedContractor != null ? s.AssignedContractor.Name : null,
                    s.BeforeDocumentId,
                    s.AfterDocumentId,
                    s.TargetDate,
                    s.ResolutionNotes,
                    s.CreatedAtUtc,
                    s.RectifiedAtUtc,
                    s.VerifiedAtUtc
                })
                .ToListAsync(ct);

            return Results.Ok(items);
        });

        group.MapPost("/", async (
            Guid siteId,
            CreateSnagRequest req,
            IValidator<CreateSnagRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            if (req.AssignedContractorId.HasValue &&
                !await db.Contractors.AsNoTracking().AnyAsync(c => c.Id == req.AssignedContractorId.Value && c.IsActive, ct))
            {
                return Results.BadRequest(new { error = "Assigned contractor not found." });
            }

            if (req.BeforeDocumentId.HasValue &&
                !await db.SiteDocuments.AsNoTracking().AnyAsync(d =>
                    d.Id == req.BeforeDocumentId.Value &&
                    d.SiteId == siteId &&
                    d.UploadStatus == DocumentUploadStatus.Uploaded, ct))
            {
                return Results.BadRequest(new { error = "Uploaded before-photo document not found on this site." });
            }

            var existingCount = await db.SnagItems
                .IgnoreQueryFilters([FilterNames.SoftDelete])
                .CountAsync(s => s.SiteId == siteId, ct);

            var snag = new SnagItem
            {
                CompanyId = tenant.CompanyId!.Value,
                SiteId = siteId,
                SnagNumber = $"SNG-{existingCount + 1:D3}",
                Title = req.Title.Trim(),
                Description = req.Description.Trim(),
                ZoneOrFloor = req.ZoneOrFloor?.Trim(),
                Severity = req.Severity,
                Status = req.AssignedContractorId.HasValue ? SnagStatus.Assigned : SnagStatus.Open,
                AssignedContractorId = req.AssignedContractorId,
                BeforeDocumentId = req.BeforeDocumentId,
                TargetDate = req.TargetDate,
                RaisedByUserId = tenant.UserId!.Value
            };

            db.SnagItems.Add(snag);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/sites/{siteId}/snags/{snag.Id}", new
            {
                snag.Id,
                snag.SnagNumber,
                status = snag.Status.ToString(),
                severity = snag.Severity.ToString()
            });
        }).RequireAuthorization(PolicyNames.FieldWrite);

        group.MapPatch("/{snagId:guid}/assign", async (
            Guid siteId,
            Guid snagId,
            AssignSnagRequest req,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var snag = await db.SnagItems.FirstOrDefaultAsync(s => s.SiteId == siteId && s.Id == snagId, ct);
            if (snag is null) return Results.NotFound();

            if (snag.Status is not (SnagStatus.Open or SnagStatus.Assigned or SnagStatus.Reopened))
                return Results.Conflict(new { error = $"Cannot assign a snag in {snag.Status} status." });

            if (!await db.Contractors.AsNoTracking().AnyAsync(c => c.Id == req.ContractorId && c.IsActive, ct))
                return Results.BadRequest(new { error = "Active contractor not found." });

            snag.AssignedContractorId = req.ContractorId;
            if (req.TargetDate.HasValue) snag.TargetDate = req.TargetDate;
            snag.Status = SnagStatus.Assigned;
            snag.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            return Results.Ok(new { snag.Id, snag.SnagNumber, status = snag.Status.ToString() });
        }).RequireAuthorization(PolicyNames.Management);

        group.MapPatch("/{snagId:guid}/rectify", async (
            Guid siteId,
            Guid snagId,
            RectifySnagRequest req,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var snag = await db.SnagItems.FirstOrDefaultAsync(s => s.SiteId == siteId && s.Id == snagId, ct);
            if (snag is null) return Results.NotFound();

            if (snag.Status is not (SnagStatus.Open or SnagStatus.Assigned or SnagStatus.Reopened))
                return Results.Conflict(new { error = $"Cannot mark a snag as rectified from {snag.Status} status." });

            if (req.AfterDocumentId.HasValue &&
                !await db.SiteDocuments.AsNoTracking().AnyAsync(d =>
                    d.Id == req.AfterDocumentId.Value &&
                    d.SiteId == siteId &&
                    d.UploadStatus == DocumentUploadStatus.Uploaded, ct))
            {
                return Results.BadRequest(new { error = "Uploaded after-photo document not found on this site." });
            }

            snag.AfterDocumentId = req.AfterDocumentId ?? snag.AfterDocumentId;
            snag.ResolutionNotes = req.ResolutionNotes?.Trim();
            snag.Status = SnagStatus.Rectified;
            snag.RectifiedAtUtc = DateTime.UtcNow;
            snag.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            return Results.Ok(new { snag.Id, snag.SnagNumber, status = snag.Status.ToString() });
        }).RequireAuthorization(PolicyNames.FieldWrite);

        group.MapPatch("/{snagId:guid}/verify", async (
            Guid siteId,
            Guid snagId,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var snag = await db.SnagItems.FirstOrDefaultAsync(s => s.SiteId == siteId && s.Id == snagId, ct);
            if (snag is null) return Results.NotFound();

            if (snag.Status != SnagStatus.Rectified)
                return Results.Conflict(new { error = "Only Rectified snags can be verified." });

            snag.Status = SnagStatus.Verified;
            snag.VerifiedByUserId = tenant.UserId;
            snag.VerifiedAtUtc = DateTime.UtcNow;
            snag.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            return Results.Ok(new { snag.Id, snag.SnagNumber, status = snag.Status.ToString() });
        }).RequireAuthorization(PolicyNames.Management);

        group.MapPatch("/{snagId:guid}/reopen", async (
            Guid siteId,
            Guid snagId,
            ReopenSnagRequest req,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var snag = await db.SnagItems.FirstOrDefaultAsync(s => s.SiteId == siteId && s.Id == snagId, ct);
            if (snag is null) return Results.NotFound();

            if (snag.Status is not (SnagStatus.Rectified or SnagStatus.Verified))
                return Results.Conflict(new { error = "Only Rectified or Verified snags can be reopened." });

            snag.Status = SnagStatus.Reopened;
            snag.VerifiedAtUtc = null;
            snag.VerifiedByUserId = null;
            if (!string.IsNullOrWhiteSpace(req.Reason))
                snag.ResolutionNotes = $"Reopened: {req.Reason.Trim()}";
            snag.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            return Results.Ok(new { snag.Id, snag.SnagNumber, status = snag.Status.ToString() });
        }).RequireAuthorization(PolicyNames.Management);

        return app;
    }
}