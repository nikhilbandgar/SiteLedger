using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Procurement;

public sealed record UpsertVendorRequest(
    string? VendorCode,
    string Name,
    string? ContactPerson,
    string? Phone,
    string? Email,
    string? Gstin,
    string? Pan,
    string? Address,
    string? City,
    string? State,
    string? Pincode,
    string? BankName,
    string? BankAccountNumber,
    string? BankIfsc,
    int PaymentTermsDays,
    string? Notes,
    bool IsActive = true);

public sealed record QuotationLineInput(
    Guid? MaterialId,
    string ItemDescription,
    string Unit,
    decimal Quantity,
    decimal UnitRate,
    decimal GstPercent);

public sealed record CreateQuotationRequest(
    Guid VendorId,
    Guid? MaterialRequisitionId,
    string? QuotationNumber,
    DateOnly QuotationDate,
    DateOnly? ValidUntil,
    int? DeliveryDays,
    string? PaymentTerms,
    decimal FreightAmount,
    decimal DiscountAmount,
    Guid? SupportingDocumentId,
    string? Notes,
    List<QuotationLineInput> Lines);

public sealed record CreateVendorInvoiceRequest(
    Guid VendorId,
    Guid? PurchaseOrderId,
    Guid? GoodsReceiptNoteId,
    string? InvoiceNumber,
    string? VendorBillRef,
    DateOnly InvoiceDate,
    DateOnly? DueDate,
    decimal TaxableAmount,
    decimal GstAmount,
    decimal OtherChargesAmount,
    decimal DiscountAmount,
    decimal TdsPercent,
    Guid? SupportingDocumentId,
    string? Notes);

public sealed record CreateVendorPaymentRequest(
    string VoucherNumber,
    DateOnly PaidDate,
    decimal Amount,
    PaymentMode PaymentMode,
    string? PaymentReference,
    string? Notes,
    string IdempotencyKey);

public sealed class UpsertVendorValidator : AbstractValidator<UpsertVendorRequest>
{
    public UpsertVendorValidator()
    {
        RuleFor(x => x.VendorCode).MaximumLength(32).When(x => !string.IsNullOrWhiteSpace(x.VendorCode));
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone)
            .MaximumLength(25)
            .Must(v =>
            {
                if (string.IsNullOrWhiteSpace(v)) return true;
                if (!v.All(c => char.IsDigit(c) || c is '+' or '-' or ' ' or '(' or ')')) return false;
                var digits = v.Count(char.IsDigit);
                return digits is >= 10 and <= 15;
            })
            .WithMessage("Enter a valid 10 to 15 digit phone number.");
        RuleFor(x => x.Gstin)
            .Matches("^[A-Za-z0-9]{15}$")
            .When(x => !string.IsNullOrWhiteSpace(x.Gstin))
            .WithMessage("GSTIN must be 15 alphanumeric characters.");
        RuleFor(x => x.Pan)
            .Matches("^[A-Za-z]{5}[0-9]{4}[A-Za-z]$")
            .When(x => !string.IsNullOrWhiteSpace(x.Pan))
            .WithMessage("Enter a valid 10-character PAN.");
        RuleFor(x => x.PaymentTermsDays).InclusiveBetween(0, 365);
    }
}

public sealed class CreateQuotationValidator : AbstractValidator<CreateQuotationRequest>
{
    public CreateQuotationValidator()
    {
        RuleFor(x => x.VendorId).NotEmpty();
        RuleFor(x => x.QuotationNumber).MaximumLength(40).When(x => !string.IsNullOrWhiteSpace(x.QuotationNumber));
        RuleFor(x => x.DeliveryDays).InclusiveBetween(0, 365).When(x => x.DeliveryDays.HasValue);
        RuleFor(x => x.FreightAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DiscountAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.ValidUntil)
            .GreaterThanOrEqualTo(x => x.QuotationDate)
            .When(x => x.ValidUntil.HasValue);
        RuleFor(x => x.Lines).NotEmpty().WithMessage("Add at least one quotation line item.");
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.ItemDescription).NotEmpty().MaximumLength(300);
            line.RuleFor(l => l.Unit).NotEmpty().MaximumLength(24);
            line.RuleFor(l => l.Quantity).GreaterThan(0);
            line.RuleFor(l => l.UnitRate).GreaterThanOrEqualTo(0);
            line.RuleFor(l => l.GstPercent).InclusiveBetween(0m, 28m);
        });
    }
}

public sealed class CreateVendorInvoiceValidator : AbstractValidator<CreateVendorInvoiceRequest>
{
    public CreateVendorInvoiceValidator()
    {
        RuleFor(x => x.VendorId).NotEmpty();
        RuleFor(x => x.InvoiceNumber).MaximumLength(40).When(x => !string.IsNullOrWhiteSpace(x.InvoiceNumber));
        RuleFor(x => x.VendorBillRef).MaximumLength(64);
        RuleFor(x => x.TaxableAmount).GreaterThan(0);
        RuleFor(x => x.GstAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.OtherChargesAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DiscountAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TdsPercent).InclusiveBetween(0m, 20m);
        RuleFor(x => x.DueDate)
            .GreaterThanOrEqualTo(x => x.InvoiceDate)
            .When(x => x.DueDate.HasValue);
    }
}

public sealed class CreateVendorPaymentValidator : AbstractValidator<CreateVendorPaymentRequest>
{
    public CreateVendorPaymentValidator()
    {
        RuleFor(x => x.VoucherNumber).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.PaymentMode).IsInEnum();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(80);
    }
}

public static class VendorEndpoints
{
    private static readonly string[] ProcurementViewRoles =
    [
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.ProjectManager),
        nameof(UserRole.PurchaseManager),
        nameof(UserRole.Storekeeper),
        nameof(UserRole.Accountant)
    ];

    private static readonly string[] ProcurementWriteRoles =
    [
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.ProjectManager),
        nameof(UserRole.PurchaseManager)
    ];

    private static readonly string[] VendorFinanceWriteRoles =
    [
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.Accountant),
        nameof(UserRole.PurchaseManager)
    ];

    private static readonly string[] PaymentRoles =
    [
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.Accountant)
    ];

    private static readonly string[] OwnerRoles =
    [
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin)
    ];

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException pg && pg.SqlState == PostgresErrorCodes.UniqueViolation;

    private static decimal Round2(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    private static string? NormalizePhone(string? v)
    {
        if (string.IsNullOrWhiteSpace(v)) return null;
        var digits = new string(v.Where(char.IsDigit).ToArray());
        return digits.Length == 0 ? null : digits;
    }

    private static async Task<string> GenerateCodeAsync(
        IQueryable<string> existingCodes,
        string prefixBase,
        CancellationToken ct)
    {
        var prefix = $"{prefixBase}-{DateTime.UtcNow.Year}-";
        var matches = await existingCodes.Where(c => c.StartsWith(prefix)).ToListAsync(ct);
        var max = 0;
        foreach (var code in matches)
        {
            if (int.TryParse(code[prefix.Length..], out var n) && n > max) max = n;
        }
        return $"{prefix}{(max + 1):D3}";
    }

    public static IEndpointRouteBuilder MapVendorEndpoints(this IEndpointRouteBuilder app)
    {
        // --- 1. Vendors Master ---
        var vendors = app.MapGroup("/api/vendors")
            .WithTags("Vendors")
            .RequireAuthorization(p => p.RequireRole(ProcurementViewRoles));

        vendors.MapGet("/", async (
            string? search,
            bool? activeOnly,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var query = db.Vendors.AsNoTracking();
            if (activeOnly == true) query = query.Where(v => v.IsActive);
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(v =>
                    v.VendorCode.ToLower().Contains(term) ||
                    v.Name.ToLower().Contains(term) ||
                    (v.Gstin != null && v.Gstin.ToLower().Contains(term)) ||
                    (v.Phone != null && v.Phone.Contains(term)));
            }

            var items = await query
                .OrderBy(v => v.Name)
                .Select(v => new
                {
                    v.Id,
                    v.VendorCode,
                    v.Name,
                    v.ContactPerson,
                    v.Phone,
                    v.Email,
                    v.Gstin,
                    v.Pan,
                    v.Address,
                    v.City,
                    v.State,
                    v.Pincode,
                    v.BankName,
                    v.BankAccountNumber,
                    v.BankIfsc,
                    v.PaymentTermsDays,
                    v.Notes,
                    v.IsActive,
                    invoiceCount = v.Invoices.Count(i => i.Status != VendorInvoiceStatus.Cancelled),
                    totalPayable = v.Invoices
                        .Where(i => i.Status != VendorInvoiceStatus.Cancelled)
                        .Sum(i => (decimal?)i.NetPayableAmount) ?? 0m,
                    totalPaid = v.Invoices
                        .Where(i => i.Status != VendorInvoiceStatus.Cancelled)
                        .Sum(i => (decimal?)i.PaidAmount) ?? 0m,
                    outstandingBalance = v.Invoices
                        .Where(i => i.Status != VendorInvoiceStatus.Cancelled)
                        .Sum(i => (decimal?)(i.NetPayableAmount - i.PaidAmount)) ?? 0m
                })
                .ToListAsync(ct);

            return Results.Ok(items);
        });

        vendors.MapGet("/{id:guid}", async (Guid id, SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var vendor = await db.Vendors.AsNoTracking()
                .Where(v => v.Id == id)
                .Select(v => new
                {
                    v.Id,
                    v.VendorCode,
                    v.Name,
                    v.ContactPerson,
                    v.Phone,
                    v.Email,
                    v.Gstin,
                    v.Pan,
                    v.Address,
                    v.City,
                    v.State,
                    v.Pincode,
                    v.BankName,
                    v.BankAccountNumber,
                    v.BankIfsc,
                    v.PaymentTermsDays,
                    v.Notes,
                    v.IsActive,
                    quotationCount = v.Quotations.Count,
                    invoiceCount = v.Invoices.Count(i => i.Status != VendorInvoiceStatus.Cancelled),
                    totalPayable = v.Invoices
                        .Where(i => i.Status != VendorInvoiceStatus.Cancelled)
                        .Sum(i => (decimal?)i.NetPayableAmount) ?? 0m,
                    totalPaid = v.Invoices
                        .Where(i => i.Status != VendorInvoiceStatus.Cancelled)
                        .Sum(i => (decimal?)i.PaidAmount) ?? 0m,
                    outstandingBalance = v.Invoices
                        .Where(i => i.Status != VendorInvoiceStatus.Cancelled)
                        .Sum(i => (decimal?)(i.NetPayableAmount - i.PaidAmount)) ?? 0m
                })
                .FirstOrDefaultAsync(ct);

            return vendor is null ? Results.NotFound() : Results.Ok(vendor);
        });

        vendors.MapPost("/", async (
            UpsertVendorRequest req,
            IValidator<UpsertVendorRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            var code = string.IsNullOrWhiteSpace(req.VendorCode)
                ? await GenerateCodeAsync(db.Vendors.IgnoreQueryFilters([FilterNames.SoftDelete]).AsNoTracking().Select(v => v.VendorCode), "VND", ct)
                : req.VendorCode.Trim().ToUpperInvariant();

            var gstin = string.IsNullOrWhiteSpace(req.Gstin) ? null : req.Gstin.Trim().ToUpperInvariant();
            if (await db.Vendors.AnyAsync(v => v.VendorCode == code, ct))
                return Results.Conflict(new { error = $"Vendor code '{code}' already exists." });
            if (gstin is not null && await db.Vendors.AnyAsync(v => v.Gstin == gstin, ct))
                return Results.Conflict(new { error = $"GSTIN '{gstin}' is already registered for another vendor." });

            var vendor = new Vendor
            {
                CompanyId = tenant.CompanyId!.Value,
                VendorCode = code,
                Name = req.Name.Trim(),
                ContactPerson = req.ContactPerson?.Trim(),
                Phone = NormalizePhone(req.Phone),
                Email = req.Email?.Trim(),
                Gstin = gstin,
                Pan = string.IsNullOrWhiteSpace(req.Pan) ? null : req.Pan.Trim().ToUpperInvariant(),
                Address = req.Address?.Trim(),
                City = req.City?.Trim(),
                State = req.State?.Trim(),
                Pincode = req.Pincode?.Trim(),
                BankName = req.BankName?.Trim(),
                BankAccountNumber = req.BankAccountNumber?.Trim(),
                BankIfsc = string.IsNullOrWhiteSpace(req.BankIfsc) ? null : req.BankIfsc.Trim().ToUpperInvariant(),
                PaymentTermsDays = req.PaymentTermsDays,
                Notes = req.Notes?.Trim(),
                IsActive = req.IsActive
            };

            db.Vendors.Add(vendor);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                return Results.Conflict(new { error = "Vendor code or GSTIN already exists." });
            }

            return Results.Created($"/api/vendors/{vendor.Id}", new { vendor.Id, vendor.VendorCode, vendor.Name });
        }).RequireAuthorization(p => p.RequireRole(ProcurementWriteRoles));

        vendors.MapPut("/{id:guid}", async (
            Guid id,
            UpsertVendorRequest req,
            IValidator<UpsertVendorRequest> validator,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            var vendor = await db.Vendors.FirstOrDefaultAsync(v => v.Id == id, ct);
            if (vendor is null) return Results.NotFound();

            if (!string.IsNullOrWhiteSpace(req.VendorCode))
            {
                var nextCode = req.VendorCode.Trim().ToUpperInvariant();
                if (nextCode != vendor.VendorCode && await db.Vendors.AnyAsync(v => v.Id != id && v.VendorCode == nextCode, ct))
                    return Results.Conflict(new { error = $"Vendor code '{nextCode}' already exists." });
                vendor.VendorCode = nextCode;
            }

            var gstin = string.IsNullOrWhiteSpace(req.Gstin) ? null : req.Gstin.Trim().ToUpperInvariant();
            if (gstin is not null && await db.Vendors.AnyAsync(v => v.Id != id && v.Gstin == gstin, ct))
                return Results.Conflict(new { error = $"GSTIN '{gstin}' is already registered for another vendor." });

            vendor.Name = req.Name.Trim();
            vendor.ContactPerson = req.ContactPerson?.Trim();
            vendor.Phone = NormalizePhone(req.Phone);
            vendor.Email = req.Email?.Trim();
            vendor.Gstin = gstin;
            vendor.Pan = string.IsNullOrWhiteSpace(req.Pan) ? null : req.Pan.Trim().ToUpperInvariant();
            vendor.Address = req.Address?.Trim();
            vendor.City = req.City?.Trim();
            vendor.State = req.State?.Trim();
            vendor.Pincode = req.Pincode?.Trim();
            vendor.BankName = req.BankName?.Trim();
            vendor.BankAccountNumber = req.BankAccountNumber?.Trim();
            vendor.BankIfsc = string.IsNullOrWhiteSpace(req.BankIfsc) ? null : req.BankIfsc.Trim().ToUpperInvariant();
            vendor.PaymentTermsDays = req.PaymentTermsDays;
            vendor.Notes = req.Notes?.Trim();
            vendor.IsActive = req.IsActive;
            vendor.UpdatedAtUtc = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);
            return Results.Ok(new { vendor.Id, vendor.VendorCode, vendor.Name, vendor.IsActive });
        }).RequireAuthorization(p => p.RequireRole(ProcurementWriteRoles));

        vendors.MapDelete("/{id:guid}", async (Guid id, SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var vendor = await db.Vendors.FirstOrDefaultAsync(v => v.Id == id, ct);
            if (vendor is null) return Results.NotFound();

            vendor.IsDeleted = true;
            vendor.DeletedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization(p => p.RequireRole(OwnerRoles));

        // --- 2. Vendor Quotations & Comparison ---
        var quotations = app.MapGroup("/api/sites/{siteId:guid}/vendor-quotations")
            .WithTags("Vendor Quotations")
            .RequireAuthorization(p => p.RequireRole(ProcurementViewRoles));

        quotations.MapGet("/", async (
            Guid siteId,
            Guid? vendorId,
            Guid? materialRequisitionId,
            VendorQuotationStatus? status,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var query = db.VendorQuotations.AsNoTracking().Where(q => q.SiteId == siteId);
            if (vendorId.HasValue) query = query.Where(q => q.VendorId == vendorId.Value);
            if (materialRequisitionId.HasValue) query = query.Where(q => q.MaterialRequisitionId == materialRequisitionId.Value);
            if (status.HasValue) query = query.Where(q => q.Status == status.Value);

            var items = await query
                .OrderByDescending(q => q.QuotationDate)
                .ThenByDescending(q => q.CreatedAtUtc)
                .Select(q => new
                {
                    q.Id,
                    q.QuotationNumber,
                    q.QuotationDate,
                    q.ValidUntil,
                    q.VendorId,
                    vendorCode = q.Vendor.VendorCode,
                    vendorName = q.Vendor.Name,
                    q.MaterialRequisitionId,
                    requisitionNumber = q.MaterialRequisition != null ? q.MaterialRequisition.RequisitionNumber : null,
                    q.DeliveryDays,
                    q.PaymentTerms,
                    q.SubTotal,
                    q.GstAmount,
                    q.FreightAmount,
                    q.DiscountAmount,
                    q.TotalAmount,
                    status = q.Status.ToString(),
                    q.SupportingDocumentId,
                    q.Notes,
                    lines = q.Lines.Select(l => new
                    {
                        l.Id,
                        l.MaterialId,
                        materialCode = l.Material != null ? l.Material.MaterialCode : null,
                        l.ItemDescription,
                        l.Unit,
                        l.Quantity,
                        l.UnitRate,
                        l.GstPercent,
                        l.TaxAmount,
                        l.LineTotal
                    })
                })
                .ToListAsync(ct);

            return Results.Ok(items);
        });

        quotations.MapGet("/compare", async (
            Guid siteId,
            Guid materialRequisitionId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var quotes = await db.VendorQuotations.AsNoTracking()
                .Where(q => q.SiteId == siteId && q.MaterialRequisitionId == materialRequisitionId)
                .OrderBy(q => q.TotalAmount)
                .Select(q => new
                {
                    q.Id,
                    q.QuotationNumber,
                    q.VendorId,
                    vendorName = q.Vendor.Name,
                    q.QuotationDate,
                    q.ValidUntil,
                    q.DeliveryDays,
                    q.PaymentTerms,
                    q.SubTotal,
                    q.GstAmount,
                    q.FreightAmount,
                    q.DiscountAmount,
                    q.TotalAmount,
                    status = q.Status.ToString(),
                    lines = q.Lines.Select(l => new
                    {
                        l.MaterialId,
                        l.ItemDescription,
                        l.Unit,
                        l.Quantity,
                        l.UnitRate,
                        l.GstPercent,
                        l.TaxAmount,
                        l.LineTotal
                    }).ToList()
                })
                .ToListAsync(ct);

            var eligibleTotals = quotes
                .Where(q => q.status != nameof(VendorQuotationStatus.Rejected))
                .Select(q => q.TotalAmount)
                .ToList();
            var lowestTotal = eligibleTotals.Count > 0 ? eligibleTotals.Min() : (decimal?)null;

            var summary = quotes.Select((q, idx) => new
            {
                rank = idx + 1,
                q.Id,
                q.QuotationNumber,
                q.VendorId,
                q.vendorName,
                q.QuotationDate,
                q.ValidUntil,
                q.DeliveryDays,
                q.PaymentTerms,
                q.SubTotal,
                q.GstAmount,
                q.FreightAmount,
                q.DiscountAmount,
                q.TotalAmount,
                q.status,
                isLowestTotal = lowestTotal.HasValue && q.status != nameof(VendorQuotationStatus.Rejected) && q.TotalAmount == lowestTotal.Value
            });

            var lineRows = quotes
                .SelectMany(q => q.lines.Select(l => new
                {
                    key = l.MaterialId.HasValue
                        ? $"mat:{l.MaterialId.Value}"
                        : $"desc:{l.ItemDescription.Trim().ToLowerInvariant()}",
                    l.MaterialId,
                    l.ItemDescription,
                    l.Unit,
                    l.Quantity,
                    q.Id,
                    q.vendorName,
                    l.UnitRate,
                    l.GstPercent,
                    l.LineTotal
                }))
                .GroupBy(x => x.key)
                .Select(g =>
                {
                    var first = g.First();
                    var minRate = g.Min(x => x.UnitRate);
                    return new
                    {
                        first.MaterialId,
                        first.ItemDescription,
                        first.Unit,
                        minUnitRate = minRate,
                        offers = g.Select(x => new
                        {
                            quotationId = x.Id,
                            x.vendorName,
                            x.Quantity,
                            x.UnitRate,
                            x.GstPercent,
                            x.LineTotal,
                            isLowestRate = x.UnitRate == minRate
                        }).OrderBy(o => o.UnitRate).ToList()
                    };
                })
                .ToList();

            return Results.Ok(new { materialRequisitionId, quotations = summary, lineComparison = lineRows });
        });

        quotations.MapPost("/", async (
            Guid siteId,
            CreateQuotationRequest req,
            IValidator<CreateQuotationRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            if (!await db.Vendors.AsNoTracking().AnyAsync(v => v.Id == req.VendorId && v.IsActive, ct))
                return Results.BadRequest(new { error = "Active vendor not found." });

            if (req.SupportingDocumentId.HasValue &&
                !await db.SiteDocuments.AsNoTracking().AnyAsync(d =>
                    d.Id == req.SupportingDocumentId.Value &&
                    d.SiteId == siteId &&
                    d.UploadStatus == DocumentUploadStatus.Uploaded, ct))
            {
                return Results.BadRequest(new { error = "Uploaded supporting document not found on this site." });
            }
            if (req.MaterialRequisitionId.HasValue &&
    !await db.MaterialRequisitions.AsNoTracking().AnyAsync(r =>
        r.SiteId == siteId && r.Id == req.MaterialRequisitionId.Value, ct))
            {
                return Results.BadRequest(new { error = "Material requisition not found on this site." });
            }

            var lineMatIds = req.Lines.Where(l => l.MaterialId.HasValue).Select(l => l.MaterialId!.Value).Distinct().ToList();
            if (lineMatIds.Count > 0 &&
                await db.Materials.AsNoTracking().CountAsync(m => lineMatIds.Contains(m.Id) && m.IsActive, ct) != lineMatIds.Count)
            {
                return Results.BadRequest(new { error = "One or more linked materials were not found." });
            }

            var qNo = string.IsNullOrWhiteSpace(req.QuotationNumber)
                ? await GenerateCodeAsync(db.VendorQuotations.IgnoreQueryFilters([FilterNames.SoftDelete]).AsNoTracking().Select(q => q.QuotationNumber), "QTN", ct)
                : req.QuotationNumber.Trim().ToUpperInvariant();

            if (await db.VendorQuotations.AnyAsync(q => q.QuotationNumber == qNo, ct))
                return Results.Conflict(new { error = $"Quotation '{qNo}' already exists." });

            var lines = req.Lines.Select(l =>
            {
                var lineBase = Round2(l.Quantity * l.UnitRate);
                var tax = Round2(lineBase * (l.GstPercent / 100m));
                return new VendorQuotationLine
                {
                    CompanyId = tenant.CompanyId!.Value,
                    MaterialId = l.MaterialId,
                    ItemDescription = l.ItemDescription.Trim(),
                    Unit = l.Unit.Trim(),
                    Quantity = l.Quantity,
                    UnitRate = l.UnitRate,
                    GstPercent = l.GstPercent,
                    TaxAmount = tax,
                    LineTotal = lineBase + tax
                };
            }).ToList();

            var subTotal = Round2(lines.Sum(l => Round2(l.Quantity * l.UnitRate)));
            var gstTotal = Round2(lines.Sum(l => l.TaxAmount));
            var total = Round2(subTotal + gstTotal + req.FreightAmount - req.DiscountAmount);
            if (total < 0m)
                return Results.BadRequest(new { error = "Discount exceeds quotation total." });

            var quotation = new VendorQuotation
            {
                CompanyId = tenant.CompanyId!.Value,
                SiteId = siteId,
                VendorId = req.VendorId,
                MaterialRequisitionId = req.MaterialRequisitionId,
                QuotationNumber = qNo,
                QuotationDate = req.QuotationDate,
                ValidUntil = req.ValidUntil,
                DeliveryDays = req.DeliveryDays,
                PaymentTerms = req.PaymentTerms?.Trim(),
                SubTotal = subTotal,
                GstAmount = gstTotal,
                FreightAmount = req.FreightAmount,
                DiscountAmount = req.DiscountAmount,
                TotalAmount = total,
                Status = VendorQuotationStatus.Received,
                SupportingDocumentId = req.SupportingDocumentId,
                Notes = req.Notes?.Trim(),
                CreatedByUserId = tenant.UserId!.Value,
                Lines = lines
            };

            db.VendorQuotations.Add(quotation);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/sites/{siteId}/vendor-quotations/{quotation.Id}", new
            {
                quotation.Id,
                quotation.QuotationNumber,
                quotation.SubTotal,
                quotation.GstAmount,
                quotation.TotalAmount,
                status = quotation.Status.ToString()
            });
        }).RequireAuthorization(p => p.RequireRole(ProcurementWriteRoles));

        quotations.MapPost("/{quotationId:guid}/select", async (
            Guid siteId,
            Guid quotationId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var strategy = db.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);

                var selected = await db.VendorQuotations.FirstOrDefaultAsync(q => q.SiteId == siteId && q.Id == quotationId, ct);
                if (selected is null) return Results.NotFound();

                selected.Status = VendorQuotationStatus.Selected;
                selected.UpdatedAtUtc = DateTime.UtcNow;

                if (selected.MaterialRequisitionId.HasValue)
                {
                    var others = await db.VendorQuotations
                        .Where(q =>
                            q.SiteId == siteId &&
                            q.MaterialRequisitionId == selected.MaterialRequisitionId &&
                            q.Id != selected.Id &&
                            q.Status != VendorQuotationStatus.Rejected)
                        .ToListAsync(ct);

                    foreach (var other in others)
                    {
                        other.Status = VendorQuotationStatus.Rejected;
                        other.UpdatedAtUtc = DateTime.UtcNow;
                    }
                }

                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);

                return Results.Ok(new { selected.Id, selected.QuotationNumber, status = selected.Status.ToString() });
            });
        }).RequireAuthorization(p => p.RequireRole(ProcurementWriteRoles));

        quotations.MapDelete("/{quotationId:guid}", async (
            Guid siteId,
            Guid quotationId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var q = await db.VendorQuotations.FirstOrDefaultAsync(x => x.SiteId == siteId && x.Id == quotationId, ct);
            if (q is null) return Results.NotFound();
            if (q.Status == VendorQuotationStatus.Selected)
                return Results.Conflict(new { error = "Cannot delete a selected quotation." });

            q.IsDeleted = true;
            q.DeletedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization(p => p.RequireRole(ProcurementWriteRoles));
        quotations.MapPost("/{quotationId:guid}/create-po", async (
         Guid siteId,
         Guid quotationId,
         ITenantContext tenant,
         SiteLedgerDbContext db,
         SiteAccessService access,
         CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var strategy = db.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);

                var quote = await db.VendorQuotations
                    .Include(q => q.Vendor)
                    .Include(q => q.Lines)
                    .FirstOrDefaultAsync(q => q.SiteId == siteId && q.Id == quotationId, ct);
                if (quote is null) return Results.NotFound();

                if (quote.Status != VendorQuotationStatus.Selected)
                    return Results.Conflict(new { error = "Select this quotation before generating a PO." });

                if (await db.PurchaseOrders.AnyAsync(p =>
                        p.SiteId == siteId &&
                        p.QuotationId == quote.Id &&
                        p.Status != PurchaseOrderStatus.Cancelled, ct))
                {
                    return Results.Conflict(new { error = "An active PO already exists for this quotation." });
                }

                if (quote.Lines.Any(l => !l.MaterialId.HasValue))
                    return Results.BadRequest(new { error = "Every quotation line must be linked to a material before generating a PO." });

                var matIds = quote.Lines.Select(l => l.MaterialId!.Value).ToList();
                if (matIds.Count != matIds.Distinct().Count())
                    return Results.BadRequest(new { error = "Quotation has duplicate material lines; PO requires one line per material." });

                if (quote.MaterialRequisitionId.HasValue)
                {
                    var pr = await db.MaterialRequisitions
                        .FirstOrDefaultAsync(r => r.SiteId == siteId && r.Id == quote.MaterialRequisitionId.Value, ct);
                    if (pr is not null && pr.Status == MaterialRequisitionStatus.Approved)
                    {
                        pr.Status = MaterialRequisitionStatus.ConvertedToPo;
                        pr.UpdatedAtUtc = DateTime.UtcNow;
                    }
                }

                var poNo = await GenerateCodeAsync(
                    db.PurchaseOrders.IgnoreQueryFilters([FilterNames.SoftDelete]).AsNoTracking().Select(p => p.PoNumber),
                    "PO",
                    ct);

                var subTotal = Round2(quote.Lines.Sum(l => Round2(l.Quantity * l.UnitRate)));
                var distinctGst = quote.Lines.Select(l => l.GstPercent).Distinct().ToList();
                var gstPct = distinctGst.Count == 1
                    ? distinctGst[0]
                    : (subTotal > 0m ? Math.Clamp(Round2(quote.GstAmount / subTotal * 100m), 0m, 28m) : 0m);
                var gstAmount = Round2(subTotal * gstPct / 100m);

                var noteParts = new List<string> { $"Created from quotation {quote.QuotationNumber}." };
                if (distinctGst.Count > 1)
                    noteParts.Add($"Mixed line GST averaged to header {gstPct:0.##}%.");
                if (quote.FreightAmount > 0m || quote.DiscountAmount > 0m)
                    noteParts.Add($"Quote freight {quote.FreightAmount:0.00}, discount {quote.DiscountAmount:0.00} (adjust in invoice if needed).");

                var po = new PurchaseOrder
                {
                    CompanyId = tenant.CompanyId!.Value,
                    SiteId = siteId,
                    RequisitionId = quote.MaterialRequisitionId,
                    VendorId = quote.VendorId,
                    QuotationId = quote.Id,
                    PoNumber = poNo,
                    OrderDate = DateOnly.FromDateTime(DateTime.UtcNow),
                    ExpectedDeliveryDate = quote.DeliveryDays.HasValue
                        ? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(quote.DeliveryDays.Value))
                        : null,
                    SupplierName = quote.Vendor.Name,
                    SupplierPhone = quote.Vendor.Phone,
                    SupplierGstNumber = quote.Vendor.Gstin,
                    GstPercent = gstPct,
                    SubTotalAmount = subTotal,
                    GstAmount = gstAmount,
                    TotalAmount = subTotal + gstAmount,
                    Status = PurchaseOrderStatus.Draft,
                    Notes = string.Join(" ", noteParts),
                    CreatedByUserId = tenant.UserId!.Value,
                    Lines = quote.Lines.Select(l => new PurchaseOrderLine
                    {
                        CompanyId = tenant.CompanyId!.Value,
                        MaterialId = l.MaterialId!.Value,
                        OrderedQuantity = l.Quantity,
                        UnitRate = l.UnitRate
                    }).ToList()
                };

                db.PurchaseOrders.Add(po);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);

                return Results.Created($"/api/sites/{siteId}/purchase-orders/{po.Id}", new
                {
                    po.Id,
                    po.PoNumber,
                    po.TotalAmount,
                    status = po.Status.ToString()
                });
            });
        }).RequireAuthorization(p => p.RequireRole(ProcurementWriteRoles));

        // --- 3. Vendor Invoices & Payments ---
        var invoices = app.MapGroup("/api/sites/{siteId:guid}/vendor-invoices")
            .WithTags("Vendor Invoices & Payments")
            .RequireAuthorization(p => p.RequireRole(ProcurementViewRoles));

        invoices.MapGet("/", async (
            Guid siteId,
            Guid? vendorId,
            Guid? purchaseOrderId,
            VendorInvoiceStatus? status,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var query = db.VendorInvoices.AsNoTracking().Where(i => i.SiteId == siteId);
            if (vendorId.HasValue) query = query.Where(i => i.VendorId == vendorId.Value);
            if (purchaseOrderId.HasValue) query = query.Where(i => i.PurchaseOrderId == purchaseOrderId.Value);
            if (status.HasValue) query = query.Where(i => i.Status == status.Value);

            var items = await query
                .OrderByDescending(i => i.InvoiceDate)
                .ThenByDescending(i => i.CreatedAtUtc)
                .Select(i => new
                {
                    i.Id,
                    i.InvoiceNumber,
                    i.VendorBillRef,
                    i.InvoiceDate,
                    i.DueDate,
                    i.VendorId,
                    vendorCode = i.Vendor.VendorCode,
                    vendorName = i.Vendor.Name,
                    i.PurchaseOrderId,
                    poNumber = i.PurchaseOrder != null ? i.PurchaseOrder.PoNumber : null,
                    i.GoodsReceiptNoteId,
                    grnNumber = i.GoodsReceiptNote != null ? i.GoodsReceiptNote.GrnNumber : null,
                    i.TaxableAmount,
                    i.GstAmount,
                    i.OtherChargesAmount,
                    i.DiscountAmount,
                    i.TotalAmount,
                    i.TdsPercent,
                    i.TdsAmount,
                    i.NetPayableAmount,
                    i.PaidAmount,
                    balanceDue = i.NetPayableAmount - i.PaidAmount,
                    status = i.Status.ToString(),
                    i.SupportingDocumentId,
                    i.Notes,
                    payments = i.Payments.OrderBy(p => p.PaidDate).Select(p => new
                    {
                        p.Id,
                        p.VoucherNumber,
                        p.PaidDate,
                        p.Amount,
                        paymentMode = p.PaymentMode.ToString(),
                        p.PaymentReference,
                        p.Notes
                    })
                })
                .ToListAsync(ct);

            return Results.Ok(items);
        });

        invoices.MapPost("/", async (
            Guid siteId,
            CreateVendorInvoiceRequest req,
            IValidator<CreateVendorInvoiceRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            if (!await db.Vendors.AsNoTracking().AnyAsync(v => v.Id == req.VendorId && v.IsActive, ct))
                return Results.BadRequest(new { error = "Active vendor not found." });

            if (req.SupportingDocumentId.HasValue &&
                !await db.SiteDocuments.AsNoTracking().AnyAsync(d =>
                    d.Id == req.SupportingDocumentId.Value &&
                    d.SiteId == siteId &&
                    d.UploadStatus == DocumentUploadStatus.Uploaded, ct))
            {
                return Results.BadRequest(new { error = "Uploaded supporting document not found on this site." });
            }
            if (req.PurchaseOrderId.HasValue)
            {
                var po = await db.PurchaseOrders.AsNoTracking()
                    .FirstOrDefaultAsync(p => p.SiteId == siteId && p.Id == req.PurchaseOrderId.Value, ct);
                if (po is null)
                    return Results.BadRequest(new { error = "Purchase order not found on this site." });
                if (po.VendorId.HasValue && po.VendorId.Value != req.VendorId)
                    return Results.BadRequest(new { error = "Invoice vendor does not match the linked purchase order." });
            }

            if (req.GoodsReceiptNoteId.HasValue)
            {
                var grn = await db.GoodsReceiptNotes.AsNoTracking()
                    .FirstOrDefaultAsync(g => g.SiteId == siteId && g.Id == req.GoodsReceiptNoteId.Value, ct);
                if (grn is null)
                    return Results.BadRequest(new { error = "GRN not found on this site." });
                if (req.PurchaseOrderId.HasValue && grn.PurchaseOrderId.HasValue && grn.PurchaseOrderId != req.PurchaseOrderId)
                    return Results.BadRequest(new { error = "GRN does not belong to the selected purchase order." });
            }

            var invNo = string.IsNullOrWhiteSpace(req.InvoiceNumber)
                ? await GenerateCodeAsync(db.VendorInvoices.IgnoreQueryFilters([FilterNames.SoftDelete]).AsNoTracking().Select(i => i.InvoiceNumber), "VINV", ct)
                : req.InvoiceNumber.Trim().ToUpperInvariant();

            var billRef = string.IsNullOrWhiteSpace(req.VendorBillRef) ? null : req.VendorBillRef.Trim();

            if (await db.VendorInvoices.AnyAsync(i => i.InvoiceNumber == invNo, ct))
                return Results.Conflict(new { error = $"Vendor invoice '{invNo}' already exists." });
            if (billRef is not null && await db.VendorInvoices.AnyAsync(i => i.VendorId == req.VendorId && i.VendorBillRef == billRef, ct))
                return Results.Conflict(new { error = $"Vendor bill reference '{billRef}' is already recorded for this vendor." });

            var total = Round2(req.TaxableAmount + req.GstAmount + req.OtherChargesAmount - req.DiscountAmount);
            var tds = Round2(req.TaxableAmount * (req.TdsPercent / 100m));
            var netPayable = Round2(total - tds);
            if (netPayable < 0m)
                return Results.BadRequest(new { error = "Discount and TDS exceed the invoice total." });

            var invoice = new VendorInvoice
            {
                CompanyId = tenant.CompanyId!.Value,
                SiteId = siteId,
                VendorId = req.VendorId,
                PurchaseOrderId = req.PurchaseOrderId,
                GoodsReceiptNoteId = req.GoodsReceiptNoteId,
                InvoiceNumber = invNo,
                VendorBillRef = billRef,
                InvoiceDate = req.InvoiceDate,
                DueDate = req.DueDate,
                TaxableAmount = req.TaxableAmount,
                GstAmount = req.GstAmount,
                OtherChargesAmount = req.OtherChargesAmount,
                DiscountAmount = req.DiscountAmount,
                TotalAmount = total,
                TdsPercent = req.TdsPercent,
                TdsAmount = tds,
                NetPayableAmount = netPayable,
                Status = VendorInvoiceStatus.Pending,
                SupportingDocumentId = req.SupportingDocumentId,
                Notes = req.Notes?.Trim(),
                CreatedByUserId = tenant.UserId!.Value
            };

            db.VendorInvoices.Add(invoice);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                return Results.Conflict(new { error = "Duplicate vendor invoice number or bill reference." });
            }

            return Results.Created($"/api/sites/{siteId}/vendor-invoices/{invoice.Id}", new
            {
                invoice.Id,
                invoice.InvoiceNumber,
                invoice.TotalAmount,
                invoice.TdsAmount,
                invoice.NetPayableAmount,
                status = invoice.Status.ToString()
            });
        }).RequireAuthorization(p => p.RequireRole(VendorFinanceWriteRoles));

        invoices.MapPost("/{invoiceId:guid}/cancel", async (
            Guid siteId,
            Guid invoiceId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var invoice = await db.VendorInvoices.FirstOrDefaultAsync(i => i.SiteId == siteId && i.Id == invoiceId, ct);
            if (invoice is null) return Results.NotFound();
            if (invoice.PaidAmount > 0m)
                return Results.Conflict(new { error = "Cannot cancel a vendor invoice that already has recorded payments." });

            invoice.Status = VendorInvoiceStatus.Cancelled;
            invoice.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { invoice.Id, invoice.InvoiceNumber, status = invoice.Status.ToString() });
        }).RequireAuthorization(p => p.RequireRole(PaymentRoles));

        invoices.MapPost("/{invoiceId:guid}/payments", async (
            Guid siteId,
            Guid invoiceId,
            CreateVendorPaymentRequest req,
            IValidator<CreateVendorPaymentRequest> validator,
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
            var existing = await db.VendorPayments.AsNoTracking()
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

            var strategy = db.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);

                var invoice = await db.VendorInvoices.FirstOrDefaultAsync(i => i.SiteId == siteId && i.Id == invoiceId, ct);
                if (invoice is null) return Results.NotFound();

                if (invoice.Status is VendorInvoiceStatus.Cancelled or VendorInvoiceStatus.Disputed)
                    return Results.Conflict(new { error = $"Cannot record payment against a {invoice.Status} invoice." });

                var remaining = invoice.NetPayableAmount - invoice.PaidAmount;
                if (req.Amount > remaining)
                    return Results.BadRequest(new { error = $"Payment exceeds remaining balance ({remaining:0.00})." });

                var voucher = req.VoucherNumber.Trim().ToUpperInvariant();
                var payment = new VendorPayment
                {
                    CompanyId = tenant.CompanyId!.Value,
                    SiteId = siteId,
                    VendorId = invoice.VendorId,
                    VendorInvoiceId = invoice.Id,
                    VoucherNumber = voucher,
                    PaidDate = req.PaidDate,
                    Amount = req.Amount,
                    PaymentMode = req.PaymentMode,
                    PaymentReference = req.PaymentReference?.Trim(),
                    Notes = req.Notes?.Trim(),
                    IdempotencyKey = idemKey,
                    RecordedByUserId = tenant.UserId!.Value
                };

                invoice.PaidAmount = Round2(invoice.PaidAmount + req.Amount);
                invoice.Status = invoice.PaidAmount >= invoice.NetPayableAmount
                    ? VendorInvoiceStatus.Paid
                    : VendorInvoiceStatus.PartiallyPaid;
                invoice.UpdatedAtUtc = DateTime.UtcNow;

                db.VendorPayments.Add(payment);
                try
                {
                    await db.SaveChangesAsync(ct);
                    await tx.CommitAsync(ct);
                }
                catch (DbUpdateException ex) when (IsUniqueViolation(ex))
                {
                    return Results.Conflict(new { error = $"Voucher number '{voucher}' or idempotency key already exists." });
                }

                return Results.Created($"/api/sites/{siteId}/vendor-invoices/{invoice.Id}", new
                {
                    payment.Id,
                    payment.VoucherNumber,
                    payment.Amount,
                    invoiceStatus = invoice.Status.ToString(),
                    remainingBalance = invoice.NetPayableAmount - invoice.PaidAmount,
                    alreadyProcessed = false
                });
            });
        }).RequireAuthorization(p => p.RequireRole(PaymentRoles));

        return app;
    }
}