using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Features.Finance;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Materials;

public sealed record RequisitionLineInput(Guid MaterialId, decimal RequestedQuantity, string? Notes = null);
public sealed record CreateRequisitionRequest(
    string RequisitionNumber,
    DateOnly RequestDate,
    DateOnly? RequiredByDate,
    string? Purpose,
    List<RequisitionLineInput> Lines);
public sealed record RejectRequisitionRequest(string Reason);
public sealed record RejectPurchaseOrderRequest(string Reason);

public sealed record PurchaseOrderLineInput(Guid MaterialId, decimal OrderedQuantity, decimal UnitRate);
public sealed record CreatePurchaseOrderRequest(
    Guid? RequisitionId,
    string PoNumber,
    DateOnly OrderDate,
    DateOnly? ExpectedDeliveryDate,
    string SupplierName,
    string? SupplierPhone,
    string? SupplierGstNumber,
    decimal GstPercent,
    string? Notes,
    List<PurchaseOrderLineInput> Lines,
    Guid? VendorId = null,
    Guid? QuotationId = null);

public sealed record GrnLineInput(
    Guid? PurchaseOrderLineId,
    Guid MaterialId,
    decimal ReceivedQuantity,
    decimal? UnitRate,
    string? BatchOrLot = null);
public sealed record CreateGrnRequest(
    Guid? PurchaseOrderId,
    string GrnNumber,
    DateOnly ReceivedDate,
    string? SupplierName,
    string? ChallanNumber,
    string? VehicleNumber,
    Guid? ChallanDocumentId,
    string? Remarks,
    string IdempotencyKey,
    List<GrnLineInput> Lines);

public sealed class CreateRequisitionValidator : AbstractValidator<CreateRequisitionRequest>
{
    public CreateRequisitionValidator()
    {
        RuleFor(x => x.RequisitionNumber).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Lines).NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(l =>
        {
            l.RuleFor(i => i.MaterialId).NotEmpty();
            l.RuleFor(i => i.RequestedQuantity).GreaterThan(0);
        });
    }
}

public sealed class CreatePurchaseOrderValidator : AbstractValidator<CreatePurchaseOrderRequest>
{
    public CreatePurchaseOrderValidator()
    {
        RuleFor(x => x.PoNumber).NotEmpty().MaximumLength(40);
        RuleFor(x => x.SupplierName).MaximumLength(160);
        RuleFor(x => x.SupplierName).NotEmpty().When(x => !x.VendorId.HasValue)
            .WithMessage("Select a Vendor or enter SupplierName.");
        RuleFor(x => x.GstPercent).InclusiveBetween(0m, 28m);
        RuleFor(x => x.Lines).NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(l =>
        {
            l.RuleFor(i => i.MaterialId).NotEmpty();
            l.RuleFor(i => i.OrderedQuantity).GreaterThan(0);
            l.RuleFor(i => i.UnitRate).GreaterThanOrEqualTo(0);
        });
    }
}

public sealed class CreateGrnValidator : AbstractValidator<CreateGrnRequest>
{
    public CreateGrnValidator()
    {
        RuleFor(x => x.GrnNumber).NotEmpty().MaximumLength(40);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Lines).NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(l =>
        {
            l.RuleFor(i => i.MaterialId).NotEmpty();
            l.RuleFor(i => i.ReceivedQuantity).GreaterThan(0);
            l.RuleFor(i => i.UnitRate).GreaterThanOrEqualTo(0).When(i => i.UnitRate.HasValue);
        });
    }
}

public static class ProcurementEndpoints
{
    private static readonly string[] PoManageRoles =
    [
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.ProjectManager),
        nameof(UserRole.PurchaseManager)
    ];

    public static IEndpointRouteBuilder MapProcurementEndpoints(this IEndpointRouteBuilder app)
    {
        // --- 1. Purchase Requisitions (PR) ---
        var prs = app.MapGroup("/api/sites/{siteId:guid}/requisitions")
            .WithTags("Material Requisitions (PR)")
            .RequireAuthorization();

        prs.MapGet("/", async (
            Guid siteId,
            MaterialRequisitionStatus? status,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var query = db.MaterialRequisitions.AsNoTracking().Where(r => r.SiteId == siteId);
            if (status.HasValue) query = query.Where(r => r.Status == status.Value);

            var items = await query
                .OrderByDescending(r => r.RequestDate)
                .ThenByDescending(r => r.CreatedAtUtc)
                .Select(r => new
                {
                    r.Id,
                    r.RequisitionNumber,
                    r.RequestDate,
                    r.RequiredByDate,
                    r.Purpose,
                    status = r.Status.ToString(),
                    lineCount = r.Lines.Count,
                    r.RequestedByUserId,
                    r.ApprovedByUserId,
                    r.RejectionReason
                })
                .ToListAsync(ct);

            return Results.Ok(items);
        });

        prs.MapGet("/{reqId:guid}", async (
            Guid siteId,
            Guid reqId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var pr = await db.MaterialRequisitions.AsNoTracking()
                .Where(r => r.SiteId == siteId && r.Id == reqId)
                .Select(r => new
                {
                    r.Id,
                    r.RequisitionNumber,
                    r.RequestDate,
                    r.RequiredByDate,
                    r.Purpose,
                    status = r.Status.ToString(),
                    r.RequestedByUserId,
                    r.SubmittedAtUtc,
                    r.ApprovedByUserId,
                    r.ApprovedAtUtc,
                    r.RejectionReason,
                    lines = r.Lines.Select(l => new
                    {
                        l.Id,
                        l.MaterialId,
                        materialCode = l.Material.MaterialCode,
                        materialName = l.Material.Name,
                        unit = l.Material.Unit,
                        l.RequestedQuantity,
                        l.Notes
                    })
                })
                .FirstOrDefaultAsync(ct);

            return pr is null ? Results.NotFound() : Results.Ok(pr);
        });

        prs.MapPost("/", async (
            Guid siteId,
            CreateRequisitionRequest req,
            IValidator<CreateRequisitionRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var matIds = req.Lines.Select(l => l.MaterialId).Distinct().ToList();
            if (matIds.Count != req.Lines.Count)
                return Results.BadRequest(new { error = "Duplicate MaterialId lines are not allowed in one requisition." });

            var validMats = await db.Materials.AsNoTracking().CountAsync(m => matIds.Contains(m.Id) && m.IsActive, ct);
            if (validMats != matIds.Count)
                return Results.BadRequest(new { error = "One or more active materials were not found." });

            var prNo = req.RequisitionNumber.Trim().ToUpperInvariant();
            if (await db.MaterialRequisitions.IgnoreQueryFilters([FilterNames.SoftDelete])
                .AnyAsync(r => r.RequisitionNumber == prNo, ct))
            {
                return Results.Conflict(new { error = $"Requisition '{prNo}' already exists." });
            }

            var pr = new MaterialRequisition
            {
                CompanyId = tenant.CompanyId!.Value,
                SiteId = siteId,
                RequisitionNumber = prNo,
                RequestDate = req.RequestDate,
                RequiredByDate = req.RequiredByDate,
                Purpose = req.Purpose?.Trim(),
                Status = MaterialRequisitionStatus.Draft,
                RequestedByUserId = tenant.UserId!.Value,
                Lines = req.Lines.Select(l => new MaterialRequisitionLine
                {
                    CompanyId = tenant.CompanyId!.Value,
                    MaterialId = l.MaterialId,
                    RequestedQuantity = l.RequestedQuantity,
                    Notes = l.Notes?.Trim()
                }).ToList()
            };

            db.MaterialRequisitions.Add(pr);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/sites/{siteId}/requisitions/{pr.Id}", new
            {
                pr.Id,
                pr.RequisitionNumber,
                status = pr.Status.ToString()
            });
        }).RequireAuthorization(PolicyNames.StoreWrite);

        prs.MapPost("/{reqId:guid}/submit", async (
            Guid siteId,
            Guid reqId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var pr = await db.MaterialRequisitions.FirstOrDefaultAsync(r => r.SiteId == siteId && r.Id == reqId, ct);
            if (pr is null) return Results.NotFound();

            if (pr.Status != MaterialRequisitionStatus.Draft)
                return Results.Conflict(new { error = $"Only Draft requisitions can be submitted (current: {pr.Status})." });

            pr.Status = MaterialRequisitionStatus.Submitted;
            pr.SubmittedAtUtc = DateTime.UtcNow;
            pr.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            return Results.Ok(new { pr.Id, pr.RequisitionNumber, status = pr.Status.ToString() });
        }).RequireAuthorization(PolicyNames.StoreWrite);

        // Maker-Checker: requester cannot approve their own PR (Owner / SuperAdmin override)
        prs.MapPost("/{reqId:guid}/approve", async (
            Guid siteId,
            Guid reqId,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var pr = await db.MaterialRequisitions.FirstOrDefaultAsync(r => r.SiteId == siteId && r.Id == reqId, ct);
            if (pr is null) return Results.NotFound();

            if (pr.Status != MaterialRequisitionStatus.Submitted)
                return Results.Conflict(new { error = "Only Submitted requisitions can be approved." });

            if (pr.RequestedByUserId == tenant.UserId && tenant.Role is not (UserRole.Owner or UserRole.SuperAdmin))
                return Results.Conflict(new { error = "Maker-Checker violation: you cannot approve a requisition you created." });

            pr.Status = MaterialRequisitionStatus.Approved;
            pr.ApprovedByUserId = tenant.UserId;
            pr.ApprovedAtUtc = DateTime.UtcNow;
            pr.UpdatedAtUtc = DateTime.UtcNow;

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Results.Conflict(new { error = "Requisition was updated concurrently; refresh and retry." });
            }

            return Results.Ok(new { pr.Id, pr.RequisitionNumber, status = pr.Status.ToString(), pr.ApprovedAtUtc });
        }).RequireAuthorization(p => p.RequireRole(PoManageRoles));

        prs.MapPost("/{reqId:guid}/reject", async (
            Guid siteId,
            Guid reqId,
            RejectRequisitionRequest req,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var pr = await db.MaterialRequisitions.FirstOrDefaultAsync(r => r.SiteId == siteId && r.Id == reqId, ct);
            if (pr is null) return Results.NotFound();

            if (pr.Status != MaterialRequisitionStatus.Submitted)
                return Results.Conflict(new { error = "Only Submitted requisitions can be rejected." });

            pr.Status = MaterialRequisitionStatus.Rejected;
            pr.RejectionReason = string.IsNullOrWhiteSpace(req.Reason) ? "Rejected" : req.Reason.Trim();
            pr.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            return Results.Ok(new { pr.Id, pr.RequisitionNumber, status = pr.Status.ToString() });
        }).RequireAuthorization(p => p.RequireRole(PoManageRoles));

        // --- 2. Purchase Orders (PO) ---
        var pos = app.MapGroup("/api/sites/{siteId:guid}/purchase-orders")
            .WithTags("Purchase Orders (PO)")
            .RequireAuthorization();

        pos.MapGet("/", async (
            Guid siteId,
            PurchaseOrderStatus? status,
            Guid? vendorId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var query = db.PurchaseOrders.AsNoTracking().Where(p => p.SiteId == siteId);
            if (status.HasValue) query = query.Where(p => p.Status == status.Value);
            if (vendorId.HasValue) query = query.Where(p => p.VendorId == vendorId.Value);

            var items = await query
                .OrderByDescending(p => p.OrderDate)
                .ThenByDescending(p => p.CreatedAtUtc)
                .Select(p => new
                {
                    p.Id,
                    p.PoNumber,
                    p.RequisitionId,
                    requisitionNumber = p.Requisition != null ? p.Requisition.RequisitionNumber : null,
                    p.VendorId,
                    vendorCode = p.Vendor != null ? p.Vendor.VendorCode : null,
                    p.QuotationId,
                    quotationNumber = p.Quotation != null ? p.Quotation.QuotationNumber : null,
                    p.OrderDate,
                    p.ExpectedDeliveryDate,
                    p.SupplierName,
                    p.SubTotalAmount,
                    p.GstPercent,
                    p.GstAmount,
                    p.TotalAmount,
                    status = p.Status.ToString(),
                    p.CreatedByUserId,
                    p.ApprovedByUserId,
                    p.ApprovedAtUtc,
                    p.RejectionReason,
                    lineCount = p.Lines.Count,
                    grnCount = p.Grns.Count
                })
                .ToListAsync(ct);

            return Results.Ok(items);
        });

        pos.MapGet("/{poId:guid}", async (
            Guid siteId,
            Guid poId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var po = await db.PurchaseOrders.AsNoTracking()
                .Where(p => p.SiteId == siteId && p.Id == poId)
                .Select(p => new
                {
                    p.Id,
                    p.PoNumber,
                    p.RequisitionId,
                    requisitionNumber = p.Requisition != null ? p.Requisition.RequisitionNumber : null,
                    p.VendorId,
                    vendorCode = p.Vendor != null ? p.Vendor.VendorCode : null,
                    p.QuotationId,
                    quotationNumber = p.Quotation != null ? p.Quotation.QuotationNumber : null,
                    p.OrderDate,
                    p.ExpectedDeliveryDate,
                    p.SupplierName,
                    p.SupplierPhone,
                    p.SupplierGstNumber,
                    p.GstPercent,
                    p.SubTotalAmount,
                    p.GstAmount,
                    p.TotalAmount,
                    status = p.Status.ToString(),
                    p.Notes,
                    p.CreatedByUserId,
                    p.ApprovedByUserId,
                    p.ApprovedAtUtc,
                    p.RejectionReason,
                    p.IssuedAtUtc,
                    lines = p.Lines.Select(l => new
                    {
                        l.Id,
                        l.MaterialId,
                        materialCode = l.Material.MaterialCode,
                        materialName = l.Material.Name,
                        unit = l.Material.Unit,
                        l.OrderedQuantity,
                        l.ReceivedQuantity,
                        pendingQuantity = l.OrderedQuantity - l.ReceivedQuantity,
                        l.UnitRate,
                        lineAmount = l.OrderedQuantity * l.UnitRate
                    }),
                    grns = p.Grns.OrderByDescending(g => g.ReceivedDate).Select(g => new
                    {
                        g.Id,
                        g.GrnNumber,
                        g.ReceivedDate,
                        g.ChallanNumber,
                        g.VehicleNumber
                    })
                })
                .FirstOrDefaultAsync(ct);

            return po is null ? Results.NotFound() : Results.Ok(po);
        });

        pos.MapPost("/", async (
            Guid siteId,
            CreatePurchaseOrderRequest req,
            IValidator<CreatePurchaseOrderRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var matIds = req.Lines.Select(l => l.MaterialId).Distinct().ToList();
            if (matIds.Count != req.Lines.Count)
                return Results.BadRequest(new { error = "Duplicate MaterialId lines are not allowed in one PO." });

            var validMats = await db.Materials.AsNoTracking().CountAsync(m => matIds.Contains(m.Id) && m.IsActive, ct);
            if (validMats != matIds.Count)
                return Results.BadRequest(new { error = "One or more active materials were not found." });

            Vendor? vendor = null;
            if (req.VendorId.HasValue)
            {
                vendor = await db.Vendors.AsNoTracking()
                    .FirstOrDefaultAsync(v => v.Id == req.VendorId.Value && v.IsActive, ct);
                if (vendor is null)
                    return Results.BadRequest(new { error = "Active vendor not found." });
            }

            if (req.QuotationId.HasValue)
            {
                var quote = await db.VendorQuotations.AsNoTracking()
                    .FirstOrDefaultAsync(q => q.SiteId == siteId && q.Id == req.QuotationId.Value, ct);
                if (quote is null)
                    return Results.BadRequest(new { error = "Vendor quotation not found on this site." });
                if (quote.Status == VendorQuotationStatus.Rejected)
                    return Results.Conflict(new { error = "Cannot create a PO from a rejected quotation." });
                if (vendor is not null && quote.VendorId != vendor.Id)
                    return Results.BadRequest(new { error = "Selected vendor does not match the linked quotation." });
            }

            var supplierName = string.IsNullOrWhiteSpace(req.SupplierName)
                ? vendor!.Name
                : req.SupplierName.Trim();
            var supplierPhone = string.IsNullOrWhiteSpace(req.SupplierPhone)
                ? vendor?.Phone
                : req.SupplierPhone.Trim();
            var supplierGst = string.IsNullOrWhiteSpace(req.SupplierGstNumber)
                ? vendor?.Gstin
                : req.SupplierGstNumber.Trim().ToUpperInvariant();

            return await FinanceHelpers.ExecuteInTransactionAsync(db, async (tx, token) =>
            {
                var poNo = req.PoNumber.Trim().ToUpperInvariant();
                if (await db.PurchaseOrders.IgnoreQueryFilters([FilterNames.SoftDelete]).AnyAsync(p => p.PoNumber == poNo, token))
                    return Results.Conflict(new { error = $"PO '{poNo}' already exists." });

                if (req.RequisitionId.HasValue)
                {
                    var pr = await db.MaterialRequisitions
                        .FirstOrDefaultAsync(r => r.SiteId == siteId && r.Id == req.RequisitionId.Value, token);
                    if (pr is null)
                        return Results.BadRequest(new { error = "Requisition not found on this site." });
                    if (pr.Status != MaterialRequisitionStatus.Approved)
                        return Results.Conflict(new { error = $"Requisition must be Approved before converting to PO (current: {pr.Status})." });

                    pr.Status = MaterialRequisitionStatus.ConvertedToPo;
                    pr.UpdatedAtUtc = DateTime.UtcNow;
                }

                var subTotal = req.Lines.Sum(l => Math.Round(l.OrderedQuantity * l.UnitRate, 2, MidpointRounding.AwayFromZero));
                var gstAmount = Math.Round(subTotal * req.GstPercent / 100m, 2, MidpointRounding.AwayFromZero);

                var po = new PurchaseOrder
                {
                    CompanyId = tenant.CompanyId!.Value,
                    SiteId = siteId,
                    RequisitionId = req.RequisitionId,
                    VendorId = vendor?.Id,
                    QuotationId = req.QuotationId,
                    PoNumber = poNo,
                    OrderDate = req.OrderDate,
                    ExpectedDeliveryDate = req.ExpectedDeliveryDate,
                    SupplierName = supplierName,
                    SupplierPhone = supplierPhone,
                    SupplierGstNumber = supplierGst,
                    GstPercent = req.GstPercent,
                    SubTotalAmount = subTotal,
                    GstAmount = gstAmount,
                    TotalAmount = subTotal + gstAmount,
                    Status = PurchaseOrderStatus.Draft,
                    Notes = req.Notes?.Trim(),
                    CreatedByUserId = tenant.UserId!.Value,
                    Lines = req.Lines.Select(l => new PurchaseOrderLine
                    {
                        CompanyId = tenant.CompanyId!.Value,
                        MaterialId = l.MaterialId,
                        OrderedQuantity = l.OrderedQuantity,
                        UnitRate = l.UnitRate
                    }).ToList()
                };

                db.PurchaseOrders.Add(po);

                try
                {
                    await db.SaveChangesAsync(token);
                    await tx.CommitAsync(token);
                }
                catch (DbUpdateConcurrencyException)
                {
                    return Results.Conflict(new { error = "Requisition was updated concurrently; refresh and retry." });
                }
                catch (DbUpdateException ex) when (FinanceHelpers.IsUniqueViolation(ex))
                {
                    return Results.Conflict(new { error = $"PO '{poNo}' already exists." });
                }

                return Results.Created($"/api/sites/{siteId}/purchase-orders/{po.Id}", new
                {
                    po.Id,
                    po.PoNumber,
                    po.TotalAmount,
                    status = po.Status.ToString()
                });
            }, ct);
        }).RequireAuthorization(p => p.RequireRole(PoManageRoles));

        pos.MapPost("/{poId:guid}/submit", async (
            Guid siteId,
            Guid poId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var po = await db.PurchaseOrders.FirstOrDefaultAsync(p => p.SiteId == siteId && p.Id == poId, ct);
            if (po is null) return Results.NotFound();

            if (po.Status is not (PurchaseOrderStatus.Draft or PurchaseOrderStatus.Rejected))
                return Results.Conflict(new { error = $"Only Draft or Rejected POs can be submitted for approval (current: {po.Status})." });

            po.Status = PurchaseOrderStatus.PendingApproval;
            po.RejectionReason = null;
            po.UpdatedAtUtc = DateTime.UtcNow;

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Results.Conflict(new { error = "PO was updated concurrently; refresh and retry." });
            }

            return Results.Ok(new { po.Id, po.PoNumber, status = po.Status.ToString() });
        }).RequireAuthorization(p => p.RequireRole(PoManageRoles));

        pos.MapPost("/{poId:guid}/approve", async (
            Guid siteId,
            Guid poId,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var po = await db.PurchaseOrders.FirstOrDefaultAsync(p => p.SiteId == siteId && p.Id == poId, ct);
            if (po is null) return Results.NotFound();

            if (po.Status != PurchaseOrderStatus.PendingApproval)
                return Results.Conflict(new { error = $"Only PendingApproval POs can be approved (current: {po.Status})." });

            if (po.CreatedByUserId == tenant.UserId && tenant.Role is not (UserRole.Owner or UserRole.SuperAdmin))
                return Results.Conflict(new { error = "Maker-Checker violation: you cannot approve a PO you created." });

            po.Status = PurchaseOrderStatus.Approved;
            po.ApprovedByUserId = tenant.UserId;
            po.ApprovedAtUtc = DateTime.UtcNow;
            po.UpdatedAtUtc = DateTime.UtcNow;

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Results.Conflict(new { error = "PO was updated concurrently; refresh and retry." });
            }

            return Results.Ok(new { po.Id, po.PoNumber, status = po.Status.ToString(), po.ApprovedAtUtc });
        }).RequireAuthorization(p => p.RequireRole(PoManageRoles));

        pos.MapPost("/{poId:guid}/reject", async (
            Guid siteId,
            Guid poId,
            RejectPurchaseOrderRequest req,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var po = await db.PurchaseOrders.FirstOrDefaultAsync(p => p.SiteId == siteId && p.Id == poId, ct);
            if (po is null) return Results.NotFound();

            if (po.Status != PurchaseOrderStatus.PendingApproval)
                return Results.Conflict(new { error = $"Only PendingApproval POs can be rejected (current: {po.Status})." });

            po.Status = PurchaseOrderStatus.Rejected;
            po.RejectionReason = string.IsNullOrWhiteSpace(req.Reason) ? "Rejected during review" : req.Reason.Trim();
            po.UpdatedAtUtc = DateTime.UtcNow;

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Results.Conflict(new { error = "PO was updated concurrently; refresh and retry." });
            }

            return Results.Ok(new { po.Id, po.PoNumber, status = po.Status.ToString(), po.RejectionReason });
        }).RequireAuthorization(p => p.RequireRole(PoManageRoles));

        pos.MapPost("/{poId:guid}/issue", async (
            Guid siteId,
            Guid poId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var po = await db.PurchaseOrders.FirstOrDefaultAsync(p => p.SiteId == siteId && p.Id == poId, ct);
            if (po is null) return Results.NotFound();

            if (po.Status != PurchaseOrderStatus.Approved)
                return Results.Conflict(new { error = $"Only Approved POs can be issued (current: {po.Status}). Submit and approve the PO first." });

            po.Status = PurchaseOrderStatus.Issued;
            po.IssuedAtUtc = DateTime.UtcNow;
            po.UpdatedAtUtc = DateTime.UtcNow;

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Results.Conflict(new { error = "PO was updated concurrently; refresh and retry." });
            }

            return Results.Ok(new { po.Id, po.PoNumber, status = po.Status.ToString(), po.IssuedAtUtc });
        }).RequireAuthorization(p => p.RequireRole(PoManageRoles));

        pos.MapPost("/{poId:guid}/cancel", async (
            Guid siteId,
            Guid poId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var po = await db.PurchaseOrders.Include(p => p.Lines)
                .FirstOrDefaultAsync(p => p.SiteId == siteId && p.Id == poId, ct);
            if (po is null) return Results.NotFound();

            var cancellable = po.Status is PurchaseOrderStatus.Draft
                or PurchaseOrderStatus.PendingApproval
                or PurchaseOrderStatus.Approved
                or PurchaseOrderStatus.Issued
                or PurchaseOrderStatus.Rejected;

            if (!cancellable || po.Lines.Any(l => l.ReceivedQuantity > 0m))
                return Results.Conflict(new { error = "Only unreceived POs can be cancelled." });

            po.Status = PurchaseOrderStatus.Cancelled;
            po.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            return Results.Ok(new { po.Id, po.PoNumber, status = po.Status.ToString() });
        }).RequireAuthorization(p => p.RequireRole(PoManageRoles));

        // --- 3. Goods Receipt Notes (GRN) ---
        var grns = app.MapGroup("/api/sites/{siteId:guid}/grns")
            .WithTags("Goods Receipt Notes (GRN)")
            .RequireAuthorization();

        grns.MapGet("/", async (
            Guid siteId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var items = await db.GoodsReceiptNotes.AsNoTracking()
                .Where(g => g.SiteId == siteId)
                .OrderByDescending(g => g.ReceivedDate)
                .ThenByDescending(g => g.CreatedAtUtc)
                .Select(g => new
                {
                    g.Id,
                    g.GrnNumber,
                    g.ReceivedDate,
                    g.PurchaseOrderId,
                    poNumber = g.PurchaseOrder != null ? g.PurchaseOrder.PoNumber : null,
                    g.SupplierName,
                    g.ChallanNumber,
                    g.VehicleNumber,
                    g.ChallanDocumentId,
                    lines = g.Lines.Select(l => new
                    {
                        l.MaterialId,
                        materialCode = l.Material.MaterialCode,
                        materialName = l.Material.Name,
                        unit = l.Material.Unit,
                        l.ReceivedQuantity,
                        l.UnitRate,
                        l.BatchOrLot
                    })
                })
                .ToListAsync(ct);

            return Results.Ok(items);
        });

        grns.MapPost("/", async (
            Guid siteId,
            CreateGrnRequest req,
            IValidator<CreateGrnRequest> validator,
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
            var existing = await db.GoodsReceiptNotes.AsNoTracking()
                .FirstOrDefaultAsync(g => g.IdempotencyKey == idemKey, ct);
            if (existing is not null)
                return Results.Ok(new { existing.Id, existing.GrnNumber, alreadyProcessed = true });

            if (req.ChallanDocumentId.HasValue &&
                !await db.SiteDocuments.AsNoTracking().AnyAsync(d =>
                    d.Id == req.ChallanDocumentId.Value &&
                    d.SiteId == siteId &&
                    d.UploadStatus == DocumentUploadStatus.Uploaded, ct))
            {
                return Results.BadRequest(new { error = "Uploaded challan document not found on this site." });
            }

            if (!req.PurchaseOrderId.HasValue && string.IsNullOrWhiteSpace(req.SupplierName))
                return Results.BadRequest(new { error = "SupplierName is required for direct GRNs without a PurchaseOrderId." });

            return await FinanceHelpers.ExecuteInTransactionAsync(db, async (tx, token) =>
            {
                PurchaseOrder? po = null;
                if (req.PurchaseOrderId.HasValue)
                {
                    po = await db.PurchaseOrders.Include(p => p.Lines)
                        .FirstOrDefaultAsync(p => p.SiteId == siteId && p.Id == req.PurchaseOrderId.Value, token);
                    if (po is null)
                        return Results.BadRequest(new { error = "Purchase order not found on this site." });
                    if (po.Status is not (PurchaseOrderStatus.Issued or PurchaseOrderStatus.PartiallyReceived))
                        return Results.Conflict(new { error = $"PO must be Issued or PartiallyReceived to receive goods (current: {po.Status})." });
                }

                var grnNo = req.GrnNumber.Trim().ToUpperInvariant();
                var grn = new GoodsReceiptNote
                {
                    CompanyId = tenant.CompanyId!.Value,
                    SiteId = siteId,
                    PurchaseOrderId = po?.Id,
                    GrnNumber = grnNo,
                    ReceivedDate = req.ReceivedDate,
                    SupplierName = string.IsNullOrWhiteSpace(req.SupplierName) ? po!.SupplierName : req.SupplierName.Trim(),
                    ChallanNumber = req.ChallanNumber?.Trim(),
                    VehicleNumber = req.VehicleNumber?.Trim().ToUpperInvariant(),
                    ChallanDocumentId = req.ChallanDocumentId,
                    Remarks = req.Remarks?.Trim(),
                    IdempotencyKey = idemKey,
                    ReceivedByUserId = tenant.UserId!.Value
                };

                var matIds = req.Lines.Select(l => l.MaterialId).Distinct().ToList();
                var validMats = await db.Materials.AsNoTracking().CountAsync(m => matIds.Contains(m.Id), token);
                if (validMats != matIds.Count)
                    return Results.BadRequest(new { error = "One or more materials were not found." });

                var lineResults = new List<object>();

                foreach (var input in req.Lines)
                {
                    decimal effectiveRate;
                    Guid? poLineId = null;

                    if (po is not null)
                    {
                        var poLine = input.PurchaseOrderLineId.HasValue
                            ? po.Lines.FirstOrDefault(pl => pl.Id == input.PurchaseOrderLineId.Value)
                            : po.Lines.FirstOrDefault(pl => pl.MaterialId == input.MaterialId);

                        if (poLine is null || poLine.MaterialId != input.MaterialId)
                            return Results.BadRequest(new { error = $"Material {input.MaterialId} does not match a line on PO {po.PoNumber}." });

                        var pending = poLine.OrderedQuantity - poLine.ReceivedQuantity;
                        if (input.ReceivedQuantity > pending)
                        {
                            return Results.Conflict(new
                            {
                                error = $"Over-receipt blocked on PO {po.PoNumber}: pending {pending:0.###}, received {input.ReceivedQuantity:0.###}."
                            });
                        }

                        poLine.ReceivedQuantity += input.ReceivedQuantity;
                        effectiveRate = input.UnitRate ?? poLine.UnitRate;
                        poLineId = poLine.Id;
                    }
                    else
                    {
                        if (!input.UnitRate.HasValue)
                            return Results.BadRequest(new { error = "UnitRate is required on direct GRNs without a PurchaseOrderId." });
                        effectiveRate = input.UnitRate.Value;
                    }

                    grn.Lines.Add(new GoodsReceiptLine
                    {
                        CompanyId = tenant.CompanyId!.Value,
                        PurchaseOrderLineId = poLineId,
                        MaterialId = input.MaterialId,
                        ReceivedQuantity = input.ReceivedQuantity,
                        UnitRate = effectiveRate,
                        BatchOrLot = input.BatchOrLot?.Trim()
                    });

                    var stockRes = await InventoryHelpers.ApplyStockDeltaAsync(
                        db,
                        tenant.CompanyId!.Value,
                        siteId,
                        input.MaterialId,
                        StockMovementType.GrnReceipt,
                        input.ReceivedQuantity,
                        effectiveRate,
                        req.ReceivedDate,
                        "GoodsReceiptNote",
                        grn.Id,
                        grnNo,
                        req.ChallanNumber is null ? req.Remarks?.Trim() : $"Challan {req.ChallanNumber.Trim()}",
                        tenant.UserId!.Value,
                        token);

                    if (!stockRes.Succeeded)
                        return Results.Conflict(new { error = stockRes.Error });

                    lineResults.Add(new { input.MaterialId, input.ReceivedQuantity, balanceAfter = stockRes.BalanceAfter });
                }

                if (po is not null)
                {
                    po.Status = po.Lines.All(pl => pl.ReceivedQuantity >= pl.OrderedQuantity)
                        ? PurchaseOrderStatus.Received
                        : PurchaseOrderStatus.PartiallyReceived;
                    po.UpdatedAtUtc = DateTime.UtcNow;
                }

                db.GoodsReceiptNotes.Add(grn);

                try
                {
                    await db.SaveChangesAsync(token);
                    await tx.CommitAsync(token);
                }
                catch (DbUpdateConcurrencyException)
                {
                    return Results.Conflict(new { error = "PO or stock balance changed concurrently; refresh and retry." });
                }
                catch (DbUpdateException ex) when (FinanceHelpers.IsUniqueViolation(ex))
                {
                    return Results.Conflict(new { error = $"GRN '{grnNo}', idempotency key, or stock row collided; retry." });
                }

                return Results.Created($"/api/sites/{siteId}/grns", new
                {
                    grn.Id,
                    grn.GrnNumber,
                    poStatus = po?.Status.ToString(),
                    lines = lineResults,
                    alreadyProcessed = false
                });
            }, ct);
        }).RequireAuthorization(PolicyNames.StoreWrite);

        return app;
    }
}