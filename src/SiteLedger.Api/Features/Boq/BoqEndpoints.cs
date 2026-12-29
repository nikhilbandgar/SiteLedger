using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Boq;

public sealed record UpsertBoqItemRequest(
    string ItemCode,
    string CostHead,
    string Description,
    string Unit,
    decimal Quantity,
    decimal UnitRate);

public sealed class UpsertBoqItemValidator : AbstractValidator<UpsertBoqItemRequest>
{
    public UpsertBoqItemValidator()
    {
        RuleFor(x => x.ItemCode).NotEmpty().MaximumLength(32);
        RuleFor(x => x.CostHead).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(400);
        RuleFor(x => x.Unit).NotEmpty().MaximumLength(24);
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.UnitRate).GreaterThanOrEqualTo(0);
    }
}

public static class BoqEndpoints
{
    public static IEndpointRouteBuilder MapBoqEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sites/{siteId:guid}/boq")
            .WithTags("BOQ")
            .RequireAuthorization();

        group.MapGet("/", async (
            Guid siteId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var items = await db.BoqItems.AsNoTracking()
                .Where(b => b.SiteId == siteId)
                .OrderBy(b => b.CostHead)
                .ThenBy(b => b.ItemCode)
                .Select(b => new
                {
                    b.Id,
                    b.ItemCode,
                    b.CostHead,
                    b.Description,
                    b.Unit,
                    b.Quantity,
                    b.UnitRate,
                    plannedAmount = b.Quantity * b.UnitRate
                })
                .ToListAsync(ct);

            var totalPlanned = items.Sum(i => i.plannedAmount);
            return Results.Ok(new { siteId, totalPlannedAmount = totalPlanned, items });
        });

        group.MapPost("/", async (
            Guid siteId,
            UpsertBoqItemRequest req,
            IValidator<UpsertBoqItemRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var itemCode = req.ItemCode.Trim().ToUpperInvariant();
            if (await db.BoqItems.IgnoreQueryFilters([FilterNames.SoftDelete])
                .AnyAsync(b => b.SiteId == siteId && b.ItemCode == itemCode, ct))
            {
                return Results.Conflict(new { error = $"BOQ item '{itemCode}' already exists on this site." });
            }

            var item = new BoqItem
            {
                CompanyId = tenant.CompanyId!.Value,
                SiteId = siteId,
                ItemCode = itemCode,
                CostHead = req.CostHead.Trim(),
                Description = req.Description.Trim(),
                Unit = req.Unit.Trim(),
                Quantity = req.Quantity,
                UnitRate = req.UnitRate
            };

            db.BoqItems.Add(item);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/sites/{siteId}/boq/{item.Id}", new
            {
                item.Id,
                item.ItemCode,
                plannedAmount = item.Quantity * item.UnitRate
            });
        }).RequireAuthorization(PolicyNames.Management);

        group.MapPut("/{itemId:guid}", async (
            Guid siteId,
            Guid itemId,
            UpsertBoqItemRequest req,
            IValidator<UpsertBoqItemRequest> validator,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var item = await db.BoqItems.FirstOrDefaultAsync(b => b.SiteId == siteId && b.Id == itemId, ct);
            if (item is null) return Results.NotFound();

            item.ItemCode = req.ItemCode.Trim().ToUpperInvariant();
            item.CostHead = req.CostHead.Trim();
            item.Description = req.Description.Trim();
            item.Unit = req.Unit.Trim();
            item.Quantity = req.Quantity;
            item.UnitRate = req.UnitRate;
            item.UpdatedAtUtc = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);
            return Results.Ok(new { item.Id, item.ItemCode, plannedAmount = item.Quantity * item.UnitRate });
        }).RequireAuthorization(PolicyNames.Management);

        group.MapDelete("/{itemId:guid}", async (
            Guid siteId,
            Guid itemId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var item = await db.BoqItems.FirstOrDefaultAsync(b => b.SiteId == siteId && b.Id == itemId, ct);
            if (item is null) return Results.NotFound();

            item.IsDeleted = true;
            item.DeletedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization(PolicyNames.Management);

        return app;
    }
}