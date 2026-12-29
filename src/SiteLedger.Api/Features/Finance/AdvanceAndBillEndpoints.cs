using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Finance;

public sealed record CreateAdvanceRequest(
    Guid ContractorId,
    Guid? WorkOrderId,
    string VoucherNumber,
    DateOnly PaidDate,
    decimal Amount,
    PaymentMode PaymentMode,
    string? PaymentReference,
    string? Notes,
    string IdempotencyKey);

public sealed record CreateRaBillRequest(
    Guid WorkOrderId,
    string BillNumber,
    DateOnly BillDate,
    DateOnly? PeriodFrom,
    DateOnly? PeriodTo,
    decimal GrossWorkAmount,
    decimal? RetentionPercent,
    decimal AdvanceRecoveryAmount,
    decimal OtherDeductionsAmount,
    string? DeductionNotes,
    decimal GstPercent,
    decimal? TdsPercent,
    Guid? SupportingDocumentId,
    string? Notes);

public sealed record RejectRaBillRequest(string Reason);

public sealed record PayRaBillRequest(
    string VoucherNumber,
    DateOnly PaidDate,
    decimal Amount,
    PaymentMode PaymentMode,
    string? PaymentReference,
    string? Notes,
    string IdempotencyKey);

public sealed record ReleaseRetentionRequest(
    Guid ContractorId,
    string VoucherNumber,
    DateOnly PaidDate,
    decimal Amount,
    PaymentMode PaymentMode,
    string? PaymentReference,
    string? Notes,
    string IdempotencyKey);

public sealed class CreateAdvanceValidator : AbstractValidator<CreateAdvanceRequest>
{
    public CreateAdvanceValidator()
    {
        RuleFor(x => x.ContractorId).NotEmpty();
        RuleFor(x => x.VoucherNumber).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.PaymentMode).IsInEnum();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(80);
    }
}

public sealed class CreateRaBillValidator : AbstractValidator<CreateRaBillRequest>
{
    public CreateRaBillValidator()
    {
        RuleFor(x => x.WorkOrderId).NotEmpty();
        RuleFor(x => x.BillNumber).NotEmpty().MaximumLength(40);
        RuleFor(x => x.GrossWorkAmount).GreaterThan(0);
        RuleFor(x => x.RetentionPercent).InclusiveBetween(0m, 25m).When(x => x.RetentionPercent.HasValue);
        RuleFor(x => x.AdvanceRecoveryAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.OtherDeductionsAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.GstPercent).InclusiveBetween(0m, 28m);
        RuleFor(x => x.TdsPercent).InclusiveBetween(0m, 20m).When(x => x.TdsPercent.HasValue);
    }
}

public sealed class PayRaBillValidator : AbstractValidator<PayRaBillRequest>
{
    public PayRaBillValidator()
    {
        RuleFor(x => x.VoucherNumber).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.PaymentMode).IsInEnum();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(80);
    }
}

public sealed class ReleaseRetentionValidator : AbstractValidator<ReleaseRetentionRequest>
{
    public ReleaseRetentionValidator()
    {
        RuleFor(x => x.ContractorId).NotEmpty();
        RuleFor(x => x.VoucherNumber).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.PaymentMode).IsInEnum();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(80);
    }
}

public static class AdvanceAndBillEndpoints
{
    public static IEndpointRouteBuilder MapAdvanceAndBillEndpoints(this IEndpointRouteBuilder app)
    {
        var advances = app.MapGroup("/api/sites/{siteId:guid}/advances")
            .WithTags("Contractor Advances")
            .RequireAuthorization(PolicyNames.FinanceView);

        advances.MapGet("/", async (
            Guid siteId,
            Guid? contractorId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var query = db.ContractorAdvances.AsNoTracking().Where(a => a.SiteId == siteId);
            if (contractorId.HasValue) query = query.Where(a => a.ContractorId == contractorId.Value);

            var items = await query
                .OrderByDescending(a => a.PaidDate)
                .Select(a => new
                {
                    a.Id,
                    a.VoucherNumber,
                    a.PaidDate,
                    a.ContractorId,
                    contractorName = a.Contractor.Name,
                    a.WorkOrderId,
                    workOrderNumber = a.WorkOrder != null ? a.WorkOrder.WorkOrderNumber : null,
                    a.Amount,
                    paymentMode = a.PaymentMode.ToString(),
                    a.PaymentReference,
                    a.Notes
                })
                .ToListAsync(ct);

            return Results.Ok(items);
        });

        advances.MapPost("/", async (
            Guid siteId,
            CreateAdvanceRequest req,
            IValidator<CreateAdvanceRequest> validator,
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
            var existing = await db.ContractorAdvances.AsNoTracking()
                .FirstOrDefaultAsync(a => a.IdempotencyKey == idemKey, ct);
            if (existing is not null)
            {
                return Results.Ok(new
                {
                    existing.Id,
                    existing.VoucherNumber,
                    existing.Amount,
                    alreadyProcessed = true
                });
            }

            if (!await db.Contractors.AsNoTracking().AnyAsync(c => c.Id == req.ContractorId && c.IsActive, ct))
                return Results.BadRequest(new { error = "Active contractor not found." });

            if (req.WorkOrderId.HasValue)
            {
                var woValid = await db.WorkOrders.AsNoTracking().AnyAsync(w =>
                    w.Id == req.WorkOrderId.Value &&
                    w.SiteId == siteId &&
                    w.ContractorId == req.ContractorId, ct);
                if (!woValid)
                    return Results.BadRequest(new { error = "Work order does not match this site and contractor." });
            }

            var voucher = req.VoucherNumber.Trim().ToUpperInvariant();
            var advance = new ContractorAdvance
            {
                CompanyId = tenant.CompanyId!.Value,
                SiteId = siteId,
                ContractorId = req.ContractorId,
                WorkOrderId = req.WorkOrderId,
                VoucherNumber = voucher,
                PaidDate = req.PaidDate,
                Amount = req.Amount,
                PaymentMode = req.PaymentMode,
                PaymentReference = req.PaymentReference?.Trim(),
                Notes = req.Notes?.Trim(),
                IdempotencyKey = idemKey,
                RecordedByUserId = tenant.UserId!.Value
            };

            db.ContractorAdvances.Add(advance);
            db.LedgerEntries.Add(new LedgerEntry
            {
                CompanyId = tenant.CompanyId!.Value,
                SiteId = siteId,
                ContractorId = req.ContractorId,
                EntryType = LedgerEntryType.AdvancePaid,
                Amount = req.Amount,
                EntryDate = req.PaidDate,
                ReferenceType = "ContractorAdvance",
                ReferenceId = advance.Id,
                ReferenceNumber = voucher,
                Description = req.Notes?.Trim() ?? $"Advance paid ({voucher})",
                RecordedByUserId = tenant.UserId!.Value
            });

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (FinanceHelpers.IsUniqueViolation(ex))
            {
                return Results.Conflict(new { error = $"Voucher number '{voucher}' or idempotency key already exists." });
            }

            return Results.Created($"/api/sites/{siteId}/advances/{advance.Id}", new
            {
                advance.Id,
                advance.VoucherNumber,
                advance.Amount,
                alreadyProcessed = false
            });
        }).RequireAuthorization(PolicyNames.FinanceOrOwner);

        var retention = app.MapGroup("/api/sites/{siteId:guid}/retention-releases")
            .WithTags("Retention Releases")
            .RequireAuthorization(PolicyNames.FinanceOrOwner);

        retention.MapPost("/", async (
            Guid siteId,
            ReleaseRetentionRequest req,
            IValidator<ReleaseRetentionRequest> validator,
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
            var existing = await db.RetentionReleases.AsNoTracking()
                .FirstOrDefaultAsync(r => r.IdempotencyKey == idemKey, ct);
            if (existing is not null)
                return Results.Ok(new { existing.Id, existing.VoucherNumber, existing.Amount, alreadyProcessed = true });

            return await FinanceHelpers.ExecuteInTransactionAsync(db, async (tx, token) =>
            {
                var balance = await FinanceHelpers.GetContractorBalanceAsync(db, siteId, req.ContractorId, token);
                if (req.Amount > balance.RetentionAvailable)
                {
                    return Results.Conflict(new
                    {
                        error = $"Release amount exceeds available retention balance ({balance.RetentionAvailable:0.00})."
                    });
                }

                var voucher = req.VoucherNumber.Trim().ToUpperInvariant();
                var release = new RetentionRelease
                {
                    CompanyId = tenant.CompanyId!.Value,
                    SiteId = siteId,
                    ContractorId = req.ContractorId,
                    VoucherNumber = voucher,
                    PaidDate = req.PaidDate,
                    Amount = req.Amount,
                    PaymentMode = req.PaymentMode,
                    PaymentReference = req.PaymentReference?.Trim(),
                    Notes = req.Notes?.Trim(),
                    IdempotencyKey = idemKey,
                    RecordedByUserId = tenant.UserId!.Value
                };

                db.RetentionReleases.Add(release);
                db.LedgerEntries.Add(new LedgerEntry
                {
                    CompanyId = tenant.CompanyId!.Value,
                    SiteId = siteId,
                    ContractorId = req.ContractorId,
                    EntryType = LedgerEntryType.RetentionReleased,
                    Amount = req.Amount,
                    EntryDate = req.PaidDate,
                    ReferenceType = "RetentionRelease",
                    ReferenceId = release.Id,
                    ReferenceNumber = voucher,
                    Description = req.Notes?.Trim() ?? $"Retention released ({voucher})",
                    RecordedByUserId = tenant.UserId!.Value
                });

                try
                {
                    await db.SaveChangesAsync(token);
                    await tx.CommitAsync(token);
                }
                catch (DbUpdateException ex) when (FinanceHelpers.IsUniqueViolation(ex))
                {
                    return Results.Conflict(new { error = $"Voucher number '{voucher}' or idempotency key already exists." });
                }

                return Results.Created($"/api/sites/{siteId}/retention-releases/{release.Id}", new
                {
                    release.Id,
                    release.VoucherNumber,
                    release.Amount,
                    remainingRetention = balance.RetentionAvailable - req.Amount
                });
            }, ct);
        });

        var bills = app.MapGroup("/api/sites/{siteId:guid}/ra-bills")
            .WithTags("RA Bills")
            .RequireAuthorization();

        bills.MapGet("/", async (
            Guid siteId,
            Guid? contractorId,
            RaBillStatus? status,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var query = db.RaBills.AsNoTracking().Where(b => b.SiteId == siteId);
            if (contractorId.HasValue) query = query.Where(b => b.ContractorId == contractorId.Value);
            if (status.HasValue) query = query.Where(b => b.Status == status.Value);

            var items = await query
                .OrderByDescending(b => b.BillDate)
                .ThenByDescending(b => b.CreatedAtUtc)
                .Select(b => new
                {
                    b.Id,
                    b.BillNumber,
                    b.BillDate,
                    b.ContractorId,
                    contractorName = b.Contractor.Name,
                    b.WorkOrderId,
                    workOrderNumber = b.WorkOrder.WorkOrderNumber,
                    b.GrossWorkAmount,
                    b.RetentionAmount,
                    b.AdvanceRecoveryAmount,
                    b.OtherDeductionsAmount,
                    b.GstAmount,
                    b.TdsAmount,
                    b.NetPayableAmount,
                    b.PaidAmount,
                    balanceDue = b.NetPayableAmount - b.PaidAmount,
                    status = b.Status.ToString(),
                    b.CreatedByUserId,
                    b.VerifiedByUserId,
                    b.ApprovedByUserId
                })
                .ToListAsync(ct);

            return Results.Ok(items);
        }).RequireAuthorization(PolicyNames.FinanceView);

        bills.MapGet("/{billId:guid}", async (
            Guid siteId,
            Guid billId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var bill = await db.RaBills.AsNoTracking()
                .Where(b => b.SiteId == siteId && b.Id == billId)
                .Select(b => new
                {
                    b.Id,
                    b.SiteId,
                    b.BillNumber,
                    b.BillDate,
                    b.PeriodFrom,
                    b.PeriodTo,
                    b.ContractorId,
                    contractorName = b.Contractor.Name,
                    b.WorkOrderId,
                    workOrderNumber = b.WorkOrder.WorkOrderNumber,
                    b.GrossWorkAmount,
                    b.RetentionPercent,
                    b.RetentionAmount,
                    b.AdvanceRecoveryAmount,
                    b.OtherDeductionsAmount,
                    b.DeductionNotes,
                    b.GstPercent,
                    b.GstAmount,
                    b.TdsPercent,
                    b.TdsAmount,
                    b.NetPayableAmount,
                    b.PaidAmount,
                    balanceDue = b.NetPayableAmount - b.PaidAmount,
                    status = b.Status.ToString(),
                    b.SupportingDocumentId,
                    b.Notes,
                    b.RejectionReason,
                    b.CreatedByUserId,
                    b.SubmittedAtUtc,
                    b.VerifiedByUserId,
                    b.VerifiedAtUtc,
                    b.ApprovedByUserId,
                    b.ApprovedAtUtc,
                    payouts = b.Payouts.OrderBy(p => p.PaidDate).Select(p => new
                    {
                        p.Id,
                        p.VoucherNumber,
                        p.PaidDate,
                        p.Amount,
                        paymentMode = p.PaymentMode.ToString(),
                        p.PaymentReference
                    })
                })
                .FirstOrDefaultAsync(ct);

            return bill is null ? Results.NotFound() : Results.Ok(bill);
        }).RequireAuthorization(PolicyNames.FinanceView);

        bills.MapPost("/", async (
            Guid siteId,
            CreateRaBillRequest req,
            IValidator<CreateRaBillRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var wo = await db.WorkOrders.AsNoTracking()
                .FirstOrDefaultAsync(w => w.Id == req.WorkOrderId && w.SiteId == siteId, ct);
            if (wo is null)
                return Results.BadRequest(new { error = "Work order not found on this site." });

            if (wo.Status is not (WorkOrderStatus.Active or WorkOrderStatus.Completed))
                return Results.Conflict(new { error = $"RA bills require an Active or Completed work order (current: {wo.Status})." });

            var billNo = req.BillNumber.Trim().ToUpperInvariant();
            if (await db.RaBills.IgnoreQueryFilters([FilterNames.SoftDelete]).AnyAsync(b => b.BillNumber == billNo, ct))
                return Results.Conflict(new { error = $"RA bill '{billNo}' already exists." });

            if (req.SupportingDocumentId.HasValue &&
                !await db.SiteDocuments.AsNoTracking().AnyAsync(d =>
                    d.Id == req.SupportingDocumentId.Value &&
                    d.SiteId == siteId &&
                    d.UploadStatus == DocumentUploadStatus.Uploaded, ct))
            {
                return Results.BadRequest(new { error = "Uploaded supporting document not found on this site." });
            }

            if (req.AdvanceRecoveryAmount > 0m)
            {
                var balance = await FinanceHelpers.GetContractorBalanceAsync(db, siteId, wo.ContractorId, ct);
                if (req.AdvanceRecoveryAmount > balance.UnrecoveredAdvance)
                {
                    return Results.Conflict(new
                    {
                        error = $"Advance recovery exceeds unrecovered balance ({balance.UnrecoveredAdvance:0.00})."
                    });
                }
            }

            var defaultTds = await db.CompanySettings.AsNoTracking()
                .Select(s => (decimal?)s.DefaultTdsPercent)
                .FirstOrDefaultAsync(ct) ?? 1.00m;

            var retPct = req.RetentionPercent ?? wo.RetentionPercent;
            var tdsPct = req.TdsPercent ?? defaultTds;
            var calc = FinanceHelpers.CalculateRaBill(
                req.GrossWorkAmount, retPct, req.AdvanceRecoveryAmount,
                req.OtherDeductionsAmount, req.GstPercent, tdsPct);

            if (calc.NetPayableAmount < 0m)
                return Results.BadRequest(new { error = "Deductions exceed gross bill amount plus GST." });

            var bill = new RaBill
            {
                CompanyId = tenant.CompanyId!.Value,
                SiteId = siteId,
                ContractorId = wo.ContractorId,
                WorkOrderId = wo.Id,
                BillNumber = billNo,
                BillDate = req.BillDate,
                PeriodFrom = req.PeriodFrom,
                PeriodTo = req.PeriodTo,
                GrossWorkAmount = req.GrossWorkAmount,
                RetentionPercent = retPct,
                RetentionAmount = calc.RetentionAmount,
                AdvanceRecoveryAmount = req.AdvanceRecoveryAmount,
                OtherDeductionsAmount = req.OtherDeductionsAmount,
                DeductionNotes = req.DeductionNotes?.Trim(),
                GstPercent = req.GstPercent,
                GstAmount = calc.GstAmount,
                TdsPercent = tdsPct,
                TdsAmount = calc.TdsAmount,
                NetPayableAmount = calc.NetPayableAmount,
                Status = RaBillStatus.Draft,
                SupportingDocumentId = req.SupportingDocumentId,
                Notes = req.Notes?.Trim(),
                CreatedByUserId = tenant.UserId!.Value
            };

            db.RaBills.Add(bill);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/sites/{siteId}/ra-bills/{bill.Id}", new
            {
                bill.Id,
                bill.BillNumber,
                bill.RetentionAmount,
                bill.GstAmount,
                bill.TdsAmount,
                bill.NetPayableAmount,
                status = bill.Status.ToString()
            });
        }).RequireAuthorization(PolicyNames.FieldWrite);

        bills.MapPost("/{billId:guid}/submit", async (
            Guid siteId,
            Guid billId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var bill = await db.RaBills.FirstOrDefaultAsync(b => b.SiteId == siteId && b.Id == billId, ct);
            if (bill is null) return Results.NotFound();

            if (bill.Status != RaBillStatus.Draft)
                return Results.Conflict(new { error = $"Only Draft RA bills can be submitted (current: {bill.Status})." });

            bill.Status = RaBillStatus.Submitted;
            bill.SubmittedAtUtc = DateTime.UtcNow;
            bill.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            return Results.Ok(new { bill.Id, bill.BillNumber, status = bill.Status.ToString() });
        }).RequireAuthorization(PolicyNames.FieldWrite);

        // Maker-Checker step 1: creator cannot verify their own RA bill
        bills.MapPost("/{billId:guid}/verify", async (
            Guid siteId,
            Guid billId,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var bill = await db.RaBills.FirstOrDefaultAsync(b => b.SiteId == siteId && b.Id == billId, ct);
            if (bill is null) return Results.NotFound();

            if (bill.Status != RaBillStatus.Submitted)
                return Results.Conflict(new { error = "Only Submitted RA bills can be verified." });

            if (bill.CreatedByUserId == tenant.UserId)
                return Results.Conflict(new { error = "Maker-Checker violation: you cannot verify an RA bill you created." });

            bill.Status = RaBillStatus.Verified;
            bill.VerifiedByUserId = tenant.UserId;
            bill.VerifiedAtUtc = DateTime.UtcNow;
            bill.UpdatedAtUtc = DateTime.UtcNow;

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Results.Conflict(new { error = "RA bill was modified concurrently; refresh and retry." });
            }

            return Results.Ok(new { bill.Id, bill.BillNumber, status = bill.Status.ToString() });
        }).RequireAuthorization(PolicyNames.Management);

        // Maker-Checker step 2: posts balanced immutable ledger rows atomically inside a retrying transaction
        bills.MapPost("/{billId:guid}/approve", async (
            Guid siteId,
            Guid billId,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            return await FinanceHelpers.ExecuteInTransactionAsync(db, async (tx, token) =>
            {
                var bill = await db.RaBills.FirstOrDefaultAsync(b => b.SiteId == siteId && b.Id == billId, token);
                if (bill is null) return Results.NotFound();

                if (bill.Status != RaBillStatus.Verified)
                    return Results.Conflict(new { error = "Only Verified RA bills can be approved." });

                if (bill.CreatedByUserId == tenant.UserId)
                    return Results.Conflict(new { error = "Maker-Checker violation: you cannot approve an RA bill you created." });

                if (bill.AdvanceRecoveryAmount > 0m)
                {
                    var balance = await FinanceHelpers.GetContractorBalanceAsync(db, siteId, bill.ContractorId, token);
                    if (bill.AdvanceRecoveryAmount > balance.UnrecoveredAdvance)
                    {
                        return Results.Conflict(new
                        {
                            error = $"Unrecovered advance balance ({balance.UnrecoveredAdvance:0.00}) is now lower than recovery amount."
                        });
                    }
                }

                bill.Status = RaBillStatus.Approved;
                bill.ApprovedByUserId = tenant.UserId;
                bill.ApprovedAtUtc = DateTime.UtcNow;
                bill.UpdatedAtUtc = DateTime.UtcNow;

                void AddEntry(LedgerEntryType type, decimal amt, string desc)
                {
                    if (amt <= 0m) return;
                    db.LedgerEntries.Add(new LedgerEntry
                    {
                        CompanyId = tenant.CompanyId!.Value,
                        SiteId = siteId,
                        ContractorId = bill.ContractorId,
                        EntryType = type,
                        Amount = amt,
                        EntryDate = bill.BillDate,
                        CostHead = "Contract Work",
                        ReferenceType = "RaBill",
                        ReferenceId = bill.Id,
                        ReferenceNumber = bill.BillNumber,
                        Description = desc,
                        RecordedByUserId = tenant.UserId!.Value
                    });
                }

                AddEntry(LedgerEntryType.RaBillCertified, bill.NetPayableAmount, $"Net certified payable on {bill.BillNumber}");
                AddEntry(LedgerEntryType.RetentionHeld, bill.RetentionAmount, $"{bill.RetentionPercent:0.##}% retention withheld on {bill.BillNumber}");
                AddEntry(LedgerEntryType.AdvanceRecovered, bill.AdvanceRecoveryAmount, $"Advance recovered against {bill.BillNumber}");
                AddEntry(LedgerEntryType.TdsWithheld, bill.TdsAmount, $"{bill.TdsPercent:0.##}% TDS withheld on {bill.BillNumber}");

                try
                {
                    await db.SaveChangesAsync(token);
                    await tx.CommitAsync(token);
                }
                catch (DbUpdateConcurrencyException)
                {
                    return Results.Conflict(new { error = "RA bill was modified concurrently; refresh and retry." });
                }

                return Results.Ok(new
                {
                    bill.Id,
                    bill.BillNumber,
                    status = bill.Status.ToString(),
                    bill.NetPayableAmount,
                    bill.ApprovedAtUtc
                });
            }, ct);
        }).RequireAuthorization(PolicyNames.FinanceOrOwner);

        bills.MapPost("/{billId:guid}/reject", async (
            Guid siteId,
            Guid billId,
            RejectRaBillRequest req,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var bill = await db.RaBills.FirstOrDefaultAsync(b => b.SiteId == siteId && b.Id == billId, ct);
            if (bill is null) return Results.NotFound();

            if (bill.Status is not (RaBillStatus.Submitted or RaBillStatus.Verified))
                return Results.Conflict(new { error = $"Cannot reject an RA bill in {bill.Status} status." });

            bill.Status = RaBillStatus.Rejected;
            bill.RejectionReason = string.IsNullOrWhiteSpace(req.Reason) ? "Rejected during review" : req.Reason.Trim();
            bill.UpdatedAtUtc = DateTime.UtcNow;

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Results.Conflict(new { error = "RA bill was modified concurrently; refresh and retry." });
            }

            return Results.Ok(new { bill.Id, bill.BillNumber, status = bill.Status.ToString(), bill.RejectionReason });
        }).RequireAuthorization(PolicyNames.FinanceOrOwner);

        bills.MapPost("/{billId:guid}/pay", async (
            Guid siteId,
            Guid billId,
            PayRaBillRequest req,
            IValidator<PayRaBillRequest> validator,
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
            var existing = await db.ContractorPayouts.AsNoTracking()
                .FirstOrDefaultAsync(p => p.IdempotencyKey == idemKey, ct);
            if (existing is not null)
            {
                return Results.Ok(new
                {
                    existing.Id,
                    existing.VoucherNumber,
                    existing.Amount,
                    alreadyProcessed = true
                });
            }

            return await FinanceHelpers.ExecuteInTransactionAsync(db, async (tx, token) =>
            {
                var bill = await db.RaBills.FirstOrDefaultAsync(b => b.SiteId == siteId && b.Id == billId, token);
                if (bill is null) return Results.NotFound();

                if (bill.Status is not (RaBillStatus.Approved or RaBillStatus.PartiallyPaid))
                    return Results.Conflict(new { error = $"RA bill must be Approved or PartiallyPaid to release payout (current: {bill.Status})." });

                var remaining = bill.NetPayableAmount - bill.PaidAmount;
                if (req.Amount > remaining)
                    return Results.BadRequest(new { error = $"Payout exceeds remaining bill balance ({remaining:0.00})." });

                var voucher = req.VoucherNumber.Trim().ToUpperInvariant();
                var payout = new ContractorPayout
                {
                    CompanyId = tenant.CompanyId!.Value,
                    SiteId = siteId,
                    ContractorId = bill.ContractorId,
                    RaBillId = bill.Id,
                    VoucherNumber = voucher,
                    PaidDate = req.PaidDate,
                    Amount = req.Amount,
                    PaymentMode = req.PaymentMode,
                    PaymentReference = req.PaymentReference?.Trim(),
                    Notes = req.Notes?.Trim(),
                    IdempotencyKey = idemKey,
                    RecordedByUserId = tenant.UserId!.Value
                };

                bill.PaidAmount += req.Amount;
                bill.Status = bill.PaidAmount >= bill.NetPayableAmount ? RaBillStatus.Paid : RaBillStatus.PartiallyPaid;
                bill.UpdatedAtUtc = DateTime.UtcNow;

                db.ContractorPayouts.Add(payout);
                db.LedgerEntries.Add(new LedgerEntry
                {
                    CompanyId = tenant.CompanyId!.Value,
                    SiteId = siteId,
                    ContractorId = bill.ContractorId,
                    EntryType = LedgerEntryType.ContractorPaymentReleased,
                    Amount = req.Amount,
                    EntryDate = req.PaidDate,
                    ReferenceType = "ContractorPayout",
                    ReferenceId = payout.Id,
                    ReferenceNumber = voucher,
                    Description = req.Notes?.Trim() ?? $"Payout against {bill.BillNumber}",
                    RecordedByUserId = tenant.UserId!.Value
                });

                try
                {
                    await db.SaveChangesAsync(token);
                    await tx.CommitAsync(token);
                }
                catch (DbUpdateConcurrencyException)
                {
                    return Results.Conflict(new { error = "RA bill was paid concurrently; refresh and check balance." });
                }
                catch (DbUpdateException ex) when (FinanceHelpers.IsUniqueViolation(ex))
                {
                    return Results.Conflict(new { error = $"Voucher number '{voucher}' or idempotency key already exists." });
                }

                return Results.Created($"/api/sites/{siteId}/ra-bills/{bill.Id}", new
                {
                    payout.Id,
                    payout.VoucherNumber,
                    payout.Amount,
                    billStatus = bill.Status.ToString(),
                    remainingBalance = bill.NetPayableAmount - bill.PaidAmount,
                    alreadyProcessed = false
                });
            }, ct);
        }).RequireAuthorization(PolicyNames.FinanceOrOwner);

        return app;
    }
}