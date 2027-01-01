using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.DailyLogs;

public sealed record UpsertDprRequest(
    DateOnly ReportDate,
    WeatherCondition Weather,
    string WorkSummary,
    string? ZoneOrFloor,
    decimal? ProgressPercentDelta,
    string? MachineryNotes,
    string? BlockersOrDelays);

public sealed record AttachDprDocumentRequest(Guid SiteDocumentId);

public sealed class UpsertDprValidator : AbstractValidator<UpsertDprRequest>
{
    public UpsertDprValidator()
    {
        RuleFor(x => x.ReportDate).NotEmpty();
        RuleFor(x => x.Weather).IsInEnum();
        RuleFor(x => x.WorkSummary).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.ZoneOrFloor).MaximumLength(120);
        RuleFor(x => x.ProgressPercentDelta).InclusiveBetween(0m, 100m).When(x => x.ProgressPercentDelta.HasValue);
        RuleFor(x => x.MachineryNotes).MaximumLength(500);
        RuleFor(x => x.BlockersOrDelays).MaximumLength(1000);
    }
}

public static class DprEndpoints
{
    public static IEndpointRouteBuilder MapDprEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sites/{siteId:guid}/dprs")
            .WithTags("Daily Progress Reports")
            .RequireAuthorization();

        group.MapGet("/", async (
            Guid siteId,
            DateOnly? from,
            DateOnly? to,
            DprStatus? status,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var query = db.DailyProgressReports.AsNoTracking().Where(d => d.SiteId == siteId);
            if (from.HasValue) query = query.Where(d => d.ReportDate >= from.Value);
            if (to.HasValue) query = query.Where(d => d.ReportDate <= to.Value);
            if (status.HasValue) query = query.Where(d => d.Status == status.Value);

            var items = await query
                .OrderByDescending(d => d.ReportDate)
                .Take(90)
                .Select(d => new
                {
                    d.Id,
                    d.ReportDate,
                    weather = d.Weather.ToString(),
                    d.ZoneOrFloor,
                    d.WorkSummary,
                    d.ProgressPercentDelta,
                    status = d.Status.ToString(),
                    attachmentCount = d.Attachments.Count,
                    d.CreatedByUserId,
                    d.SubmittedAtUtc,
                    d.VerifiedByUserId,
                    d.VerifiedAtUtc
                })
                .ToListAsync(ct);

            return Results.Ok(items);
        });

        group.MapGet("/{dprId:guid}", async (
            Guid siteId,
            Guid dprId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var dpr = await db.DailyProgressReports.AsNoTracking()
                .Where(d => d.SiteId == siteId && d.Id == dprId)
                .Select(d => new
                {
                    d.Id,
                    d.SiteId,
                    d.ReportDate,
                    weather = d.Weather.ToString(),
                    d.WorkSummary,
                    d.ZoneOrFloor,
                    d.ProgressPercentDelta,
                    d.MachineryNotes,
                    d.BlockersOrDelays,
                    status = d.Status.ToString(),
                    d.CreatedByUserId,
                    d.SubmittedAtUtc,
                    d.VerifiedByUserId,
                    d.VerifiedAtUtc,
                    attachments = d.Attachments.Select(a => new
                    {
                        a.SiteDocumentId,
                        a.SiteDocument.FileName,
                        a.SiteDocument.ContentType,
                        category = a.SiteDocument.Category.ToString(),
                        a.AttachedAtUtc
                    }).ToList()
                })
                .FirstOrDefaultAsync(ct);

            if (dpr is null) return Results.NotFound();

            var musterRows = await db.LabourMusterEntries.AsNoTracking()
                .Where(m => m.SiteId == siteId && m.WorkDate == dpr.ReportDate)
                .Select(m => new
                {
                    m.Id,
                    contractorName = m.Contractor.Name,
                    trade = m.Trade.ToString(),
                    skillLevel = m.SkillLevel.ToString(),
                    m.WorkerCount,
                    m.DailyWageRate,
                    baseWageAmount = m.WorkerCount * m.DailyWageRate,
                    m.OvertimeHours
                })
                .ToListAsync(ct);

            return Results.Ok(new
            {
                dpr,
                labourSummary = new
                {
                    totalWorkers = musterRows.Sum(r => r.WorkerCount),
                    totalBaseWageAmount = musterRows.Sum(r => r.baseWageAmount),
                    totalOvertimeHours = musterRows.Sum(r => r.OvertimeHours),
                    entries = musterRows
                }
            });
        });

        group.MapPost("/", async (
            Guid siteId,
            UpsertDprRequest req,
            IValidator<UpsertDprRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var exists = await db.DailyProgressReports
                .IgnoreQueryFilters([FilterNames.SoftDelete])
                .AnyAsync(d => d.SiteId == siteId && d.ReportDate == req.ReportDate, ct);

            if (exists)
                return Results.Conflict(new { error = $"A DPR for {req.ReportDate:yyyy-MM-dd} already exists on this site." });

            var dpr = new DailyProgressReport
            {
                CompanyId = tenant.CompanyId!.Value,
                SiteId = siteId,
                ReportDate = req.ReportDate,
                Weather = req.Weather,
                WorkSummary = req.WorkSummary.Trim(),
                ZoneOrFloor = req.ZoneOrFloor?.Trim(),
                ProgressPercentDelta = req.ProgressPercentDelta,
                MachineryNotes = req.MachineryNotes?.Trim(),
                BlockersOrDelays = req.BlockersOrDelays?.Trim(),
                Status = DprStatus.Draft,
                CreatedByUserId = tenant.UserId!.Value
            };

            db.DailyProgressReports.Add(dpr);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/sites/{siteId}/dprs/{dpr.Id}", new
            {
                dpr.Id,
                dpr.ReportDate,
                status = dpr.Status.ToString()
            });
        }).RequireAuthorization(PolicyNames.FieldWrite);

        group.MapPut("/{dprId:guid}", async (
            Guid siteId,
            Guid dprId,
            UpsertDprRequest req,
            IValidator<UpsertDprRequest> validator,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var dpr = await db.DailyProgressReports
                .FirstOrDefaultAsync(d => d.SiteId == siteId && d.Id == dprId, ct);
            if (dpr is null) return Results.NotFound();

            if (dpr.Status != DprStatus.Draft)
                return Results.Conflict(new { error = "Only Draft DPRs can be edited." });

            dpr.Weather = req.Weather;
            dpr.WorkSummary = req.WorkSummary.Trim();
            dpr.ZoneOrFloor = req.ZoneOrFloor?.Trim();
            dpr.ProgressPercentDelta = req.ProgressPercentDelta;
            dpr.MachineryNotes = req.MachineryNotes?.Trim();
            dpr.BlockersOrDelays = req.BlockersOrDelays?.Trim();
            dpr.UpdatedAtUtc = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);
            return Results.Ok(new { dpr.Id, dpr.ReportDate, status = dpr.Status.ToString() });
        }).RequireAuthorization(PolicyNames.FieldWrite);

        group.MapPost("/{dprId:guid}/attachments", async (
            Guid siteId,
            Guid dprId,
            AttachDprDocumentRequest req,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var dpr = await db.DailyProgressReports
                .FirstOrDefaultAsync(d => d.SiteId == siteId && d.Id == dprId, ct);
            if (dpr is null) return Results.NotFound();

            if (dpr.Status != DprStatus.Draft)
                return Results.Conflict(new { error = "Photos can only be attached while the DPR is in Draft status." });

            var docValid = await db.SiteDocuments.AsNoTracking()
                .AnyAsync(d =>
                    d.Id == req.SiteDocumentId &&
                    d.SiteId == siteId &&
                    d.UploadStatus == DocumentUploadStatus.Uploaded, ct);

            if (!docValid)
                return Results.BadRequest(new { error = "Uploaded document not found on this site." });

            var alreadyAttached = await db.DprAttachments
                .AnyAsync(a => a.DprId == dprId && a.SiteDocumentId == req.SiteDocumentId, ct);
            if (alreadyAttached)
                return Results.Conflict(new { error = "Document is already attached to this DPR." });

            db.DprAttachments.Add(new DprAttachment
            {
                CompanyId = tenant.CompanyId!.Value,
                DprId = dprId,
                SiteDocumentId = req.SiteDocumentId
            });
            await db.SaveChangesAsync(ct);

            return Results.Ok(new { dprId, req.SiteDocumentId });
        }).RequireAuthorization(PolicyNames.FieldWrite);

        group.MapPost("/{dprId:guid}/submit", async (
            Guid siteId,
            Guid dprId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var dpr = await db.DailyProgressReports
                .FirstOrDefaultAsync(d => d.SiteId == siteId && d.Id == dprId, ct);
            if (dpr is null) return Results.NotFound();

            if (dpr.Status != DprStatus.Draft)
                return Results.Conflict(new { error = $"DPR is already {dpr.Status}." });

            dpr.Status = DprStatus.Submitted;
            dpr.SubmittedAtUtc = DateTime.UtcNow;
            dpr.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            return Results.Ok(new { dpr.Id, status = dpr.Status.ToString(), dpr.SubmittedAtUtc });
        }).RequireAuthorization(PolicyNames.FieldWrite);

        // Maker-Checker: creator cannot verify their own DPR
        group.MapPost("/{dprId:guid}/verify", async (
            Guid siteId,
            Guid dprId,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var dpr = await db.DailyProgressReports
                .FirstOrDefaultAsync(d => d.SiteId == siteId && d.Id == dprId, ct);
            if (dpr is null) return Results.NotFound();

            if (dpr.Status != DprStatus.Submitted)
                return Results.Conflict(new { error = "Only Submitted DPRs can be verified." });

            if (dpr.CreatedByUserId == tenant.UserId && tenant.Role != UserRole.Owner)
                return Results.Conflict(new { error = "Maker-Checker violation: you cannot verify a DPR you created." });


            dpr.Status = DprStatus.Verified;
            dpr.VerifiedByUserId = tenant.UserId;
            dpr.VerifiedAtUtc = DateTime.UtcNow;
            dpr.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            return Results.Ok(new { dpr.Id, status = dpr.Status.ToString(), dpr.VerifiedAtUtc });
        }).RequireAuthorization(PolicyNames.Management);

        return app;
    }
}