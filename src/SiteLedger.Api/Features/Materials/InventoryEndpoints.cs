using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Features.Finance;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Materials;

public sealed record RecordConsumptionRequest(
    Guid MaterialId,
    Guid? ContractorId,
    string ConsumptionNumber,
    DateOnly ConsumptionDate,
    decimal Quantity,
    string? WorkZoneOrFloor,
    string? Purpose,
    string IdempotencyKey);

public sealed record AdjustStockRequest(
    Guid MaterialId,
    decimal QuantityDelta,
    decimal? UnitCost,
    DateOnly AdjustmentDate,
    string ReferenceNumber,
    string Reason);

public sealed record CreateTransferRequest(
    string TransferNumber,
    Guid FromSiteId,
    Guid ToSiteId,
    Guid MaterialId,
    decimal Quantity,
    DateOnly TransferDate,
    string? VehicleNumber,
    string? ChallanNumber,
    string? Remarks,
    string IdempotencyKey);

public sealed class RecordConsumptionValidator : AbstractValidator<RecordConsumptionRequest>
{
    public RecordConsumptionValidator()
    {
        RuleFor(x => x.MaterialId).NotEmpty();
        RuleFor(x => x.ConsumptionNumber).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(80);
    }
}

public sealed class AdjustStockValidator : AbstractValidator<AdjustStockRequest>
{
    public AdjustStockValidator()
    {
        RuleFor(x => x.MaterialId).NotEmpty();
        RuleFor(x => x.QuantityDelta).NotEqual(0);
        RuleFor(x => x.UnitCost).GreaterThanOrEqualTo(0).When(x => x.UnitCost.HasValue);
        RuleFor(x => x.ReferenceNumber).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(300);
    }
}

public sealed class CreateTransferValidator : AbstractValidator<CreateTransferRequest>
{
    public CreateTransferValidator()
    {
        RuleFor(x => x.TransferNumber).NotEmpty().MaximumLength(40);
        RuleFor(x => x.FromSiteId).NotEmpty();
        RuleFor(x => x.ToSiteId).NotEmpty().NotEqual(x => x.FromSiteId)
            .WithMessage("Source and destination sites must be different.");
        RuleFor(x => x.MaterialId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(80);
    }
}

public static class InventoryEndpoints
{
    public static IEndpointRouteBuilder MapInventoryEndpoints(this IEndpointRouteBuilder app)
    {
        var inv = app.MapGroup("/api/sites/{siteId:guid}/inventory")
            .WithTags("Site Inventory")
            .RequireAuthorization();

        inv.MapGet("/stock", async (
            Guid siteId,
            bool lowStockOnly,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var rows = await db.SiteStockBalances.AsNoTracking()
                .Where(s => s.SiteId == siteId)
                .OrderBy(s => s.Material.Category)
                .ThenBy(s => s.Material.MaterialCode)
                .Select(s => new
                {
                    s.MaterialId,
                    materialCode = s.Material.MaterialCode,
                    materialName = s.Material.Name,
                    category = s.Material.Category,
                    unit = s.Material.Unit,
                    s.QuantityOnHand,
                    effectiveReorderLevel = s.ReorderLevelOverride ?? s.Material.ReorderLevel,
                    s.AverageUnitCost,
                    stockValue = Math.Round(s.QuantityOnHand * s.AverageUnitCost, 2, MidpointRounding.AwayFromZero),
                    isLowStock = s.QuantityOnHand <= (s.ReorderLevelOverride ?? s.Material.ReorderLevel),
                    s.UpdatedAtUtc
                })
                .ToListAsync(ct);

            if (lowStockOnly)
                rows = rows.Where(r => r.isLowStock).ToList();

            return Results.Ok(new
            {
                siteId,
                totalStockValue = rows.Sum(r => r.stockValue),
                lowStockCount = rows.Count(r => r.isLowStock),
                items = rows
            });
        });

        inv.MapGet("/alerts", async (
            Guid siteId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var lowItems = await db.SiteStockBalances.AsNoTracking()
                .Where(s => s.SiteId == siteId && s.QuantityOnHand <= (s.ReorderLevelOverride ?? s.Material.ReorderLevel))
                .Select(s => new
                {
                    s.MaterialId,
                    materialCode = s.Material.MaterialCode,
                    materialName = s.Material.Name,
                    unit = s.Material.Unit,
                    s.QuantityOnHand,
                    reorderLevel = s.ReorderLevelOverride ?? s.Material.ReorderLevel,
                    shortfall = (s.ReorderLevelOverride ?? s.Material.ReorderLevel) - s.QuantityOnHand
                })
                .ToListAsync(ct);

            var openPoQuantities = await db.PurchaseOrderLines.AsNoTracking()
                .Where(l =>
                    l.PurchaseOrder.SiteId == siteId &&
                    (l.PurchaseOrder.Status == PurchaseOrderStatus.Issued ||
                     l.PurchaseOrder.Status == PurchaseOrderStatus.PartiallyReceived))
                .GroupBy(l => l.MaterialId)
                .Select(g => new { MaterialId = g.Key, OpenQty = g.Sum(x => x.OrderedQuantity - x.ReceivedQuantity) })
                .ToDictionaryAsync(x => x.MaterialId, x => x.OpenQty, ct);

            var alerts = lowItems
                .Select(i => new
                {
                    i.MaterialId,
                    i.materialCode,
                    i.materialName,
                    i.unit,
                    i.QuantityOnHand,
                    i.reorderLevel,
                    i.shortfall,
                    onOrderQuantity = openPoQuantities.TryGetValue(i.MaterialId, out var q) ? q : 0m
                })
                .OrderByDescending(a => a.shortfall)
                .ToList();

            return Results.Ok(alerts);
        });

        inv.MapGet("/ledger", async (
            Guid siteId,
            Guid? materialId,
            StockMovementType? movementType,
            DateOnly? from,
            DateOnly? to,
            int take,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var limit = take <= 0 ? 100 : Math.Min(take, 200);
            var query = db.StockLedgerEntries.AsNoTracking().Where(l => l.SiteId == siteId);
            if (materialId.HasValue) query = query.Where(l => l.MaterialId == materialId.Value);
            if (movementType.HasValue) query = query.Where(l => l.MovementType == movementType.Value);
            if (from.HasValue) query = query.Where(l => l.MovementDate >= from.Value);
            if (to.HasValue) query = query.Where(l => l.MovementDate <= to.Value);

            var rows = await query
                .OrderByDescending(l => l.MovementDate)
                .ThenByDescending(l => l.CreatedAtUtc)
                .Take(limit)
                .Select(l => new
                {
                    l.Id,
                    l.MovementDate,
                    materialCode = l.Material.MaterialCode,
                    materialName = l.Material.Name,
                    unit = l.Material.Unit,
                    movementType = l.MovementType.ToString(),
                    l.QuantityDelta,
                    l.BalanceAfter,
                    l.UnitCost,
                    l.ReferenceType,
                    l.ReferenceNumber,
                    l.Remarks,
                    l.CreatedAtUtc
                })
                .ToListAsync(ct);

            return Results.Ok(rows);
        });

        inv.MapPost("/consumptions", async (
            Guid siteId,
            RecordConsumptionRequest req,
            IValidator<RecordConsumptionRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var idemKey = req.IdempotencyKey.Trim();
            var existing = await db.MaterialConsumptions.AsNoTracking()
                .FirstOrDefaultAsync(c => c.IdempotencyKey == idemKey, ct);
            if (existing is not null)
                return Results.Ok(new { existing.Id, existing.ConsumptionNumber, existing.Quantity, alreadyProcessed = true });

            if (req.ContractorId.HasValue &&
                !await db.Contractors.AsNoTracking().AnyAsync(c => c.Id == req.ContractorId.Value, ct))
            {
                return Results.BadRequest(new { error = "Contractor not found." });
            }

            return await FinanceHelpers.ExecuteInTransactionAsync(db, async (tx, token) =>
            {
                var conNo = req.ConsumptionNumber.Trim().ToUpperInvariant();
                var consumption = new MaterialConsumption
                {
                    CompanyId = tenant.CompanyId!.Value,
                    SiteId = siteId,
                    MaterialId = req.MaterialId,
                    ContractorId = req.ContractorId,
                    ConsumptionNumber = conNo,
                    ConsumptionDate = req.ConsumptionDate,
                    Quantity = req.Quantity,
                    WorkZoneOrFloor = req.WorkZoneOrFloor?.Trim(),
                    Purpose = req.Purpose?.Trim(),
                    IdempotencyKey = idemKey,
                    RecordedByUserId = tenant.UserId!.Value
                };

                var stockRes = await InventoryHelpers.ApplyStockDeltaAsync(
                    db,
                    tenant.CompanyId!.Value,
                    siteId,
                    req.MaterialId,
                    StockMovementType.Consumption,
                    -req.Quantity,
                    null,
                    req.ConsumptionDate,
                    "MaterialConsumption",
                    consumption.Id,
                    conNo,
                    req.Purpose?.Trim() ?? req.WorkZoneOrFloor?.Trim(),
                    tenant.UserId!.Value,
                    token);

                if (!stockRes.Succeeded)
                    return Results.Conflict(new { error = stockRes.Error });

                db.MaterialConsumptions.Add(consumption);

                try
                {
                    await db.SaveChangesAsync(token);
                    await tx.CommitAsync(token);
                }
                catch (DbUpdateConcurrencyException)
                {
                    return Results.Conflict(new { error = "Stock balance changed concurrently; refresh and retry." });
                }
                catch (DbUpdateException ex) when (FinanceHelpers.IsUniqueViolation(ex))
                {
                    return Results.Conflict(new { error = $"Consumption number '{conNo}' or idempotency key already exists." });
                }

                return Results.Created($"/api/sites/{siteId}/inventory/stock", new
                {
                    consumption.Id,
                    consumption.ConsumptionNumber,
                    consumption.Quantity,
                    balanceAfter = stockRes.BalanceAfter,
                    alreadyProcessed = false
                });
            }, ct);
        }).RequireAuthorization(PolicyNames.StoreWrite);

        inv.MapPost("/adjustments", async (
            Guid siteId,
            AdjustStockRequest req,
            IValidator<AdjustStockRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            if (!await db.Materials.AsNoTracking().AnyAsync(m => m.Id == req.MaterialId, ct))
                return Results.BadRequest(new { error = "Material not found." });

            return await FinanceHelpers.ExecuteInTransactionAsync(db, async (tx, token) =>
            {
                var moveType = req.QuantityDelta > 0m ? StockMovementType.AdjustmentIn : StockMovementType.AdjustmentOut;
                var refNo = req.ReferenceNumber.Trim().ToUpperInvariant();

                var stockRes = await InventoryHelpers.ApplyStockDeltaAsync(
                    db,
                    tenant.CompanyId!.Value,
                    siteId,
                    req.MaterialId,
                    moveType,
                    req.QuantityDelta,
                    req.QuantityDelta > 0m ? req.UnitCost : null,
                    req.AdjustmentDate,
                    "StockAdjustment",
                    Guid.CreateVersion7(),
                    refNo,
                    req.Reason.Trim(),
                    tenant.UserId!.Value,
                    token);

                if (!stockRes.Succeeded)
                    return Results.Conflict(new { error = stockRes.Error });

                try
                {
                    await db.SaveChangesAsync(token);
                    await tx.CommitAsync(token);
                }
                catch (DbUpdateConcurrencyException)
                {
                    return Results.Conflict(new { error = "Stock balance changed concurrently; refresh and retry." });
                }

                return Results.Ok(new
                {
                    referenceNumber = refNo,
                    movementType = moveType.ToString(),
                    req.QuantityDelta,
                    balanceAfter = stockRes.BalanceAfter
                });
            }, ct);
        }).RequireAuthorization(PolicyNames.Management);

        // --- Inter-Site Stock Transfers ---
        var transfers = app.MapGroup("/api/stock-transfers")
            .WithTags("Inter-Site Stock Transfers")
            .RequireAuthorization();

        transfers.MapGet("/", async (
            Guid? siteId,
            StockTransferStatus? status,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var query = db.StockTransfers.AsNoTracking();

            if (!access.HasCompanyWideSiteAccess)
            {
                var userId = tenant.UserId ?? Guid.Empty;
                query = query.Where(t =>
                    t.FromSite.UserAssignments.Any(a => a.UserId == userId) ||
                    t.ToSite.UserAssignments.Any(a => a.UserId == userId));
            }

            if (siteId.HasValue)
                query = query.Where(t => t.FromSiteId == siteId.Value || t.ToSiteId == siteId.Value);

            if (status.HasValue)
                query = query.Where(t => t.Status == status.Value);

            var items = await query
                .OrderByDescending(t => t.TransferDate)
                .ThenByDescending(t => t.CreatedAtUtc)
                .Select(t => new
                {
                    t.Id,
                    t.TransferNumber,
                    t.TransferDate,
                    t.FromSiteId,
                    fromSiteCode = t.FromSite.SiteCode,
                    t.ToSiteId,
                    toSiteCode = t.ToSite.SiteCode,
                    t.MaterialId,
                    materialCode = t.Material.MaterialCode,
                    materialName = t.Material.Name,
                    unit = t.Material.Unit,
                    t.Quantity,
                    t.UnitCost,
                    t.VehicleNumber,
                    t.ChallanNumber,
                    status = t.Status.ToString(),
                    t.ReceivedAtUtc
                })
                .ToListAsync(ct);

            return Results.Ok(items);
        });

        transfers.MapPost("/", async (
            CreateTransferRequest req,
            IValidator<CreateTransferRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (!await access.CanAccessSiteAsync(req.FromSiteId, ct))
                return Results.NotFound();
            var toSite = await db.Sites.AsNoTracking()
                .Where(s => s.Id == req.ToSiteId)
                .Select(s => new { s.SiteCode, s.Name })
                .FirstOrDefaultAsync(ct);

            if (toSite is null)
                return Results.BadRequest(new { error = "Destination site not found." });
            

            var idemKey = req.IdempotencyKey.Trim();
            var existing = await db.StockTransfers.AsNoTracking()
                .FirstOrDefaultAsync(t => t.IdempotencyKey == idemKey, ct);
            if (existing is not null)
                return Results.Ok(new { existing.Id, existing.TransferNumber, status = existing.Status.ToString(), alreadyProcessed = true });

            return await FinanceHelpers.ExecuteInTransactionAsync(db, async (tx, token) =>
            {
                var trNo = req.TransferNumber.Trim().ToUpperInvariant();
                var transfer = new StockTransfer
                {
                    CompanyId = tenant.CompanyId!.Value,
                    TransferNumber = trNo,
                    FromSiteId = req.FromSiteId,
                    ToSiteId = req.ToSiteId,
                    MaterialId = req.MaterialId,
                    Quantity = req.Quantity,
                    TransferDate = req.TransferDate,
                    VehicleNumber = req.VehicleNumber?.Trim().ToUpperInvariant(),
                    ChallanNumber = req.ChallanNumber?.Trim(),
                    Remarks = req.Remarks?.Trim(),
                    Status = StockTransferStatus.Dispatched,
                    IdempotencyKey = idemKey,
                    DispatchedByUserId = tenant.UserId!.Value
                };


                var stockRes = await InventoryHelpers.ApplyStockDeltaAsync(
                    db,
                    tenant.CompanyId!.Value,
                    req.FromSiteId,
                    req.MaterialId,
                    StockMovementType.TransferOut,
                    -req.Quantity,
                    null,
                    req.TransferDate,
                    "StockTransfer",
                    transfer.Id,
                    trNo,
                    $"Dispatched to {toSite.SiteCode} — {toSite.Name}",
                    tenant.UserId!.Value,
                    token);

                if (!stockRes.Succeeded)
                    return Results.Conflict(new { error = stockRes.Error });

                transfer.UnitCost = stockRes.UnitCostApplied;
                db.StockTransfers.Add(transfer);

                try
                {
                    await db.SaveChangesAsync(token);
                    await tx.CommitAsync(token);
                }
                catch (DbUpdateConcurrencyException)
                {
                    return Results.Conflict(new { error = "Stock balance changed concurrently; refresh and retry." });
                }
                catch (DbUpdateException ex) when (FinanceHelpers.IsUniqueViolation(ex))
                {
                    return Results.Conflict(new { error = $"Transfer number '{trNo}' or idempotency key already exists." });
                }

                return Results.Created($"/api/stock-transfers", new
                {
                    transfer.Id,
                    transfer.TransferNumber,
                    status = transfer.Status.ToString(),
                    sourceBalanceAfter = stockRes.BalanceAfter,
                    transfer.UnitCost,
                    alreadyProcessed = false
                });
            }, ct);
        }).RequireAuthorization(PolicyNames.StoreWrite);

        transfers.MapPost("/{transferId:guid}/receive", async (
            Guid transferId,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            return await FinanceHelpers.ExecuteInTransactionAsync(db, async (tx, token) =>
            {
                var transfer = await db.StockTransfers.FirstOrDefaultAsync(t => t.Id == transferId, token);
                if (transfer is null) return Results.NotFound();
                
                var fromSite = await db.Sites.AsNoTracking()
                    .Where(s => s.Id == transfer.FromSiteId)
                    .Select(s => new { s.SiteCode, s.Name })
                    .FirstOrDefaultAsync(token);

                var fromLabel = fromSite is not null
                    ? $"{fromSite.SiteCode} — {fromSite.Name}"
                    : transfer.FromSiteId.ToString();

                if (!await access.CanAccessSiteAsync(transfer.ToSiteId, token))
                    return Results.Forbid();

                if (transfer.Status != StockTransferStatus.Dispatched)
                    return Results.Conflict(new { error = $"Transfer cannot be received in {transfer.Status} status." });

                var stockRes = await InventoryHelpers.ApplyStockDeltaAsync(
                    db,
                    tenant.CompanyId!.Value,
                    transfer.ToSiteId,
                    transfer.MaterialId,
                    StockMovementType.TransferIn,
                    transfer.Quantity,
                    transfer.UnitCost,
                    DateOnly.FromDateTime(DateTime.UtcNow),
                    "StockTransfer",
                    transfer.Id,
                    transfer.TransferNumber,
                    $"Received from {fromLabel}",
                    tenant.UserId!.Value,
                    token);

                if (!stockRes.Succeeded)
                    return Results.Conflict(new { error = stockRes.Error });

                transfer.Status = StockTransferStatus.Received;
                transfer.ReceivedByUserId = tenant.UserId;
                transfer.ReceivedAtUtc = DateTime.UtcNow;
                transfer.UpdatedAtUtc = DateTime.UtcNow;

                try
                {
                    await db.SaveChangesAsync(token);
                    await tx.CommitAsync(token);
                }
                catch (DbUpdateConcurrencyException)
                {
                    return Results.Conflict(new { error = "Transfer or destination stock changed concurrently; retry." });
                }

                return Results.Ok(new
                {
                    transfer.Id,
                    transfer.TransferNumber,
                    status = transfer.Status.ToString(),
                    destinationBalanceAfter = stockRes.BalanceAfter
                });
            }, ct);
        }).RequireAuthorization(PolicyNames.StoreWrite);

        transfers.MapPost("/{transferId:guid}/cancel", async (
            Guid transferId,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            return await FinanceHelpers.ExecuteInTransactionAsync(db, async (tx, token) =>
            {
                var transfer = await db.StockTransfers.FirstOrDefaultAsync(t => t.Id == transferId, token);
                if (transfer is null) return Results.NotFound();

                if (!await access.CanAccessSiteAsync(transfer.FromSiteId, token))
                    return Results.Forbid();

                if (transfer.Status != StockTransferStatus.Dispatched)
                    return Results.Conflict(new { error = "Only Dispatched transfers can be cancelled." });

                var stockRes = await InventoryHelpers.ApplyStockDeltaAsync(
                    db,
                    tenant.CompanyId!.Value,
                    transfer.FromSiteId,
                    transfer.MaterialId,
                    StockMovementType.AdjustmentIn,
                    transfer.Quantity,
                    transfer.UnitCost,
                    DateOnly.FromDateTime(DateTime.UtcNow),
                    "StockTransferCancel",
                    transfer.Id,
                    transfer.TransferNumber,
                    $"Cancelled transfer {transfer.TransferNumber}",
                    tenant.UserId!.Value,
                    token);

                if (!stockRes.Succeeded)
                    return Results.Conflict(new { error = stockRes.Error });

                transfer.Status = StockTransferStatus.Cancelled;
                transfer.CancelledByUserId = tenant.UserId;
                transfer.CancelledAtUtc = DateTime.UtcNow;
                transfer.UpdatedAtUtc = DateTime.UtcNow;

                try
                {
                    await db.SaveChangesAsync(token);
                    await tx.CommitAsync(token);
                }
                catch (DbUpdateConcurrencyException)
                {
                    return Results.Conflict(new { error = "Transfer or source stock changed concurrently; retry." });
                }

                return Results.Ok(new
                {
                    transfer.Id,
                    transfer.TransferNumber,
                    status = transfer.Status.ToString(),
                    sourceBalanceRestoredTo = stockRes.BalanceAfter
                });
            }, ct);
        }).RequireAuthorization(PolicyNames.Management);

        return app;
    }
}