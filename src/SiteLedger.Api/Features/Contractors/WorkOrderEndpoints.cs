using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Contractors;

public sealed record WorkOrderLineInput(
    Guid? BoqItemId,
    string Description,
    string Unit,
    decimal Quantity,
    decimal AgreedRate);

public sealed record CreateWorkOrderRequest(
    Guid ContractorId,
    string WorkOrderNumber,
    string ScopeSummary,
    decimal? RetentionPercent,
    DateOnly? StartDate,
    DateOnly? TargetEndDate,
    List<WorkOrderLineInput> Lines);

public sealed record UpdateWorkOrderStatusRequest(WorkOrderStatus Status);

public sealed class CreateWorkOrderValidator : AbstractValidator<CreateWorkOrderRequest>
{
    public CreateWorkOrderValidator()
    {
        RuleFor(x => x.ContractorId).NotEmpty();
        RuleFor(x => x.WorkOrderNumber).NotEmpty().MaximumLength(40);
        RuleFor(x => x.ScopeSummary).NotEmpty().MaximumLength(500);
        RuleFor(x => x.RetentionPercent).InclusiveBetween(0m, 25m).When(x => x.RetentionPercent.HasValue);
        RuleFor(x => x.TargetEndDate)
            .GreaterThanOrEqualTo(x => x.StartDate)
            .When(x => x.StartDate.HasValue && x.TargetEndDate.HasValue);
        RuleFor(x => x.Lines).NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.Description).NotEmpty().MaximumLength(400);
            line.RuleFor(l => l.Unit).NotEmpty().MaximumLength(24);
            line.RuleFor(l => l.Quantity).GreaterThan(0);
            line.RuleFor(l => l.AgreedRate).GreaterThanOrEqualTo(0);
        });
    }
}

public sealed class WorkOrderLineValidator : AbstractValidator<WorkOrderLineInput>
{
    public WorkOrderLineValidator()
    {
        RuleFor(l => l.Description).NotEmpty().MaximumLength(400);
        RuleFor(l => l.Unit).NotEmpty().MaximumLength(24);
        RuleFor(l => l.Quantity).GreaterThan(0);
        RuleFor(l => l.AgreedRate).GreaterThanOrEqualTo(0);
    }
}

public static class WorkOrderEndpoints
{
    private static readonly Dictionary<WorkOrderStatus, WorkOrderStatus[]> AllowedTransitions = new()
    {
        [WorkOrderStatus.Draft] = [WorkOrderStatus.Active, WorkOrderStatus.Terminated],
        [WorkOrderStatus.Active] = [WorkOrderStatus.Completed, WorkOrderStatus.Terminated],
        [WorkOrderStatus.Completed] = [],
        [WorkOrderStatus.Terminated] = []
    };

    public static IEndpointRouteBuilder MapWorkOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sites/{siteId:guid}/work-orders")
            .WithTags("Work Orders")
            .RequireAuthorization();

        group.MapGet("/", async (
            Guid siteId,
            Guid? contractorId,
            WorkOrderStatus? status,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var query = db.WorkOrders.AsNoTracking().Where(w => w.SiteId == siteId);
            if (contractorId.HasValue) query = query.Where(w => w.ContractorId == contractorId.Value);
            if (status.HasValue) query = query.Where(w => w.Status == status.Value);

            var items = await query
                .OrderByDescending(w => w.CreatedAtUtc)
                .Select(w => new
                {
                    w.Id,
                    w.WorkOrderNumber,
                    w.ContractorId,
                    contractorName = w.Contractor.Name,
                    w.ScopeSummary,
                    status = w.Status.ToString(),
                    w.RetentionPercent,
                    w.StartDate,
                    w.TargetEndDate,
                    lineCount = w.Lines.Count,
                    totalContractValue = w.Lines.Sum(l => (decimal?)(l.Quantity * l.AgreedRate)) ?? 0m
                })
                .ToListAsync(ct);

            return Results.Ok(items);
        });

        group.MapGet("/{workOrderId:guid}", async (
            Guid siteId,
            Guid workOrderId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var wo = await db.WorkOrders.AsNoTracking()
                .Where(w => w.SiteId == siteId && w.Id == workOrderId)
                .Select(w => new
                {
                    w.Id,
                    w.SiteId,
                    w.WorkOrderNumber,
                    w.ContractorId,
                    contractorCode = w.Contractor.ContractorCode,
                    contractorName = w.Contractor.Name,
                    w.ScopeSummary,
                    status = w.Status.ToString(),
                    w.RetentionPercent,
                    w.StartDate,
                    w.TargetEndDate,
                    totalContractValue = w.Lines.Sum(l => (decimal?)(l.Quantity * l.AgreedRate)) ?? 0m,
                    lines = w.Lines.Select(l => new
                    {
                        l.Id,
                        l.BoqItemId,
                        boqItemCode = l.BoqItem != null ? l.BoqItem.ItemCode : null,
                        l.Description,
                        l.Unit,
                        l.Quantity,
                        l.AgreedRate,
                        lineAmount = l.Quantity * l.AgreedRate
                    })
                })
                .FirstOrDefaultAsync(ct);

            return wo is null ? Results.NotFound() : Results.Ok(wo);
        });

        group.MapPost("/", async (
            Guid siteId,
            CreateWorkOrderRequest req,
            IValidator<CreateWorkOrderRequest> validator,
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

            var woNumber = req.WorkOrderNumber.Trim().ToUpperInvariant();
            if (await db.WorkOrders.IgnoreQueryFilters([FilterNames.SoftDelete])
                .AnyAsync(w => w.WorkOrderNumber == woNumber, ct))
            {
                return Results.Conflict(new { error = $"Work order '{woNumber}' already exists." });
            }

            var requestedBoqIds = req.Lines
                .Where(l => l.BoqItemId.HasValue)
                .Select(l => l.BoqItemId!.Value)
                .Distinct()
                .ToList();

            if (requestedBoqIds.Count > 0)
            {
                var validCount = await db.BoqItems.AsNoTracking()
                    .CountAsync(b => b.SiteId == siteId && requestedBoqIds.Contains(b.Id), ct);
                if (validCount != requestedBoqIds.Count)
                    return Results.BadRequest(new { error = "One or more BoqItemId values do not belong to this site." });
            }

            var retention = req.RetentionPercent ?? await db.CompanySettings.AsNoTracking()
                .Select(s => (decimal?)s.DefaultRetentionPercent)
                .FirstOrDefaultAsync(ct) ?? 5.00m;

            var wo = new WorkOrder
            {
                CompanyId = tenant.CompanyId!.Value,
                SiteId = siteId,
                ContractorId = req.ContractorId,
                WorkOrderNumber = woNumber,
                ScopeSummary = req.ScopeSummary.Trim(),
                Status = WorkOrderStatus.Draft,
                RetentionPercent = retention,
                StartDate = req.StartDate,
                TargetEndDate = req.TargetEndDate,
                CreatedByUserId = tenant.UserId!.Value,
                Lines = req.Lines.Select(l => new WorkOrderLine
                {
                    CompanyId = tenant.CompanyId!.Value,
                    BoqItemId = l.BoqItemId,
                    Description = l.Description.Trim(),
                    Unit = l.Unit.Trim(),
                    Quantity = l.Quantity,
                    AgreedRate = l.AgreedRate
                }).ToList()
            };

            db.WorkOrders.Add(wo);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/sites/{siteId}/work-orders/{wo.Id}", new
            {
                wo.Id,
                wo.WorkOrderNumber,
                status = wo.Status.ToString(),
                totalContractValue = wo.Lines.Sum(l => l.Quantity * l.AgreedRate)
            });
        }).RequireAuthorization(PolicyNames.Management);

        group.MapPost("/{workOrderId:guid}/lines", async (
            Guid siteId,
            Guid workOrderId,
            WorkOrderLineInput req,
            IValidator<WorkOrderLineInput> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var wo = await db.WorkOrders.FirstOrDefaultAsync(w => w.SiteId == siteId && w.Id == workOrderId, ct);
            if (wo is null) return Results.NotFound();

            if (wo.Status != WorkOrderStatus.Draft)
                return Results.Conflict(new { error = "Lines can only be added while the work order is in Draft status." });

            if (req.BoqItemId.HasValue &&
                !await db.BoqItems.AsNoTracking().AnyAsync(b => b.SiteId == siteId && b.Id == req.BoqItemId.Value, ct))
            {
                return Results.BadRequest(new { error = "BoqItemId does not belong to this site." });
            }

            var line = new WorkOrderLine
            {
                CompanyId = tenant.CompanyId!.Value,
                WorkOrderId = wo.Id,
                BoqItemId = req.BoqItemId,
                Description = req.Description.Trim(),
                Unit = req.Unit.Trim(),
                Quantity = req.Quantity,
                AgreedRate = req.AgreedRate
            };

            db.WorkOrderLines.Add(line);
            wo.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/sites/{siteId}/work-orders/{wo.Id}", new
            {
                line.Id,
                line.Description,
                lineAmount = line.Quantity * line.AgreedRate
            });
        }).RequireAuthorization(PolicyNames.Management);

        group.MapPatch("/{workOrderId:guid}/status", async (
            Guid siteId,
            Guid workOrderId,
            UpdateWorkOrderStatusRequest req,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var wo = await db.WorkOrders.FirstOrDefaultAsync(w => w.SiteId == siteId && w.Id == workOrderId, ct);
            if (wo is null) return Results.NotFound();

            if (!AllowedTransitions.TryGetValue(wo.Status, out var next) || !next.Contains(req.Status))
                return Results.Conflict(new { error = $"Cannot transition work order from {wo.Status} to {req.Status}." });

            wo.Status = req.Status;
            wo.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            return Results.Ok(new { wo.Id, wo.WorkOrderNumber, status = wo.Status.ToString() });
        }).RequireAuthorization(PolicyNames.Management);

        return app;
    }
}