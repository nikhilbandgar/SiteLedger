using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Finance;

public sealed record CreateClientInvoiceRequest(
    string InvoiceNumber,
    DateOnly InvoiceDate,
    DateOnly? DueDate,
    string MilestoneTitle,
    decimal BaseAmount,
    decimal GstPercent,
    Guid? DocumentId,
    string? Notes);

public sealed record RecordClientReceiptRequest(
    string ReceiptNumber,
    DateOnly ReceivedDate,
    decimal Amount,
    PaymentMode PaymentMode,
    string? PaymentReference,
    string? Notes,
    string IdempotencyKey);

public sealed class CreateClientInvoiceValidator : AbstractValidator<CreateClientInvoiceRequest>
{
    public CreateClientInvoiceValidator()
    {
        RuleFor(x => x.InvoiceNumber).NotEmpty().MaximumLength(40);
        RuleFor(x => x.MilestoneTitle).NotEmpty().MaximumLength(200);
        RuleFor(x => x.BaseAmount).GreaterThan(0);
        RuleFor(x => x.GstPercent).InclusiveBetween(0m, 28m);
    }
}

public sealed class RecordClientReceiptValidator : AbstractValidator<RecordClientReceiptRequest>
{
    public RecordClientReceiptValidator()
    {
        RuleFor(x => x.ReceiptNumber).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.PaymentMode).IsInEnum();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(80);
    }
}

public static class ClientBillingEndpoints
{
    public static IEndpointRouteBuilder MapClientBillingEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sites/{siteId:guid}/client-invoices")
            .WithTags("Client Billing")
            .RequireAuthorization(PolicyNames.FinanceView);

        group.MapGet("/", async (
            Guid siteId,
            ClientInvoiceStatus? status,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var query = db.ClientInvoices.AsNoTracking().Where(i => i.SiteId == siteId);
            if (status.HasValue) query = query.Where(i => i.Status == status.Value);

            var items = await query
                .OrderByDescending(i => i.InvoiceDate)
                .Select(i => new
                {
                    i.Id,
                    i.InvoiceNumber,
                    i.InvoiceDate,
                    i.DueDate,
                    i.MilestoneTitle,
                    i.BaseAmount,
                    i.GstPercent,
                    i.GstAmount,
                    i.TotalAmount,
                    i.ReceivedAmount,
                    outstandingAmount = i.Status == ClientInvoiceStatus.Voided ? 0m : i.TotalAmount - i.ReceivedAmount,
                    status = i.Status.ToString(),
                    receipts = i.Receipts.OrderBy(r => r.ReceivedDate).Select(r => new
                    {
                        r.Id,
                        r.ReceiptNumber,
                        r.ReceivedDate,
                        r.Amount,
                        paymentMode = r.PaymentMode.ToString(),
                        r.PaymentReference
                    })
                })
                .ToListAsync(ct);

            return Results.Ok(items);
        });

        group.MapPost("/", async (
            Guid siteId,
            CreateClientInvoiceRequest req,
            IValidator<CreateClientInvoiceRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            if (req.DocumentId.HasValue &&
                !await db.SiteDocuments.AsNoTracking().AnyAsync(d =>
                    d.Id == req.DocumentId.Value &&
                    d.SiteId == siteId &&
                    d.UploadStatus == DocumentUploadStatus.Uploaded, ct))
            {
                return Results.BadRequest(new { error = "Uploaded document not found on this site." });
            }

            var invNo = req.InvoiceNumber.Trim().ToUpperInvariant();
            var gstAmount = Math.Round(req.BaseAmount * req.GstPercent / 100m, 2, MidpointRounding.AwayFromZero);
            var total = req.BaseAmount + gstAmount;

            var invoice = new ClientInvoice
            {
                CompanyId = tenant.CompanyId!.Value,
                SiteId = siteId,
                InvoiceNumber = invNo,
                InvoiceDate = req.InvoiceDate,
                DueDate = req.DueDate,
                MilestoneTitle = req.MilestoneTitle.Trim(),
                BaseAmount = req.BaseAmount,
                GstPercent = req.GstPercent,
                GstAmount = gstAmount,
                TotalAmount = total,
                Status = ClientInvoiceStatus.Issued,
                DocumentId = req.DocumentId,
                Notes = req.Notes?.Trim(),
                CreatedByUserId = tenant.UserId!.Value
            };

            db.ClientInvoices.Add(invoice);
            db.LedgerEntries.Add(new LedgerEntry
            {
                CompanyId = tenant.CompanyId!.Value,
                SiteId = siteId,
                EntryType = LedgerEntryType.ClientInvoiceIssued,
                Amount = total,
                EntryDate = req.InvoiceDate,
                ReferenceType = "ClientInvoice",
                ReferenceId = invoice.Id,
                ReferenceNumber = invNo,
                Description = invoice.MilestoneTitle,
                RecordedByUserId = tenant.UserId!.Value
            });

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (FinanceHelpers.IsUniqueViolation(ex))
            {
                return Results.Conflict(new { error = $"Invoice '{invNo}' already exists." });
            }

            return Results.Created($"/api/sites/{siteId}/client-invoices/{invoice.Id}", new
            {
                invoice.Id,
                invoice.InvoiceNumber,
                invoice.TotalAmount,
                status = invoice.Status.ToString()
            });
        }).RequireAuthorization(PolicyNames.FinanceOrOwner);

        group.MapPost("/{invoiceId:guid}/receipts", async (
            Guid siteId,
            Guid invoiceId,
            RecordClientReceiptRequest req,
            IValidator<RecordClientReceiptRequest> validator,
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
            var existing = await db.ClientReceipts.AsNoTracking()
                .FirstOrDefaultAsync(r => r.IdempotencyKey == idemKey, ct);
            if (existing is not null)
                return Results.Ok(new { existing.Id, existing.ReceiptNumber, existing.Amount, alreadyProcessed = true });

            return await FinanceHelpers.ExecuteInTransactionAsync(db, async (tx, token) =>
            {
                var invoice = await db.ClientInvoices.FirstOrDefaultAsync(i => i.SiteId == siteId && i.Id == invoiceId, token);
                if (invoice is null) return Results.NotFound();

                if (invoice.Status is ClientInvoiceStatus.Voided or ClientInvoiceStatus.Paid)
                    return Results.Conflict(new { error = $"Cannot record receipt on a {invoice.Status} invoice." });

                var remaining = invoice.TotalAmount - invoice.ReceivedAmount;
                if (req.Amount > remaining)
                    return Results.BadRequest(new { error = $"Receipt exceeds remaining invoice balance ({remaining:0.00})." });

                var rcptNo = req.ReceiptNumber.Trim().ToUpperInvariant();
                var receipt = new ClientReceipt
                {
                    CompanyId = tenant.CompanyId!.Value,
                    SiteId = siteId,
                    ClientInvoiceId = invoice.Id,
                    ReceiptNumber = rcptNo,
                    ReceivedDate = req.ReceivedDate,
                    Amount = req.Amount,
                    PaymentMode = req.PaymentMode,
                    PaymentReference = req.PaymentReference?.Trim(),
                    Notes = req.Notes?.Trim(),
                    IdempotencyKey = idemKey,
                    RecordedByUserId = tenant.UserId!.Value
                };

                invoice.ReceivedAmount += req.Amount;
                invoice.Status = invoice.ReceivedAmount >= invoice.TotalAmount
                    ? ClientInvoiceStatus.Paid
                    : ClientInvoiceStatus.PartiallyPaid;
                invoice.UpdatedAtUtc = DateTime.UtcNow;

                db.ClientReceipts.Add(receipt);
                db.LedgerEntries.Add(new LedgerEntry
                {
                    CompanyId = tenant.CompanyId!.Value,
                    SiteId = siteId,
                    EntryType = LedgerEntryType.ClientReceiptReceived,
                    Amount = req.Amount,
                    EntryDate = req.ReceivedDate,
                    ReferenceType = "ClientReceipt",
                    ReferenceId = receipt.Id,
                    ReferenceNumber = rcptNo,
                    Description = $"Receipt against {invoice.InvoiceNumber}",
                    RecordedByUserId = tenant.UserId!.Value
                });

                try
                {
                    await db.SaveChangesAsync(token);
                    await tx.CommitAsync(token);
                }
                catch (DbUpdateConcurrencyException)
                {
                    return Results.Conflict(new { error = "Invoice was updated concurrently; refresh and check balance." });
                }
                catch (DbUpdateException ex) when (FinanceHelpers.IsUniqueViolation(ex))
                {
                    return Results.Conflict(new { error = $"Receipt number '{rcptNo}' or idempotency key already exists." });
                }

                return Results.Created($"/api/sites/{siteId}/client-invoices/{invoice.Id}", new
                {
                    receipt.Id,
                    receipt.ReceiptNumber,
                    receipt.Amount,
                    invoiceStatus = invoice.Status.ToString(),
                    outstandingBalance = invoice.TotalAmount - invoice.ReceivedAmount,
                    alreadyProcessed = false
                });
            }, ct);
        }).RequireAuthorization(PolicyNames.FinanceOrOwner);

        group.MapPost("/{invoiceId:guid}/void", async (
            Guid siteId,
            Guid invoiceId,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var invoice = await db.ClientInvoices.FirstOrDefaultAsync(i => i.SiteId == siteId && i.Id == invoiceId, ct);
            if (invoice is null) return Results.NotFound();

            if (invoice.Status != ClientInvoiceStatus.Issued || invoice.ReceivedAmount > 0m)
                return Results.Conflict(new { error = "Only unpaid Issued invoices can be voided." });

            var original = await db.LedgerEntries.AsNoTracking()
                .FirstOrDefaultAsync(l =>
                    l.ReferenceType == "ClientInvoice" &&
                    l.ReferenceId == invoice.Id &&
                    l.EntryType == LedgerEntryType.ClientInvoiceIssued, ct);

            invoice.Status = ClientInvoiceStatus.Voided;
            invoice.UpdatedAtUtc = DateTime.UtcNow;

            db.LedgerEntries.Add(new LedgerEntry
            {
                CompanyId = tenant.CompanyId!.Value,
                SiteId = siteId,
                EntryType = LedgerEntryType.ClientInvoiceVoided,
                Amount = invoice.TotalAmount,
                EntryDate = DateOnly.FromDateTime(DateTime.UtcNow),
                ReferenceType = "ClientInvoice",
                ReferenceId = invoice.Id,
                ReferenceNumber = invoice.InvoiceNumber,
                Description = $"Voided invoice {invoice.InvoiceNumber}",
                ReversalOfEntryId = original?.Id,
                RecordedByUserId = tenant.UserId!.Value
            });

            await db.SaveChangesAsync(ct);
            return Results.Ok(new { invoice.Id, invoice.InvoiceNumber, status = invoice.Status.ToString() });
        }).RequireAuthorization(PolicyNames.OwnerOnly);

        return app;
    }
}