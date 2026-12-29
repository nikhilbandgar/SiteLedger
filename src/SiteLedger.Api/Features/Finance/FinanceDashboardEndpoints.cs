using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Finance;

public static class FinanceDashboardEndpoints
{
    public static IEndpointRouteBuilder MapFinanceDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sites/{siteId:guid}/finance")
            .WithTags("Finance Dashboard & Ledger")
            .RequireAuthorization(PolicyNames.FinanceView);

        group.MapGet("/summary", async (
            Guid siteId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var site = await db.Sites.AsNoTracking()
                .Where(s => s.Id == siteId)
                .Select(s => new { s.Id, s.SiteCode, s.Name, s.ApprovedBudget })
                .FirstOrDefaultAsync(ct);
            if (site is null) return Results.NotFound();

            var totals = await db.LedgerEntries.AsNoTracking()
                .Where(l => l.SiteId == siteId)
                .GroupBy(l => l.EntryType)
                .Select(g => new { g.Key, Total = g.Sum(x => x.Amount) })
                .ToDictionaryAsync(x => x.Key, x => x.Total, ct);

            decimal Get(LedgerEntryType t) => totals.TryGetValue(t, out var v) ? v : 0m;

            var clientBilled = Get(LedgerEntryType.ClientInvoiceIssued) - Get(LedgerEntryType.ClientInvoiceVoided);
            var clientReceived = Get(LedgerEntryType.ClientReceiptReceived);
            var advancesPaid = Get(LedgerEntryType.AdvancePaid);
            var advancesRecovered = Get(LedgerEntryType.AdvanceRecovered);
            var certifiedNet = Get(LedgerEntryType.RaBillCertified);
            var retentionHeld = Get(LedgerEntryType.RetentionHeld);
            var retentionReleased = Get(LedgerEntryType.RetentionReleased);
            var tdsWithheld = Get(LedgerEntryType.TdsWithheld);
            var contractorPaid = Get(LedgerEntryType.ContractorPaymentReleased);
            var expensesApproved = Get(LedgerEntryType.SiteExpenseApproved) - Get(LedgerEntryType.ExpenseReversal);

            var earnedContractorCost = certifiedNet + retentionHeld + advancesRecovered + tdsWithheld;
            var totalAccruedCost = earnedContractorCost + expensesApproved;
            var cashOutflow = advancesPaid + contractorPaid + retentionReleased + expensesApproved;

            var pendingExpenseCount = await db.SiteExpenses.AsNoTracking()
                .CountAsync(e => e.SiteId == siteId && e.Status == ExpenseStatus.PendingApproval, ct);
            var pendingRaBillCount = await db.RaBills.AsNoTracking()
                .CountAsync(b => b.SiteId == siteId && (b.Status == RaBillStatus.Submitted || b.Status == RaBillStatus.Verified), ct);

            var costRows = await db.LedgerEntries.AsNoTracking()
                .Where(l => l.SiteId == siteId && l.CostHead != null)
                .Select(l => new { l.CostHead, l.EntryType, l.Amount })
                .ToListAsync(ct);

            var byCostHead = costRows
                .GroupBy(x => x.CostHead!)
                .Select(g => new
                {
                    costHead = g.Key,
                    amount = g.Sum(x => x.EntryType == LedgerEntryType.ExpenseReversal ? -x.Amount : x.Amount)
                })
                .Where(x => x.amount != 0m)
                .OrderByDescending(x => x.amount)
                .ToList();

            var currency = await db.CompanySettings.AsNoTracking()
                .Select(s => s.CurrencyCode)
                .FirstOrDefaultAsync(ct) ?? "INR";

            return Results.Ok(new
            {
                site,
                currency,
                budgetVsActual = new
                {
                    approvedBudget = site.ApprovedBudget,
                    earnedContractorCost,
                    siteExpenses = expensesApproved,
                    totalAccruedCost,
                    remainingBudget = site.ApprovedBudget - totalAccruedCost,
                    utilizationPercent = site.ApprovedBudget > 0m
                        ? Math.Round(totalAccruedCost * 100m / site.ApprovedBudget, 2, MidpointRounding.AwayFromZero)
                        : 0m
                },
                cashflow = new
                {
                    clientBilled,
                    clientReceived,
                    clientReceivable = clientBilled - clientReceived,
                    cashOutflow,
                    netCashflow = clientReceived - cashOutflow
                },
                contractorTotals = new
                {
                    unrecoveredAdvances = advancesPaid - advancesRecovered,
                    netPayableDue = certifiedNet - contractorPaid,
                    retentionHeldBalance = retentionHeld - retentionReleased,
                    tdsWithheld
                },
                pendingApprovals = new
                {
                    raBills = pendingRaBillCount,
                    expenses = pendingExpenseCount
                },
                byCostHead
            });
        });

        group.MapGet("/contractors", async (
            Guid siteId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var rows = await db.LedgerEntries.AsNoTracking()
                .Where(l => l.SiteId == siteId && l.ContractorId != null)
                .Select(l => new
                {
                    ContractorId = l.ContractorId!.Value,
                    ContractorName = l.Contractor!.Name,
                    l.Contractor.ContractorCode,
                    l.EntryType,
                    l.Amount
                })
                .ToListAsync(ct);

            var summary = rows
                .GroupBy(r => new { r.ContractorId, r.ContractorCode, r.ContractorName })
                .Select(g =>
                {
                    decimal Sum(LedgerEntryType t) => g.Where(x => x.EntryType == t).Sum(x => x.Amount);
                    var advPaid = Sum(LedgerEntryType.AdvancePaid);
                    var advRec = Sum(LedgerEntryType.AdvanceRecovered);
                    var certNet = Sum(LedgerEntryType.RaBillCertified);
                    var paidBills = Sum(LedgerEntryType.ContractorPaymentReleased);
                    var retHeld = Sum(LedgerEntryType.RetentionHeld);
                    var retRel = Sum(LedgerEntryType.RetentionReleased);
                    var tds = Sum(LedgerEntryType.TdsWithheld);

                    return new
                    {
                        contractorId = g.Key.ContractorId,
                        contractorCode = g.Key.ContractorCode,
                        contractorName = g.Key.ContractorName,
                        totalEarnedCost = certNet + retHeld + advRec + tds,
                        unrecoveredAdvance = advPaid - advRec,
                        netPayableDue = certNet - paidBills,
                        retentionHeldBalance = retHeld - retRel,
                        tdsWithheld = tds,
                        totalCashPaid = advPaid + paidBills + retRel
                    };
                })
                .OrderByDescending(x => x.netPayableDue)
                .ToList();

            return Results.Ok(summary);
        });

        group.MapGet("/ledger", async (
            Guid siteId,
            LedgerEntryType? entryType,
            Guid? contractorId,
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
            var query = db.LedgerEntries.AsNoTracking().Where(l => l.SiteId == siteId);

            if (entryType.HasValue) query = query.Where(l => l.EntryType == entryType.Value);
            if (contractorId.HasValue) query = query.Where(l => l.ContractorId == contractorId.Value);
            if (from.HasValue) query = query.Where(l => l.EntryDate >= from.Value);
            if (to.HasValue) query = query.Where(l => l.EntryDate <= to.Value);

            var entries = await query
                .OrderByDescending(l => l.EntryDate)
                .ThenByDescending(l => l.CreatedAtUtc)
                .Take(limit)
                .Select(l => new
                {
                    l.Id,
                    l.EntryDate,
                    entryType = l.EntryType.ToString(),
                    l.Amount,
                    l.CostHead,
                    contractorName = l.Contractor != null ? l.Contractor.Name : null,
                    l.ReferenceType,
                    l.ReferenceNumber,
                    l.Description,
                    l.ReversalOfEntryId,
                    l.RecordedByUserId,
                    l.CreatedAtUtc
                })
                .ToListAsync(ct);

            return Results.Ok(entries);
        });

        return app;
    }
}