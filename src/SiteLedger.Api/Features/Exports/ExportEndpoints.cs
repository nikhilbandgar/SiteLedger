using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Exports;

public static partial class ExportEndpoints
{
    private const string ExcelContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [GeneratedRegex(@"[^a-zA-Z0-9._-]+")]
    private static partial Regex UnsafeNameChars();

    private static string SafeFileName(string name) => UnsafeNameChars().Replace(name, "_");

    private static async Task<CompanyHeaderDto> GetCompanyHeaderAsync(SiteLedgerDbContext db, CancellationToken ct)
    {
        var settings = await db.CompanySettings.AsNoTracking().FirstOrDefaultAsync(ct);
        if (settings is not null)
        {
            return new CompanyHeaderDto(
                settings.DisplayName,
                settings.TaxRegistrationNumber,
                settings.Address,
                settings.ContactPhone,
                settings.CurrencyCode);
        }

        var companyName = await db.Companies.AsNoTracking()
            .Select(c => c.Name)
            .FirstOrDefaultAsync(ct) ?? "SiteLedger Company";

        return new CompanyHeaderDto(companyName, null, null, null, "INR");
    }

    private static async Task<Dictionary<Guid, string>> ResolveUsersAsync(
        SiteLedgerDbContext db, IEnumerable<Guid?> ids, CancellationToken ct)
    {
        var distinct = ids.Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        if (distinct.Count == 0) return [];

        return await db.Users
            .IgnoreQueryFilters([FilterNames.SoftDelete])
            .AsNoTracking()
            .Where(u => distinct.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => $"{u.FullName} ({u.EmployeeCode})", ct);
    }

    public static IEndpointRouteBuilder MapExportEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sites/{siteId:guid}/exports")
            .WithTags("Exports (PDF & Excel)")
            .RequireAuthorization();

        group.MapGet("/ra-bills/{billId:guid}/pdf", async (
            Guid siteId,
            Guid billId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var bill = await db.RaBills.AsNoTracking()
                .Include(b => b.Site)
                .Include(b => b.Contractor)
                .Include(b => b.WorkOrder)
                .Include(b => b.Payouts)
                .FirstOrDefaultAsync(b => b.SiteId == siteId && b.Id == billId, ct);
            if (bill is null) return Results.NotFound();

            var company = await GetCompanyHeaderAsync(db, ct);
            var users = await ResolveUsersAsync(db, [bill.CreatedByUserId, bill.VerifiedByUserId, bill.ApprovedByUserId], ct);
            string Name(Guid? id) => id.HasValue && users.TryGetValue(id.Value, out var n) ? n : "Pending";

            var dto = new RaBillPdfDto(
                company,
                bill.Site.SiteCode,
                bill.Site.Name,
                bill.Site.Location,
                bill.Contractor.Name,
                bill.Contractor.ContractorCode,
                bill.Contractor.TaxRegistrationNumber,
                bill.Contractor.PanNumber,
                bill.WorkOrder.WorkOrderNumber,
                bill.BillNumber,
                bill.BillDate,
                bill.PeriodFrom,
                bill.PeriodTo,
                bill.Status.ToString(),
                bill.GrossWorkAmount,
                bill.RetentionPercent,
                bill.RetentionAmount,
                bill.AdvanceRecoveryAmount,
                bill.OtherDeductionsAmount,
                bill.DeductionNotes,
                bill.GstPercent,
                bill.GstAmount,
                bill.TdsPercent,
                bill.TdsAmount,
                bill.NetPayableAmount,
                bill.PaidAmount,
                bill.Notes,
                bill.RejectionReason,
                Name(bill.CreatedByUserId),
                bill.VerifiedByUserId.HasValue ? Name(bill.VerifiedByUserId) : null,
                bill.VerifiedAtUtc,
                bill.ApprovedByUserId.HasValue ? Name(bill.ApprovedByUserId) : null,
                bill.ApprovedAtUtc,
                bill.Payouts.OrderBy(p => p.PaidDate)
                    .Select(p => new RaBillPayoutLineDto(p.VoucherNumber, p.PaidDate, p.Amount, p.PaymentMode.ToString(), p.PaymentReference))
                    .ToList());

            var bytes = PdfDocumentBuilder.BuildRaBillPdf(dto);
            return Results.File(bytes, "application/pdf", SafeFileName($"{bill.BillNumber}.pdf"));
        }).RequireAuthorization(PolicyNames.FinanceView);

        group.MapGet("/work-orders/{workOrderId:guid}/pdf", async (
            Guid siteId,
            Guid workOrderId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var wo = await db.WorkOrders.AsNoTracking()
                .Include(w => w.Site)
                .Include(w => w.Contractor)
                .Include(w => w.Lines).ThenInclude(l => l.BoqItem)
                .FirstOrDefaultAsync(w => w.SiteId == siteId && w.Id == workOrderId, ct);
            if (wo is null) return Results.NotFound();

            var company = await GetCompanyHeaderAsync(db, ct);
            var users = await ResolveUsersAsync(db, [wo.CreatedByUserId], ct);
            var createdBy = users.TryGetValue(wo.CreatedByUserId, out var n) ? n : "Authorized User";

            var dto = new WorkOrderPdfDto(
                company,
                wo.Site.SiteCode,
                wo.Site.Name,
                wo.Site.Location,
                wo.Contractor.Name,
                wo.Contractor.ContractorCode,
                wo.Contractor.Phone,
                wo.Contractor.TaxRegistrationNumber,
                wo.Contractor.Address,
                wo.WorkOrderNumber,
                wo.Status.ToString(),
                wo.ScopeSummary,
                wo.RetentionPercent,
                wo.StartDate,
                wo.TargetEndDate,
                createdBy,
                wo.CreatedAtUtc,
                wo.Lines.Select(l => new WorkOrderLinePdfDto(
                    l.BoqItem?.ItemCode, l.Description, l.Unit, l.Quantity, l.AgreedRate)).ToList());

            var bytes = PdfDocumentBuilder.BuildWorkOrderPdf(dto);
            return Results.File(bytes, "application/pdf", SafeFileName($"{wo.WorkOrderNumber}.pdf"));
        }).RequireAuthorization(PolicyNames.FinanceView);

        group.MapGet("/purchase-orders/{poId:guid}/pdf", async (
            Guid siteId,
            Guid poId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var po = await db.PurchaseOrders.AsNoTracking()
                .Include(p => p.Site)
                .Include(p => p.Lines).ThenInclude(l => l.Material)
                .FirstOrDefaultAsync(p => p.SiteId == siteId && p.Id == poId, ct);
            if (po is null) return Results.NotFound();

            var company = await GetCompanyHeaderAsync(db, ct);
            var users = await ResolveUsersAsync(db, [po.CreatedByUserId], ct);
            var createdBy = users.TryGetValue(po.CreatedByUserId, out var n) ? n : "Authorized User";

            var dto = new PurchaseOrderPdfDto(
                company,
                po.Site.SiteCode,
                po.Site.Name,
                po.Site.Location,
                po.PoNumber,
                po.Status.ToString(),
                po.OrderDate,
                po.ExpectedDeliveryDate,
                po.SupplierName,
                po.SupplierPhone,
                po.SupplierGstNumber,
                po.GstPercent,
                po.SubTotalAmount,
                po.GstAmount,
                po.TotalAmount,
                po.Notes,
                createdBy,
                po.IssuedAtUtc,
                po.Lines.Select(l => new PurchaseOrderLinePdfDto(
                    l.Material.MaterialCode, l.Material.Name, l.Material.HsnCode,
                    l.Material.Unit, l.OrderedQuantity, l.ReceivedQuantity, l.UnitRate)).ToList());

            var bytes = PdfDocumentBuilder.BuildPurchaseOrderPdf(dto);
            return Results.File(bytes, "application/pdf", SafeFileName($"{po.PoNumber}.pdf"));
        });

        group.MapGet("/finance.xlsx", async (
            Guid siteId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var site = await db.Sites.AsNoTracking()
                .Where(s => s.Id == siteId)
                .Select(s => new { s.SiteCode, s.Name, s.ApprovedBudget })
                .FirstOrDefaultAsync(ct);
            if (site is null) return Results.NotFound();

            var company = await GetCompanyHeaderAsync(db, ct);

            var ledgerEntities = await db.LedgerEntries.AsNoTracking()
                .Where(l => l.SiteId == siteId)
                .OrderByDescending(l => l.EntryDate)
                .ThenByDescending(l => l.CreatedAtUtc)
                .Select(l => new
                {
                    l.EntryDate,
                    l.EntryType,
                    l.Amount,
                    l.CostHead,
                    ContractorName = l.Contractor != null ? l.Contractor.Name : null,
                    l.ReferenceType,
                    l.ReferenceNumber,
                    l.Description,
                    l.RecordedByUserId
                })
                .ToListAsync(ct);

            var users = await ResolveUsersAsync(db, ledgerEntities.Select(l => (Guid?)l.RecordedByUserId), ct);

            decimal Sum(LedgerEntryType t) => ledgerEntities.Where(l => l.EntryType == t).Sum(l => l.Amount);
            var clientBilled = Sum(LedgerEntryType.ClientInvoiceIssued) - Sum(LedgerEntryType.ClientInvoiceVoided);
            var clientReceived = Sum(LedgerEntryType.ClientReceiptReceived);
            var advPaid = Sum(LedgerEntryType.AdvancePaid);
            var advRec = Sum(LedgerEntryType.AdvanceRecovered);
            var certNet = Sum(LedgerEntryType.RaBillCertified);
            var retHeld = Sum(LedgerEntryType.RetentionHeld);
            var retRel = Sum(LedgerEntryType.RetentionReleased);
            var tds = Sum(LedgerEntryType.TdsWithheld);
            var paidBills = Sum(LedgerEntryType.ContractorPaymentReleased);
            var expenses = Sum(LedgerEntryType.SiteExpenseApproved) - Sum(LedgerEntryType.ExpenseReversal);
            var earnedContractor = certNet + retHeld + advRec + tds;
            var cashOutflow = advPaid + paidBills + retRel + expenses;

            var ledgerDtos = ledgerEntities.Select(l => new FinanceLedgerRowDto(
                l.EntryDate, l.EntryType.ToString(), l.Amount, l.CostHead, l.ContractorName,
                l.ReferenceType, l.ReferenceNumber, l.Description,
                users.TryGetValue(l.RecordedByUserId, out var u) ? u : l.RecordedByUserId.ToString())).ToList();

            var billDtos = await db.RaBills.AsNoTracking()
                .Where(b => b.SiteId == siteId)
                .OrderByDescending(b => b.BillDate)
                .Select(b => new RaBillExcelRowDto(
                    b.BillNumber, b.BillDate, b.Contractor.Name, b.WorkOrder.WorkOrderNumber,
                    b.GrossWorkAmount, b.GstAmount, b.RetentionAmount, b.AdvanceRecoveryAmount,
                    b.OtherDeductionsAmount, b.TdsAmount, b.NetPayableAmount, b.PaidAmount,
                    b.Status.ToString()))
                .ToListAsync(ct);

            var invDtos = await db.ClientInvoices.AsNoTracking()
                .Where(i => i.SiteId == siteId)
                .OrderByDescending(i => i.InvoiceDate)
                .Select(i => new ClientInvoiceExcelRowDto(
                    i.InvoiceNumber, i.InvoiceDate, i.DueDate, i.MilestoneTitle,
                    i.BaseAmount, i.GstAmount, i.TotalAmount, i.ReceivedAmount,
                    i.Status.ToString()))
                .ToListAsync(ct);

            var bytes = ExcelReportBuilder.BuildFinanceWorkbook(
                company.DisplayName, site.SiteCode, site.Name, company.CurrencyCode,
                site.ApprovedBudget, earnedContractor, expenses, clientBilled, clientReceived,
                cashOutflow, advPaid - advRec, certNet - paidBills, retHeld - retRel, tds,
                ledgerDtos, billDtos, invDtos);

            return Results.File(bytes, ExcelContentType, SafeFileName($"{site.SiteCode}_finance.xlsx"));
        }).RequireAuthorization(PolicyNames.FinanceView);

        group.MapGet("/boq.xlsx", async (
            Guid siteId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var site = await db.Sites.AsNoTracking()
                .Where(s => s.Id == siteId)
                .Select(s => new { s.SiteCode, s.Name })
                .FirstOrDefaultAsync(ct);
            if (site is null) return Results.NotFound();

            var company = await GetCompanyHeaderAsync(db, ct);
            var rows = await db.BoqItems.AsNoTracking()
                .Where(b => b.SiteId == siteId)
                .OrderBy(b => b.CostHead)
                .ThenBy(b => b.ItemCode)
                .Select(b => new BoqExcelRowDto(b.ItemCode, b.CostHead, b.Description, b.Unit, b.Quantity, b.UnitRate))
                .ToListAsync(ct);

            var bytes = ExcelReportBuilder.BuildBoqWorkbook(company.DisplayName, site.SiteCode, site.Name, company.CurrencyCode, rows);
            return Results.File(bytes, ExcelContentType, SafeFileName($"{site.SiteCode}_boq.xlsx"));
        });

        group.MapGet("/stock.xlsx", async (
            Guid siteId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var site = await db.Sites.AsNoTracking()
                .Where(s => s.Id == siteId)
                .Select(s => new { s.SiteCode, s.Name })
                .FirstOrDefaultAsync(ct);
            if (site is null) return Results.NotFound();

            var company = await GetCompanyHeaderAsync(db, ct);

            var balances = await db.SiteStockBalances.AsNoTracking()
                .Where(s => s.SiteId == siteId)
                .OrderBy(s => s.Material.Category)
                .ThenBy(s => s.Material.MaterialCode)
                .Select(s => new StockBalanceExcelRowDto(
                    s.Material.MaterialCode, s.Material.Name, s.Material.Category, s.Material.Unit,
                    s.QuantityOnHand, s.ReorderLevelOverride ?? s.Material.ReorderLevel,
                    s.AverageUnitCost,
                    s.QuantityOnHand <= (s.ReorderLevelOverride ?? s.Material.ReorderLevel)))
                .ToListAsync(ct);

            var ledger = await db.StockLedgerEntries.AsNoTracking()
                .Where(l => l.SiteId == siteId)
                .OrderByDescending(l => l.MovementDate)
                .ThenByDescending(l => l.CreatedAtUtc)
                .Select(l => new StockLedgerExcelRowDto(
                    l.MovementDate, l.Material.MaterialCode, l.Material.Name, l.Material.Unit,
                    l.MovementType.ToString(), l.QuantityDelta, l.BalanceAfter, l.UnitCost,
                    l.ReferenceType, l.ReferenceNumber, l.Remarks))
                .ToListAsync(ct);

            var bytes = ExcelReportBuilder.BuildStockWorkbook(company.DisplayName, site.SiteCode, site.Name, company.CurrencyCode, balances, ledger);
            return Results.File(bytes, ExcelContentType, SafeFileName($"{site.SiteCode}_stock.xlsx"));
        });

        return app;
    }
}