using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Finance;

public sealed record RaBillCalculation(
    decimal RetentionAmount,
    decimal GstAmount,
    decimal TdsAmount,
    decimal NetPayableAmount);

public sealed record ContractorBalance(
    decimal AdvancePaid,
    decimal AdvanceRecovered,
    decimal UnrecoveredAdvance,
    decimal CertifiedNetPayable,
    decimal TotalPaidAgainstBills,
    decimal NetPayableDue,
    decimal RetentionHeld,
    decimal RetentionReleased,
    decimal RetentionAvailable,
    decimal TdsWithheld,
    decimal TotalEarnedCost);

public static class FinanceHelpers
{
    public static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    public static async Task<IResult> ExecuteInTransactionAsync(
        SiteLedgerDbContext db,
        Func<IDbContextTransaction, CancellationToken, Task<IResult>> action,
        CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            return await action(tx, ct);
        });
    }

    public static RaBillCalculation CalculateRaBill(
        decimal grossWorkAmount,
        decimal retentionPercent,
        decimal advanceRecoveryAmount,
        decimal otherDeductionsAmount,
        decimal gstPercent,
        decimal tdsPercent)
    {
        var retention = Math.Round(grossWorkAmount * retentionPercent / 100m, 2, MidpointRounding.AwayFromZero);
        var gst = Math.Round(grossWorkAmount * gstPercent / 100m, 2, MidpointRounding.AwayFromZero);
        var tds = Math.Round(grossWorkAmount * tdsPercent / 100m, 2, MidpointRounding.AwayFromZero);
        var netPayable = grossWorkAmount + gst - retention - advanceRecoveryAmount - otherDeductionsAmount - tds;

        return new RaBillCalculation(retention, gst, tds, netPayable);
    }

    public static async Task<ContractorBalance> GetContractorBalanceAsync(
        SiteLedgerDbContext db,
        Guid siteId,
        Guid contractorId,
        CancellationToken ct)
    {
        var sums = await db.LedgerEntries.AsNoTracking()
            .Where(l => l.SiteId == siteId && l.ContractorId == contractorId)
            .GroupBy(l => l.EntryType)
            .Select(g => new { g.Key, Total = g.Sum(x => x.Amount) })
            .ToDictionaryAsync(x => x.Key, x => x.Total, ct);

        decimal Get(LedgerEntryType t) => sums.TryGetValue(t, out var v) ? v : 0m;

        var advPaid = Get(LedgerEntryType.AdvancePaid);
        var advRec = Get(LedgerEntryType.AdvanceRecovered);
        var certifiedNet = Get(LedgerEntryType.RaBillCertified);
        var paidBills = Get(LedgerEntryType.ContractorPaymentReleased);
        var retHeld = Get(LedgerEntryType.RetentionHeld);
        var retReleased = Get(LedgerEntryType.RetentionReleased);
        var tds = Get(LedgerEntryType.TdsWithheld);

        return new ContractorBalance(
            AdvancePaid: advPaid,
            AdvanceRecovered: advRec,
            UnrecoveredAdvance: advPaid - advRec,
            CertifiedNetPayable: certifiedNet,
            TotalPaidAgainstBills: paidBills,
            NetPayableDue: certifiedNet - paidBills,
            RetentionHeld: retHeld,
            RetentionReleased: retReleased,
            RetentionAvailable: retHeld - retReleased,
            TdsWithheld: tds,
            TotalEarnedCost: certifiedNet + retHeld + advRec + tds);
    }
}