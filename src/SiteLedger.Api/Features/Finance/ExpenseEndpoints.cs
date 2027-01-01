using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Finance;

public sealed record CreateExpenseRequest(
    string ExpenseNumber,
    DateOnly ExpenseDate,
    string CostHead,
    string? VendorName,
    string Description,
    decimal Amount,
    PaymentMode PaymentMode,
    string? PaymentReference,
    Guid? DocumentId);

public sealed record ExpenseReasonRequest(string Reason);

public sealed class CreateExpenseValidator : AbstractValidator<CreateExpenseRequest>
{
    public CreateExpenseValidator()
    {
        RuleFor(x => x.ExpenseNumber).NotEmpty().MaximumLength(40);
        RuleFor(x => x.CostHead).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.PaymentMode).IsInEnum();
    }
}

public static class ExpenseEndpoints
{
    public static IEndpointRouteBuilder MapExpenseEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sites/{siteId:guid}/expenses")
            .WithTags("Site Expenses")
            .RequireAuthorization();

        group.MapGet("/", async (
            Guid siteId,
            ExpenseStatus? status,
            string? costHead,
            DateOnly? from,
            DateOnly? to,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var query = db.SiteExpenses.AsNoTracking().Where(e => e.SiteId == siteId);
            if (status.HasValue) query = query.Where(e => e.Status == status.Value);
            if (!string.IsNullOrWhiteSpace(costHead)) query = query.Where(e => e.CostHead == costHead.Trim());
            if (from.HasValue) query = query.Where(e => e.ExpenseDate >= from.Value);
            if (to.HasValue) query = query.Where(e => e.ExpenseDate <= to.Value);

            var items = await query
                .OrderByDescending(e => e.ExpenseDate)
                .ThenByDescending(e => e.CreatedAtUtc)
                .Select(e => new
                {
                    e.Id,
                    e.ExpenseNumber,
                    e.ExpenseDate,
                    e.CostHead,
                    e.VendorName,
                    e.Description,
                    e.Amount,
                    paymentMode = e.PaymentMode.ToString(),
                    e.PaymentReference,
                    e.DocumentId,
                    status = e.Status.ToString(),
                    e.CreatedByUserId,
                    e.ApprovedByUserId,
                    e.RejectionOrReversalReason
                })
                .ToListAsync(ct);

            return Results.Ok(items);
        }).RequireAuthorization(PolicyNames.FieldWrite);

        group.MapPost("/", async (
            Guid siteId,
            CreateExpenseRequest req,
            IValidator<CreateExpenseRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var expNo = req.ExpenseNumber.Trim().ToUpperInvariant();
            if (await db.SiteExpenses.IgnoreQueryFilters([FilterNames.SoftDelete]).AnyAsync(e => e.ExpenseNumber == expNo, ct))
                return Results.Conflict(new { error = $"Expense '{expNo}' already exists." });

            if (req.DocumentId.HasValue &&
                !await db.SiteDocuments.AsNoTracking().AnyAsync(d =>
                    d.Id == req.DocumentId.Value &&
                    d.SiteId == siteId &&
                    d.UploadStatus == DocumentUploadStatus.Uploaded, ct))
            {
                return Results.BadRequest(new { error = "Uploaded invoice/challan document not found on this site." });
            }

            var expense = new SiteExpense
            {
                CompanyId = tenant.CompanyId!.Value,
                SiteId = siteId,
                ExpenseNumber = expNo,
                ExpenseDate = req.ExpenseDate,
                CostHead = req.CostHead.Trim(),
                VendorName = req.VendorName?.Trim(),
                Description = req.Description.Trim(),
                Amount = req.Amount,
                PaymentMode = req.PaymentMode,
                PaymentReference = req.PaymentReference?.Trim(),
                DocumentId = req.DocumentId,
                Status = ExpenseStatus.PendingApproval,
                CreatedByUserId = tenant.UserId!.Value
            };

            db.SiteExpenses.Add(expense);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/sites/{siteId}/expenses/{expense.Id}", new
            {
                expense.Id,
                expense.ExpenseNumber,
                expense.Amount,
                status = expense.Status.ToString()
            });
        }).RequireAuthorization(PolicyNames.FieldWrite);

        group.MapPost("/{expenseId:guid}/approve", async (
            Guid siteId,
            Guid expenseId,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var expense = await db.SiteExpenses.FirstOrDefaultAsync(e => e.SiteId == siteId && e.Id == expenseId, ct);
            if (expense is null) return Results.NotFound();

            if (expense.Status != ExpenseStatus.PendingApproval)
                return Results.Conflict(new { error = "Only PendingApproval expenses can be approved." });

            if (expense.CreatedByUserId == tenant.UserId && tenant.Role != UserRole.Owner)
                return Results.Conflict(new { error = "Maker-Checker violation: you cannot approve an expense you recorded." });

            expense.Status = ExpenseStatus.Approved;
            expense.ApprovedByUserId = tenant.UserId;
            expense.ApprovedAtUtc = DateTime.UtcNow;
            expense.UpdatedAtUtc = DateTime.UtcNow;

            db.LedgerEntries.Add(new LedgerEntry
            {
                CompanyId = tenant.CompanyId!.Value,
                SiteId = siteId,
                EntryType = LedgerEntryType.SiteExpenseApproved,
                Amount = expense.Amount,
                EntryDate = expense.ExpenseDate,
                CostHead = expense.CostHead,
                ReferenceType = "SiteExpense",
                ReferenceId = expense.Id,
                ReferenceNumber = expense.ExpenseNumber,
                Description = expense.Description,
                RecordedByUserId = tenant.UserId!.Value
            });

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Results.Conflict(new { error = "Expense was updated concurrently; refresh and retry." });
            }

            return Results.Ok(new { expense.Id, expense.ExpenseNumber, status = expense.Status.ToString() });
        }).RequireAuthorization(PolicyNames.FinanceOrOwner);

        group.MapPost("/{expenseId:guid}/reject", async (
            Guid siteId,
            Guid expenseId,
            ExpenseReasonRequest req,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var expense = await db.SiteExpenses.FirstOrDefaultAsync(e => e.SiteId == siteId && e.Id == expenseId, ct);
            if (expense is null) return Results.NotFound();

            if (expense.Status != ExpenseStatus.PendingApproval)
                return Results.Conflict(new { error = "Only PendingApproval expenses can be rejected." });

            expense.Status = ExpenseStatus.Rejected;
            expense.RejectionOrReversalReason = string.IsNullOrWhiteSpace(req.Reason) ? "Rejected" : req.Reason.Trim();
            expense.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            return Results.Ok(new { expense.Id, expense.ExpenseNumber, status = expense.Status.ToString() });
        }).RequireAuthorization(PolicyNames.FinanceOrOwner);

        // Compensating reversal preserves the append-only ledger
        group.MapPost("/{expenseId:guid}/reverse", async (
            Guid siteId,
            Guid expenseId,
            ExpenseReasonRequest req,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var expense = await db.SiteExpenses.FirstOrDefaultAsync(e => e.SiteId == siteId && e.Id == expenseId, ct);
            if (expense is null) return Results.NotFound();

            if (expense.Status != ExpenseStatus.Approved)
                return Results.Conflict(new { error = "Only Approved expenses can be reversed." });

            var original = await db.LedgerEntries.AsNoTracking()
                .FirstOrDefaultAsync(l =>
                    l.ReferenceType == "SiteExpense" &&
                    l.ReferenceId == expense.Id &&
                    l.EntryType == LedgerEntryType.SiteExpenseApproved, ct);

            expense.Status = ExpenseStatus.Reversed;
            expense.RejectionOrReversalReason = string.IsNullOrWhiteSpace(req.Reason) ? "Reversed" : req.Reason.Trim();
            expense.UpdatedAtUtc = DateTime.UtcNow;

            db.LedgerEntries.Add(new LedgerEntry
            {
                CompanyId = tenant.CompanyId!.Value,
                SiteId = siteId,
                EntryType = LedgerEntryType.ExpenseReversal,
                Amount = expense.Amount,
                EntryDate = DateOnly.FromDateTime(DateTime.UtcNow),
                CostHead = expense.CostHead,
                ReferenceType = "SiteExpense",
                ReferenceId = expense.Id,
                ReferenceNumber = expense.ExpenseNumber,
                Description = $"Reversal of {expense.ExpenseNumber}: {expense.RejectionOrReversalReason}",
                ReversalOfEntryId = original?.Id,
                RecordedByUserId = tenant.UserId!.Value
            });

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Results.Conflict(new { error = "Expense was updated concurrently; refresh and retry." });
            }

            return Results.Ok(new { expense.Id, expense.ExpenseNumber, status = expense.Status.ToString() });
        }).RequireAuthorization(PolicyNames.FinanceOrOwner);

        return app;
    }
}