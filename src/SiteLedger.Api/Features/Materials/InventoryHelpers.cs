using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Materials;

public sealed record StockDeltaResult(bool Succeeded, string? Error, decimal BalanceAfter, decimal UnitCostApplied);

public static class InventoryHelpers
{
    public static async Task<StockDeltaResult> ApplyStockDeltaAsync(
        SiteLedgerDbContext db,
        Guid companyId,
        Guid siteId,
        Guid materialId,
        StockMovementType movementType,
        decimal quantityDelta,
        decimal? inboundUnitCost,
        DateOnly movementDate,
        string referenceType,
        Guid referenceId,
        string referenceNumber,
        string? remarks,
        Guid userId,
        CancellationToken ct)
    {
        if (quantityDelta == 0m)
            return new StockDeltaResult(false, "Quantity delta cannot be zero.", 0m, 0m);

        var balance = await db.SiteStockBalances
            .FirstOrDefaultAsync(b => b.SiteId == siteId && b.MaterialId == materialId, ct);

        if (balance is null)
        {
            if (quantityDelta < 0m)
                return new StockDeltaResult(false, "Insufficient stock: no stock balance exists for this material on this site.", 0m, 0m);

            var unitCost = inboundUnitCost ?? 0m;
            balance = new SiteStockBalance
            {
                CompanyId = companyId,
                SiteId = siteId,
                MaterialId = materialId,
                QuantityOnHand = quantityDelta,
                AverageUnitCost = Math.Round(unitCost, 2, MidpointRounding.AwayFromZero),
                UpdatedAtUtc = DateTime.UtcNow
            };
            db.SiteStockBalances.Add(balance);

            db.StockLedgerEntries.Add(new StockLedgerEntry
            {
                CompanyId = companyId,
                SiteId = siteId,
                MaterialId = materialId,
                MovementType = movementType,
                QuantityDelta = quantityDelta,
                BalanceAfter = balance.QuantityOnHand,
                UnitCost = balance.AverageUnitCost,
                MovementDate = movementDate,
                ReferenceType = referenceType,
                ReferenceId = referenceId,
                ReferenceNumber = referenceNumber,
                Remarks = remarks,
                RecordedByUserId = userId
            });

            return new StockDeltaResult(true, null, balance.QuantityOnHand, balance.AverageUnitCost);
        }

        decimal costApplied;
        if (quantityDelta > 0m)
        {
            var unitCost = inboundUnitCost ?? balance.AverageUnitCost;
            var newQty = balance.QuantityOnHand + quantityDelta;
            balance.AverageUnitCost = balance.QuantityOnHand <= 0m
                ? Math.Round(unitCost, 2, MidpointRounding.AwayFromZero)
                : Math.Round(((balance.QuantityOnHand * balance.AverageUnitCost) + (quantityDelta * unitCost)) / newQty, 2, MidpointRounding.AwayFromZero);
            balance.QuantityOnHand = newQty;
            costApplied = Math.Round(unitCost, 2, MidpointRounding.AwayFromZero);
        }
        else
        {
            var newQty = balance.QuantityOnHand + quantityDelta;
            if (newQty < 0m)
            {
                return new StockDeltaResult(
                    false,
                    $"Insufficient stock: available {balance.QuantityOnHand:0.###}, requested {Math.Abs(quantityDelta):0.###}.",
                    balance.QuantityOnHand,
                    balance.AverageUnitCost);
            }
            balance.QuantityOnHand = newQty;
            costApplied = balance.AverageUnitCost;
        }

        balance.UpdatedAtUtc = DateTime.UtcNow;

        db.StockLedgerEntries.Add(new StockLedgerEntry
        {
            CompanyId = companyId,
            SiteId = siteId,
            MaterialId = materialId,
            MovementType = movementType,
            QuantityDelta = quantityDelta,
            BalanceAfter = balance.QuantityOnHand,
            UnitCost = costApplied,
            MovementDate = movementDate,
            ReferenceType = referenceType,
            ReferenceId = referenceId,
            ReferenceNumber = referenceNumber,
            Remarks = remarks,
            RecordedByUserId = userId
        });

        return new StockDeltaResult(true, null, balance.QuantityOnHand, costApplied);
    }
}