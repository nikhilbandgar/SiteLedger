using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Audit;

public static class AuditEndpoints
{
    private static readonly string GenesisHash = new('0', 64);

    private static string ChainStep(string previousHash, string canonicalPayload)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{previousHash}|{canonicalPayload}"));
        return Convert.ToHexStringLower(bytes);
    }

    private static async Task<(int Count, Guid? LastId, string Hash)> ComputeFinanceChainAsync(
        SiteLedgerDbContext db, Guid siteId, int? limit, CancellationToken ct)
    {
        var query = db.LedgerEntries.AsNoTracking()
            .Where(l => l.SiteId == siteId)
            .OrderBy(l => l.CreatedAtUtc)
            .ThenBy(l => l.Id);

        var rows = limit.HasValue
            ? await query.Take(limit.Value).ToListAsync(ct)
            : await query.ToListAsync(ct);

        var hash = GenesisHash;
        foreach (var r in rows)
        {
            var payload = string.Join('|',
                r.Id.ToString(),
                r.EntryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                r.EntryType.ToString(),
                r.Amount.ToString("0.00", CultureInfo.InvariantCulture),
                r.ContractorId?.ToString() ?? "",
                r.CostHead ?? "",
                r.ReferenceType,
                r.ReferenceId.ToString(),
                r.ReferenceNumber,
                r.Description,
                r.ReversalOfEntryId?.ToString() ?? "",
                r.RecordedByUserId.ToString());
            hash = ChainStep(hash, payload);
        }

        return (rows.Count, rows.Count > 0 ? rows[^1].Id : null, hash);
    }

    private static async Task<(int Count, Guid? LastId, string Hash)> ComputeStockChainAsync(
        SiteLedgerDbContext db, Guid siteId, int? limit, CancellationToken ct)
    {
        var query = db.StockLedgerEntries.AsNoTracking()
            .Where(s => s.SiteId == siteId)
            .OrderBy(s => s.CreatedAtUtc)
            .ThenBy(s => s.Id);

        var rows = limit.HasValue
            ? await query.Take(limit.Value).ToListAsync(ct)
            : await query.ToListAsync(ct);

        var hash = GenesisHash;
        foreach (var r in rows)
        {
            var payload = string.Join('|',
                r.Id.ToString(),
                r.MovementDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                r.MaterialId.ToString(),
                r.MovementType.ToString(),
                r.QuantityDelta.ToString("0.000", CultureInfo.InvariantCulture),
                r.BalanceAfter.ToString("0.000", CultureInfo.InvariantCulture),
                r.UnitCost.ToString("0.00", CultureInfo.InvariantCulture),
                r.ReferenceType,
                r.ReferenceId.ToString(),
                r.ReferenceNumber,
                r.Remarks ?? "",
                r.RecordedByUserId.ToString());
            hash = ChainStep(hash, payload);
        }

        return (rows.Count, rows.Count > 0 ? rows[^1].Id : null, hash);
    }

    public static IEndpointRouteBuilder MapAuditEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sites/{siteId:guid}/audit")
            .WithTags("Audit & Integrity")
            .RequireAuthorization(PolicyNames.FinanceView);

        group.MapGet("/trail", async (
            Guid siteId,
            int? take,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var limit = take is null or <= 0 ? 60 : Math.Min(take.Value, 200);

            var events = new List<(DateTime At, string Module, string RefNo, string Status, Guid ActorId, string Detail)>();

            var bills = await db.RaBills.AsNoTracking().Where(b => b.SiteId == siteId)
                .Select(b => new { b.BillNumber, b.Status, b.NetPayableAmount, b.CreatedAtUtc, b.CreatedByUserId, b.VerifiedAtUtc, b.VerifiedByUserId, b.ApprovedAtUtc, b.ApprovedByUserId })
                .ToListAsync(ct);
            foreach (var b in bills)
            {
                events.Add((b.CreatedAtUtc, "RaBill", b.BillNumber, "Created", b.CreatedByUserId, $"Drafted RA bill ({b.NetPayableAmount:N2})"));
                if (b.VerifiedAtUtc.HasValue && b.VerifiedByUserId.HasValue)
                    events.Add((b.VerifiedAtUtc.Value, "RaBill", b.BillNumber, "Verified", b.VerifiedByUserId.Value, "Verified measurements"));
                if (b.ApprovedAtUtc.HasValue && b.ApprovedByUserId.HasValue)
                    events.Add((b.ApprovedAtUtc.Value, "RaBill", b.BillNumber, "Approved", b.ApprovedByUserId.Value, "Approved & posted to ledger"));
            }

            var expenses = await db.SiteExpenses.AsNoTracking().Where(e => e.SiteId == siteId)
                .Select(e => new { e.ExpenseNumber, e.Amount, e.CostHead, e.CreatedAtUtc, e.CreatedByUserId, e.ApprovedAtUtc, e.ApprovedByUserId })
                .ToListAsync(ct);
            foreach (var e in expenses)
            {
                events.Add((e.CreatedAtUtc, "SiteExpense", e.ExpenseNumber, "Recorded", e.CreatedByUserId, $"{e.CostHead} ({e.Amount:N2})"));
                if (e.ApprovedAtUtc.HasValue && e.ApprovedByUserId.HasValue)
                    events.Add((e.ApprovedAtUtc.Value, "SiteExpense", e.ExpenseNumber, "Approved", e.ApprovedByUserId.Value, "Approved & posted to ledger"));
            }

            var dprs = await db.DailyProgressReports.AsNoTracking().Where(d => d.SiteId == siteId)
                .Select(d => new { d.ReportDate, d.CreatedAtUtc, d.CreatedByUserId, d.SubmittedAtUtc, d.VerifiedAtUtc, d.VerifiedByUserId })
                .ToListAsync(ct);
            foreach (var d in dprs)
            {
                var refNo = $"DPR-{d.ReportDate:yyyy-MM-dd}";
                if (d.SubmittedAtUtc.HasValue)
                    events.Add((d.SubmittedAtUtc.Value, "DPR", refNo, "Submitted", d.CreatedByUserId, "Submitted daily progress report"));
                if (d.VerifiedAtUtc.HasValue && d.VerifiedByUserId.HasValue)
                    events.Add((d.VerifiedAtUtc.Value, "DPR", refNo, "Verified", d.VerifiedByUserId.Value, "Verified DPR"));
            }

            var prs = await db.MaterialRequisitions.AsNoTracking().Where(r => r.SiteId == siteId)
                .Select(r => new { r.RequisitionNumber, r.SubmittedAtUtc, r.RequestedByUserId, r.ApprovedAtUtc, r.ApprovedByUserId })
                .ToListAsync(ct);
            foreach (var p in prs)
            {
                if (p.SubmittedAtUtc.HasValue)
                    events.Add((p.SubmittedAtUtc.Value, "Requisition", p.RequisitionNumber, "Submitted", p.RequestedByUserId, "Submitted material requisition"));
                if (p.ApprovedAtUtc.HasValue && p.ApprovedByUserId.HasValue)
                    events.Add((p.ApprovedAtUtc.Value, "Requisition", p.RequisitionNumber, "Approved", p.ApprovedByUserId.Value, "Approved requisition"));
            }

            var ordered = events.OrderByDescending(e => e.At).Take(limit).ToList();
            var actorIds = ordered.Select(e => e.ActorId).Distinct().ToList();
            var actors = await db.Users.IgnoreQueryFilters([FilterNames.SoftDelete]).AsNoTracking()
                .Where(u => actorIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => $"{u.FullName} ({u.EmployeeCode})", ct);

            return Results.Ok(ordered.Select(e => new
            {
                occurredAtUtc = e.At,
                module = e.Module,
                referenceNumber = e.RefNo,
                action = e.Status,
                actor = actors.TryGetValue(e.ActorId, out var a) ? a : e.ActorId.ToString(),
                detail = e.Detail
            }));
        });

        group.MapPost("/seal", async (
            Guid siteId,
            AuditScope? scope,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var scopes = scope.HasValue
                ? new[] { scope.Value }
                : new[] { AuditScope.FinanceLedger, AuditScope.StockLedger };

            var created = new List<object>();

            foreach (var s in scopes)
            {
                var (count, lastId, hash) = s == AuditScope.FinanceLedger
                    ? await ComputeFinanceChainAsync(db, siteId, null, ct)
                    : await ComputeStockChainAsync(db, siteId, null, ct);

                if (count == 0 || !lastId.HasValue)
                {
                    if (scope.HasValue)
                        return Results.Conflict(new { error = $"No entries found in {s} to seal." });
                    continue;
                }

                var prior = await db.AuditCheckpoints.AsNoTracking()
                    .Where(c => c.SiteId == siteId && c.Scope == s)
                    .OrderByDescending(c => c.SealedAtUtc)
                    .ThenByDescending(c => c.Id)
                    .FirstOrDefaultAsync(ct);

                var cp = new AuditCheckpoint
                {
                    CompanyId = tenant.CompanyId!.Value,
                    SiteId = siteId,
                    Scope = s,
                    EntryCount = count,
                    LastEntryId = lastId.Value,
                    PreviousSealHash = prior?.ChainHash ?? GenesisHash,
                    ChainHash = hash,
                    SealedByUserId = tenant.UserId!.Value
                };

                db.AuditCheckpoints.Add(cp);
                created.Add(new { cp.Id, scope = s.ToString(), cp.EntryCount, cp.ChainHash, cp.SealedAtUtc });
            }

            if (created.Count == 0)
                return Results.Conflict(new { error = "No ledger entries available to seal on this site." });

            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/sites/{siteId}/audit/verify", created);
        }).RequireAuthorization(PolicyNames.OwnerOnly);

        group.MapGet("/verify", async (
            Guid siteId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var checkpoints = await db.AuditCheckpoints.AsNoTracking()
                .Where(c => c.SiteId == siteId)
                .OrderBy(c => c.SealedAtUtc)
                .ThenBy(c => c.Id)
                .ToListAsync(ct);

            var results = new List<object>();
            var allValid = true;

            foreach (var s in new[] { AuditScope.FinanceLedger, AuditScope.StockLedger })
            {
                var scopeCps = checkpoints.Where(c => c.Scope == s).ToList();
                var current = s == AuditScope.FinanceLedger
                    ? await ComputeFinanceChainAsync(db, siteId, null, ct)
                    : await ComputeStockChainAsync(db, siteId, null, ct);

                var expectedPrev = GenesisHash;
                var scopeValid = true;
                Guid? failedCheckpointId = null;
                string? failureReason = null;

                foreach (var cp in scopeCps)
                {
                    if (cp.PreviousSealHash != expectedPrev)
                    {
                        scopeValid = false;
                        failedCheckpointId = cp.Id;
                        failureReason = "Checkpoint chain link mismatch (prior checkpoint altered or removed).";
                        break;
                    }

                    if (current.Count < cp.EntryCount)
                    {
                        scopeValid = false;
                        failedCheckpointId = cp.Id;
                        failureReason = $"Ledger truncated: expected at least {cp.EntryCount} rows, found {current.Count}.";
                        break;
                    }

                    var recomputed = s == AuditScope.FinanceLedger
                        ? await ComputeFinanceChainAsync(db, siteId, cp.EntryCount, ct)
                        : await ComputeStockChainAsync(db, siteId, cp.EntryCount, ct);

                    if (recomputed.Hash != cp.ChainHash || recomputed.LastId != cp.LastEntryId)
                    {
                        scopeValid = false;
                        failedCheckpointId = cp.Id;
                        failureReason = "Historical ledger entry hash mismatch — sealed data was modified or deleted.";
                        break;
                    }

                    expectedPrev = cp.ChainHash;
                }

                if (!scopeValid) allValid = false;

                results.Add(new
                {
                    scope = s.ToString(),
                    isValid = scopeValid,
                    checkpointCount = scopeCps.Count,
                    sealedEntryCount = scopeCps.Count > 0 ? scopeCps[^1].EntryCount : 0,
                    currentEntryCount = current.Count,
                    currentHeadHash = current.Hash,
                    failedCheckpointId,
                    failureReason
                });
            }

            return Results.Ok(new
            {
                siteId,
                verifiedAtUtc = DateTime.UtcNow,
                isValid = allValid,
                scopes = results
            });
        });

        return app;
    }
}