using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Muster;

public sealed record UpsertMusterEntryRequest(
    Guid ContractorId,
    DateOnly WorkDate,
    LabourTrade Trade,
    LabourSkillLevel SkillLevel,
    int WorkerCount,
    decimal DailyWageRate,
    decimal OvertimeHours = 0m,
    string? Remarks = null);

public sealed class UpsertMusterValidator : AbstractValidator<UpsertMusterEntryRequest>
{
    public UpsertMusterValidator()
    {
        RuleFor(x => x.ContractorId).NotEmpty();
        RuleFor(x => x.WorkDate).NotEmpty();
        RuleFor(x => x.Trade).IsInEnum();
        RuleFor(x => x.SkillLevel).IsInEnum();
        RuleFor(x => x.WorkerCount).InclusiveBetween(1, 1000);
        RuleFor(x => x.DailyWageRate).GreaterThanOrEqualTo(0);
        RuleFor(x => x.OvertimeHours).InclusiveBetween(0m, 2000m);
        RuleFor(x => x.Remarks).MaximumLength(300);
    }
}

public static class LabourMusterEndpoints
{
    public static IEndpointRouteBuilder MapLabourMusterEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sites/{siteId:guid}/muster")
            .WithTags("Labour Muster")
            .RequireAuthorization();

        group.MapGet("/", async (
            Guid siteId,
            DateOnly? from,
            DateOnly? to,
            Guid? contractorId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var query = db.LabourMusterEntries.AsNoTracking().Where(m => m.SiteId == siteId);
            if (from.HasValue) query = query.Where(m => m.WorkDate >= from.Value);
            if (to.HasValue) query = query.Where(m => m.WorkDate <= to.Value);
            if (contractorId.HasValue) query = query.Where(m => m.ContractorId == contractorId.Value);

            var rows = await query
                .OrderByDescending(m => m.WorkDate)
                .ThenBy(m => m.Contractor.Name)
                .ThenBy(m => m.Trade)
                .Select(m => new
                {
                    m.Id,
                    m.WorkDate,
                    m.ContractorId,
                    contractorName = m.Contractor.Name,
                    trade = m.Trade.ToString(),
                    skillLevel = m.SkillLevel.ToString(),
                    m.WorkerCount,
                    m.DailyWageRate,
                    baseWageAmount = m.WorkerCount * m.DailyWageRate,
                    m.OvertimeHours,
                    m.Remarks
                })
                .ToListAsync(ct);

            var byTrade = rows
                .GroupBy(r => r.trade)
                .Select(g => new
                {
                    trade = g.Key,
                    manDays = g.Sum(x => x.WorkerCount),
                    baseWageAmount = g.Sum(x => x.baseWageAmount),
                    overtimeHours = g.Sum(x => x.OvertimeHours)
                })
                .OrderByDescending(x => x.manDays)
                .ToList();

            var byContractor = rows
                .GroupBy(r => new { r.ContractorId, r.contractorName })
                .Select(g => new
                {
                    contractorId = g.Key.ContractorId,
                    contractorName = g.Key.contractorName,
                    manDays = g.Sum(x => x.WorkerCount),
                    baseWageAmount = g.Sum(x => x.baseWageAmount),
                    overtimeHours = g.Sum(x => x.OvertimeHours)
                })
                .OrderByDescending(x => x.baseWageAmount)
                .ToList();

            return Results.Ok(new
            {
                siteId,
                totalManDays = rows.Sum(r => r.WorkerCount),
                totalBaseWageAmount = rows.Sum(r => r.baseWageAmount),
                totalOvertimeHours = rows.Sum(r => r.OvertimeHours),
                byTrade,
                byContractor,
                entries = rows
            });
        });

        // Idempotent upsert keyed by (Site, Contractor, Date, Trade, SkillLevel)
        group.MapPut("/", async (
            Guid siteId,
            UpsertMusterEntryRequest req,
            IValidator<UpsertMusterEntryRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var contractorExists = await db.Contractors.AsNoTracking()
                .AnyAsync(c => c.Id == req.ContractorId && c.IsActive, ct);
            if (!contractorExists)
                return Results.BadRequest(new { error = "Active contractor not found." });

            var entry = await db.LabourMusterEntries
                .IgnoreQueryFilters([FilterNames.SoftDelete])
                .FirstOrDefaultAsync(m =>
                    m.SiteId == siteId &&
                    m.ContractorId == req.ContractorId &&
                    m.WorkDate == req.WorkDate &&
                    m.Trade == req.Trade &&
                    m.SkillLevel == req.SkillLevel, ct);

            if (entry is not null)
            {
                entry.WorkerCount = req.WorkerCount;
                entry.DailyWageRate = req.DailyWageRate;
                entry.OvertimeHours = req.OvertimeHours;
                entry.Remarks = req.Remarks?.Trim();
                entry.RecordedByUserId = tenant.UserId!.Value;
                entry.IsDeleted = false;
                entry.DeletedAtUtc = null;
                entry.UpdatedAtUtc = DateTime.UtcNow;
            }
            else
            {
                entry = new LabourMusterEntry
                {
                    CompanyId = tenant.CompanyId!.Value,
                    SiteId = siteId,
                    ContractorId = req.ContractorId,
                    WorkDate = req.WorkDate,
                    Trade = req.Trade,
                    SkillLevel = req.SkillLevel,
                    WorkerCount = req.WorkerCount,
                    DailyWageRate = req.DailyWageRate,
                    OvertimeHours = req.OvertimeHours,
                    Remarks = req.Remarks?.Trim(),
                    RecordedByUserId = tenant.UserId!.Value
                };
                db.LabourMusterEntries.Add(entry);
            }

            await db.SaveChangesAsync(ct);

            return Results.Ok(new
            {
                entry.Id,
                entry.WorkDate,
                trade = entry.Trade.ToString(),
                skillLevel = entry.SkillLevel.ToString(),
                entry.WorkerCount,
                baseWageAmount = entry.WorkerCount * entry.DailyWageRate,
                entry.OvertimeHours
            });
        }).RequireAuthorization(PolicyNames.FieldWrite);

        group.MapDelete("/{entryId:guid}", async (
            Guid siteId,
            Guid entryId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var entry = await db.LabourMusterEntries
                .FirstOrDefaultAsync(m => m.SiteId == siteId && m.Id == entryId, ct);
            if (entry is null) return Results.NotFound();

            entry.IsDeleted = true;
            entry.DeletedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization(PolicyNames.FieldWrite);

        return app;
    }
}