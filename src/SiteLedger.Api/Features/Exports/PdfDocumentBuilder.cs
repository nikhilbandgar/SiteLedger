using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace SiteLedger.Api.Features.Exports;

public sealed record CompanyHeaderDto(
    string DisplayName,
    string? TaxRegistrationNumber,
    string? Address,
    string? ContactPhone,
    string CurrencyCode);

public sealed record RaBillPayoutLineDto(
    string VoucherNumber,
    DateOnly PaidDate,
    decimal Amount,
    string PaymentMode,
    string? PaymentReference);

public sealed record RaBillPdfDto(
    CompanyHeaderDto Company,
    string SiteCode,
    string SiteName,
    string? SiteLocation,
    string ContractorName,
    string ContractorCode,
    string? ContractorGst,
    string? ContractorPan,
    string WorkOrderNumber,
    string BillNumber,
    DateOnly BillDate,
    DateOnly? PeriodFrom,
    DateOnly? PeriodTo,
    string Status,
    decimal GrossWorkAmount,
    decimal RetentionPercent,
    decimal RetentionAmount,
    decimal AdvanceRecoveryAmount,
    decimal OtherDeductionsAmount,
    string? DeductionNotes,
    decimal GstPercent,
    decimal GstAmount,
    decimal TdsPercent,
    decimal TdsAmount,
    decimal NetPayableAmount,
    decimal PaidAmount,
    string? Notes,
    string? RejectionReason,
    string CreatedByName,
    string? VerifiedByName,
    DateTime? VerifiedAtUtc,
    string? ApprovedByName,
    DateTime? ApprovedAtUtc,
    List<RaBillPayoutLineDto> Payouts);

public sealed record WorkOrderLinePdfDto(
    string? BoqItemCode,
    string Description,
    string Unit,
    decimal Quantity,
    decimal AgreedRate);

public sealed record WorkOrderPdfDto(
    CompanyHeaderDto Company,
    string SiteCode,
    string SiteName,
    string? SiteLocation,
    string ContractorName,
    string ContractorCode,
    string? ContractorPhone,
    string? ContractorGst,
    string? ContractorAddress,
    string WorkOrderNumber,
    string Status,
    string ScopeSummary,
    decimal RetentionPercent,
    DateOnly? StartDate,
    DateOnly? TargetEndDate,
    string CreatedByName,
    DateTime CreatedAtUtc,
    List<WorkOrderLinePdfDto> Lines);

public sealed record PurchaseOrderLinePdfDto(
    string MaterialCode,
    string MaterialName,
    string? HsnCode,
    string Unit,
    decimal OrderedQuantity,
    decimal ReceivedQuantity,
    decimal UnitRate);

public sealed record PurchaseOrderPdfDto(
    CompanyHeaderDto Company,
    string SiteCode,
    string SiteName,
    string? SiteLocation,
    string PoNumber,
    string Status,
    DateOnly OrderDate,
    DateOnly? ExpectedDeliveryDate,
    string SupplierName,
    string? SupplierPhone,
    string? SupplierGstNumber,
    decimal GstPercent,
    decimal SubTotalAmount,
    decimal GstAmount,
    decimal TotalAmount,
    string? Notes,
    string CreatedByName,
    DateTime? IssuedAtUtc,
    List<PurchaseOrderLinePdfDto> Lines,
    string? VendorCode = null,
    string? QuotationNumber = null,
    string? ApprovedByName = null,
    DateTime? ApprovedAtUtc = null);
public sealed record ClientInvoiceReceiptLineDto(
    string ReceiptNumber,
    DateOnly ReceivedDate,
    decimal Amount,
    string PaymentMode,
    string? PaymentReference);

public sealed record ClientInvoicePdfDto(
    CompanyHeaderDto Company,
    string SiteCode,
    string SiteName,
    string? SiteLocation,
    string InvoiceNumber,
    DateOnly InvoiceDate,
    DateOnly? DueDate,
    string Status,
    string MilestoneTitle,
    decimal BaseAmount,
    decimal GstPercent,
    decimal GstAmount,
    decimal TotalAmount,
    decimal ReceivedAmount,
    string? Notes,
    string CreatedByName,
    List<ClientInvoiceReceiptLineDto> Receipts);

public sealed record SiteExpensePdfDto(
    CompanyHeaderDto Company,
    string SiteCode,
    string SiteName,
    string? SiteLocation,
    string ExpenseNumber,
    DateOnly ExpenseDate,
    string Status,
    string CostHead,
    string? VendorName,
    string Description,
    decimal Amount,
    string PaymentMode,
    string? PaymentReference,
    string? RejectionOrReversalReason,
    string CreatedByName,
    string? ApprovedByName,
    DateTime? ApprovedAtUtc);

public sealed record AdvancePdfDto(
    CompanyHeaderDto Company,
    string SiteCode,
    string SiteName,
    string? SiteLocation,
    string ContractorName,
    string ContractorCode,
    string? ContractorPhone,
    string? ContractorGst,
    string? ContractorPan,
    string VoucherNumber,
    DateOnly PaidDate,
    string? WorkOrderNumber,
    decimal Amount,
    string PaymentMode,
    string? PaymentReference,
    string? Notes,
    string RecordedByName);

public sealed record VendorQuotationLinePdfDto(
    string? MaterialCode,
    string ItemDescription,
    string Unit,
    decimal Quantity,
    decimal UnitRate,
    decimal GstPercent,
    decimal TaxAmount,
    decimal LineTotal);

public sealed record VendorQuotationPdfDto(
    CompanyHeaderDto Company,
    string SiteCode,
    string SiteName,
    string? SiteLocation,
    string QuotationNumber,
    string Status,
    DateOnly QuotationDate,
    DateOnly? ValidUntil,
    int? DeliveryDays,
    string? PaymentTerms,
    string? RequisitionNumber,
    string VendorName,
    string? VendorCode,
    string? VendorPhone,
    string? VendorGst,
    decimal SubTotal,
    decimal GstAmount,
    decimal FreightAmount,
    decimal DiscountAmount,
    decimal TotalAmount,
    string? Notes,
    string CreatedByName,
    List<VendorQuotationLinePdfDto> Lines);

public sealed record VendorInvoicePaymentLineDto(
    string VoucherNumber,
    DateOnly PaidDate,
    decimal Amount,
    string PaymentMode,
    string? PaymentReference);

public sealed record VendorInvoicePdfDto(
    CompanyHeaderDto Company,
    string SiteCode,
    string SiteName,
    string? SiteLocation,
    string InvoiceNumber,
    string? VendorBillRef,
    string Status,
    DateOnly InvoiceDate,
    DateOnly? DueDate,
    string VendorName,
    string? VendorCode,
    string? VendorPhone,
    string? VendorGst,
    string? VendorPan,
    string? PoNumber,
    string? GrnNumber,
    decimal TaxableAmount,
    decimal GstAmount,
    decimal OtherChargesAmount,
    decimal DiscountAmount,
    decimal TotalAmount,
    decimal TdsPercent,
    decimal TdsAmount,
    decimal NetPayableAmount,
    decimal PaidAmount,
    string? Notes,
    string CreatedByName,
    List<VendorInvoicePaymentLineDto> Payments);

public static class PdfDocumentBuilder
{
    private const string BrandColor = "#1E3A5F";
    private const string SoftBg = "#F1F5F9";
    private const string BorderColor = "#CBD5E1";

    private static string Money(string currency, decimal amount) =>
        $"{currency} {amount.ToString("N2", CultureInfo.InvariantCulture)}";

    private static string Qty(decimal value) =>
        value.ToString("N3", CultureInfo.InvariantCulture);

    private static void ComposeHeader(IContainer container, CompanyHeaderDto company, string docTitle, string docNumber)
    {
        container.Column(col =>
        {
            col.Item().Row(row =>
            {
                row.RelativeItem().Column(left =>
                {
                    left.Item().Text(company.DisplayName).FontSize(15).Bold().FontColor(BrandColor);
                    if (!string.IsNullOrWhiteSpace(company.Address))
                        left.Item().Text(company.Address).FontSize(8.5f).FontColor(Colors.Grey.Darken2);

                    var meta = new List<string>();
                    if (!string.IsNullOrWhiteSpace(company.TaxRegistrationNumber))
                        meta.Add($"GSTIN: {company.TaxRegistrationNumber}");
                    if (!string.IsNullOrWhiteSpace(company.ContactPhone))
                        meta.Add($"Tel: {company.ContactPhone}");
                    if (meta.Count > 0)
                        left.Item().Text(string.Join("  |  ", meta)).FontSize(8.5f).FontColor(Colors.Grey.Darken2);
                });

                row.ConstantItem(200).AlignRight().Column(right =>
                {
                    right.Item().AlignRight().Text(docTitle).FontSize(12).Bold().FontColor(BrandColor);
                    right.Item().AlignRight().Text(docNumber).FontSize(10).SemiBold();
                    right.Item().AlignRight().Text($"Generated: {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC")
                        .FontSize(7.5f).FontColor(Colors.Grey.Darken1);
                });
            });

            col.Item().PaddingTop(6).LineHorizontal(1.5f).LineColor(BrandColor);
        });
    }

    private static void ComposeFooter(IContainer container)
    {
        container.Column(col =>
        {
            col.Item().LineHorizontal(0.5f).LineColor(BorderColor);
            col.Item().PaddingTop(4).Row(row =>
            {
                row.RelativeItem().Text("Generated by SiteLedger Construction Operations Platform")
                    .FontSize(8).FontColor(Colors.Grey.Darken1);
                row.ConstantItem(100).AlignRight().Text(x =>
                {
                    x.DefaultTextStyle(s => s.FontSize(8).FontColor(Colors.Grey.Darken1));
                    x.Span("Page ");
                    x.CurrentPageNumber();
                    x.Span(" of ");
                    x.TotalPages();
                });
            });
        });
    }

    public static byte[] BuildRaBillPdf(RaBillPdfDto dto)
    {
        var cur = dto.Company.CurrencyCode;
        var balanceDue = dto.NetPayableAmount - dto.PaidAmount;

        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(9.5f));
                page.Header().Element(c => ComposeHeader(c, dto.Company, "RA BILL CERTIFICATE", dto.BillNumber));
                page.Footer().Element(ComposeFooter);

                page.Content().PaddingVertical(12).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Background(SoftBg).Padding(8).Column(c =>
                        {
                            c.Item().Text("PROJECT SITE").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().Text($"{dto.SiteName} ({dto.SiteCode})").SemiBold();
                            if (!string.IsNullOrWhiteSpace(dto.SiteLocation))
                                c.Item().Text(dto.SiteLocation).FontSize(8.5f);
                            c.Item().PaddingTop(4).Text($"Work Order: {dto.WorkOrderNumber}").FontSize(8.5f);
                        });

                        row.ConstantItem(10);

                        row.RelativeItem().Background(SoftBg).Padding(8).Column(c =>
                        {
                            c.Item().Text("CONTRACTOR").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().Text($"{dto.ContractorName} ({dto.ContractorCode})").SemiBold();
                            if (!string.IsNullOrWhiteSpace(dto.ContractorGst))
                                c.Item().Text($"GSTIN: {dto.ContractorGst}").FontSize(8.5f);
                            if (!string.IsNullOrWhiteSpace(dto.ContractorPan))
                                c.Item().Text($"PAN: {dto.ContractorPan}").FontSize(8.5f);
                        });
                    });

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Text($"Bill Date: {dto.BillDate:yyyy-MM-dd}");
                        row.RelativeItem().Text(dto.PeriodFrom.HasValue && dto.PeriodTo.HasValue
                            ? $"Period: {dto.PeriodFrom:yyyy-MM-dd} to {dto.PeriodTo:yyyy-MM-dd}"
                            : "Period: N/A");
                        row.ConstantItem(150).AlignRight().Text($"Status: {dto.Status}").Bold().FontColor(BrandColor);
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(4);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(2);
                        });

                        table.Header(h =>
                        {
                            h.Cell().Background(BrandColor).Padding(5).Text("Description").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(5).AlignRight().Text("Rate / Basis").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(5).AlignRight().Text($"Amount ({cur})").FontColor(Colors.White).Bold();
                        });

                        void AddRow(string label, string rate, decimal amt, bool isDeduction = false, bool bold = false)
                        {
                            var text = isDeduction && amt > 0m ? $"-{amt:N2}" : amt.ToString("N2", CultureInfo.InvariantCulture);
                            var c1 = table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).Text(label);
                            var c2 = table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).AlignRight().Text(rate);
                            var c3 = table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).AlignRight().Text(text);
                            if (bold)
                            {
                                c1.Bold();
                                c2.Bold();
                                c3.Bold();
                            }
                        }

                        AddRow("Gross Certified Work Value", "Base", dto.GrossWorkAmount, bold: true);
                        AddRow("Add: GST", $"{dto.GstPercent:0.##}%", dto.GstAmount);
                        AddRow("Less: Retention Money Held", $"{dto.RetentionPercent:0.##}%", dto.RetentionAmount, isDeduction: true);
                        AddRow("Less: Mobilization Advance Recovery", "Recovery", dto.AdvanceRecoveryAmount, isDeduction: true);
                        AddRow(
                            string.IsNullOrWhiteSpace(dto.DeductionNotes)
                                ? "Less: Other Deductions / Chargebacks"
                                : $"Less: Other Deductions ({dto.DeductionNotes})",
                            "Deduction",
                            dto.OtherDeductionsAmount,
                            isDeduction: true);
                        AddRow("Less: TDS Withheld", $"{dto.TdsPercent:0.##}%", dto.TdsAmount, isDeduction: true);

                        table.Cell().Background(SoftBg).Padding(6).Text("Net Payable Amount").Bold().FontColor(BrandColor);
                        table.Cell().Background(SoftBg).Padding(6).Text("");
                        table.Cell().Background(SoftBg).Padding(6).AlignRight().Text(Money(cur, dto.NetPayableAmount)).Bold().FontColor(BrandColor);

                        AddRow("Total Paid to Date", "Payouts", dto.PaidAmount, isDeduction: true);
                        AddRow("Balance Due", "Outstanding", balanceDue, bold: true);
                    });

                    if (dto.Payouts.Count > 0)
                    {
                        col.Item().PaddingTop(4).Text("Disbursement History").FontSize(10).Bold().FontColor(BrandColor);
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(2);
                            });

                            table.Header(h =>
                            {
                                h.Cell().Background(SoftBg).Padding(4).Text("Voucher").Bold();
                                h.Cell().Background(SoftBg).Padding(4).Text("Date").Bold();
                                h.Cell().Background(SoftBg).Padding(4).Text("Mode").Bold();
                                h.Cell().Background(SoftBg).Padding(4).Text("Reference").Bold();
                                h.Cell().Background(SoftBg).Padding(4).AlignRight().Text($"Paid ({cur})").Bold();
                            });

                            foreach (var p in dto.Payouts)
                            {
                                table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(4).Text(p.VoucherNumber);
                                table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(4).Text($"{p.PaidDate:yyyy-MM-dd}");
                                table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(4).Text(p.PaymentMode);
                                table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(4).Text(p.PaymentReference ?? "-");
                                table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(4).AlignRight().Text(p.Amount.ToString("N2", CultureInfo.InvariantCulture));
                            }
                        });
                    }

                    if (!string.IsNullOrWhiteSpace(dto.Notes))
                        col.Item().Text($"Notes: {dto.Notes}").FontSize(8.5f).Italic();
                    if (!string.IsNullOrWhiteSpace(dto.RejectionReason))
                        col.Item().Text($"Rejection Reason: {dto.RejectionReason}").FontSize(8.5f).FontColor(Colors.Red.Darken2);

                    col.Item().PaddingTop(14).Row(row =>
                    {
                        void SignBox(string roleTitle, string? name, DateTime? ts)
                        {
                            row.RelativeItem().Border(0.5f).BorderColor(BorderColor).Padding(8).Column(c =>
                            {
                                c.Item().Text(roleTitle).FontSize(7.5f).Bold().FontColor(BrandColor);
                                c.Item().PaddingTop(14).Text(name ?? "Pending").SemiBold().FontSize(9);
                                c.Item().Text(ts.HasValue ? $"{ts.Value:yyyy-MM-dd HH:mm} UTC" : "—")
                                    .FontSize(7.5f).FontColor(Colors.Grey.Darken1);
                            });
                        }

                        SignBox("PREPARED BY (MAKER)", dto.CreatedByName, null);
                        row.ConstantItem(8);
                        SignBox("VERIFIED BY (CHECKER)", dto.VerifiedByName, dto.VerifiedAtUtc);
                        row.ConstantItem(8);
                        SignBox("APPROVED BY (FINANCE)", dto.ApprovedByName, dto.ApprovedAtUtc);
                    });
                });
            });
        }).GeneratePdf();
    }

    public static byte[] BuildWorkOrderPdf(WorkOrderPdfDto dto)
    {
        var cur = dto.Company.CurrencyCode;
        var total = dto.Lines.Sum(l => l.Quantity * l.AgreedRate);

        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(9.5f));
                page.Header().Element(c => ComposeHeader(c, dto.Company, "WORK ORDER", dto.WorkOrderNumber));
                page.Footer().Element(ComposeFooter);

                page.Content().PaddingVertical(12).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Background(SoftBg).Padding(8).Column(c =>
                        {
                            c.Item().Text("SITE DETAILS").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().Text($"{dto.SiteName} ({dto.SiteCode})").SemiBold();
                            if (!string.IsNullOrWhiteSpace(dto.SiteLocation))
                                c.Item().Text(dto.SiteLocation).FontSize(8.5f);
                            c.Item().PaddingTop(4).Text($"Status: {dto.Status}  |  Retention: {dto.RetentionPercent:0.##}%").FontSize(8.5f);
                        });
                        row.ConstantItem(10);
                        row.RelativeItem().Background(SoftBg).Padding(8).Column(c =>
                        {
                            c.Item().Text("AWARDED TO").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().Text($"{dto.ContractorName} ({dto.ContractorCode})").SemiBold();
                            if (!string.IsNullOrWhiteSpace(dto.ContractorPhone))
                                c.Item().Text($"Phone: {dto.ContractorPhone}").FontSize(8.5f);
                            if (!string.IsNullOrWhiteSpace(dto.ContractorGst))
                                c.Item().Text($"GSTIN: {dto.ContractorGst}").FontSize(8.5f);
                            if (!string.IsNullOrWhiteSpace(dto.ContractorAddress))
                                c.Item().Text(dto.ContractorAddress).FontSize(8.5f);
                        });
                    });

                    col.Item().Column(c =>
                    {
                        c.Item().Text("Scope Summary").FontSize(9).Bold().FontColor(BrandColor);
                        c.Item().Text(dto.ScopeSummary);
                        var schedule = $"Start: {(dto.StartDate?.ToString("yyyy-MM-dd") ?? "TBD")}   |   Target End: {(dto.TargetEndDate?.ToString("yyyy-MM-dd") ?? "TBD")}";
                        c.Item().PaddingTop(2).Text(schedule).FontSize(8.5f).FontColor(Colors.Grey.Darken2);
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.ConstantColumn(58);
                            cols.RelativeColumn(4);
                            cols.ConstantColumn(45);
                            cols.RelativeColumn(1.5f);
                            cols.RelativeColumn(1.7f);
                            cols.RelativeColumn(1.9f);
                        });

                        table.Header(h =>
                        {
                            h.Cell().Background(BrandColor).Padding(5).Text("BOQ").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(5).Text("Work Description").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(5).Text("Unit").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(5).AlignRight().Text("Qty").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(5).AlignRight().Text("Rate").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(5).AlignRight().Text($"Amount ({cur})").FontColor(Colors.White).Bold();
                        });

                        foreach (var line in dto.Lines)
                        {
                            table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).Text(line.BoqItemCode ?? "-").FontSize(8.5f);
                            table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).Text(line.Description);
                            table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).Text(line.Unit);
                            table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).AlignRight().Text(Qty(line.Quantity));
                            table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).AlignRight().Text(line.AgreedRate.ToString("N2", CultureInfo.InvariantCulture));
                            table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).AlignRight().Text((line.Quantity * line.AgreedRate).ToString("N2", CultureInfo.InvariantCulture));
                        }

                        table.Cell().ColumnSpan(5).Background(SoftBg).Padding(6).AlignRight().Text("Total Contract Value (excl. taxes)").Bold();
                        table.Cell().Background(SoftBg).Padding(6).AlignRight().Text(Money(cur, total)).Bold().FontColor(BrandColor);
                    });

                    col.Item().PaddingTop(18).Row(row =>
                    {
                        row.RelativeItem().Border(0.5f).BorderColor(BorderColor).Padding(8).Column(c =>
                        {
                            c.Item().Text("ISSUED BY").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().PaddingTop(16).Text(dto.CreatedByName).SemiBold();
                            c.Item().Text($"Created {dto.CreatedAtUtc:yyyy-MM-dd} UTC").FontSize(7.5f).FontColor(Colors.Grey.Darken1);
                        });
                        row.ConstantItem(12);
                        row.RelativeItem().Border(0.5f).BorderColor(BorderColor).Padding(8).Column(c =>
                        {
                            c.Item().Text("CONTRACTOR ACCEPTANCE").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().PaddingTop(16).Text(dto.ContractorName).SemiBold();
                            c.Item().Text("Authorized Signatory & Stamp").FontSize(7.5f).FontColor(Colors.Grey.Darken1);
                        });
                    });
                });
            });
        }).GeneratePdf();
    }

    public static byte[] BuildPurchaseOrderPdf(PurchaseOrderPdfDto dto)
    {
        var cur = dto.Company.CurrencyCode;

        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(9.5f));
                page.Header().Element(c => ComposeHeader(c, dto.Company, "PURCHASE ORDER", dto.PoNumber));
                page.Footer().Element(ComposeFooter);

                page.Content().PaddingVertical(12).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Background(SoftBg).Padding(8).Column(c =>
                        {
                            c.Item().Text("DELIVER TO SITE").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().Text($"{dto.SiteName} ({dto.SiteCode})").SemiBold();
                            if (!string.IsNullOrWhiteSpace(dto.SiteLocation))
                                c.Item().Text(dto.SiteLocation).FontSize(8.5f);
                            c.Item().PaddingTop(4).Text($"Order Date: {dto.OrderDate:yyyy-MM-dd}").FontSize(8.5f);
                            if (dto.ExpectedDeliveryDate.HasValue)
                                c.Item().Text($"Expected Delivery: {dto.ExpectedDeliveryDate:yyyy-MM-dd}").FontSize(8.5f);
                        });
                        row.ConstantItem(10);
                        row.RelativeItem().Background(SoftBg).Padding(8).Column(c =>
                        {
                            c.Item().Text("SUPPLIER").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().Text(dto.SupplierName).SemiBold();
                            if (!string.IsNullOrWhiteSpace(dto.SupplierPhone))
                                c.Item().Text($"Phone: {dto.SupplierPhone}").FontSize(8.5f);
                            if (!string.IsNullOrWhiteSpace(dto.SupplierGstNumber))
                                c.Item().Text($"GSTIN: {dto.SupplierGstNumber}").FontSize(8.5f);
                            c.Item().PaddingTop(4).Text($"Status: {dto.Status}").Bold().FontColor(BrandColor).FontSize(8.5f);
                            c.Item().Text(string.IsNullOrWhiteSpace(dto.VendorCode)? dto.SupplierName : $"{dto.SupplierName} ({dto.VendorCode})").SemiBold();
                            if (!string.IsNullOrWhiteSpace(dto.QuotationNumber))
                                c.Item().Text($"Quotation Ref: {dto.QuotationNumber}").FontSize(8.5f);
                        });
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.ConstantColumn(78);
                            cols.RelativeColumn(3.5f);
                            cols.ConstantColumn(42);
                            cols.RelativeColumn(1.4f);
                            cols.RelativeColumn(1.4f);
                            cols.RelativeColumn(1.5f);
                            cols.RelativeColumn(1.7f);
                        });

                        table.Header(h =>
                        {
                            h.Cell().Background(BrandColor).Padding(5).Text("Code").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(5).Text("Material").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(5).Text("Unit").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(5).AlignRight().Text("Ordered").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(5).AlignRight().Text("Received").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(5).AlignRight().Text("Rate").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(5).AlignRight().Text($"Amount ({cur})").FontColor(Colors.White).Bold();
                        });

                        foreach (var l in dto.Lines)
                        {
                            var matText = string.IsNullOrWhiteSpace(l.HsnCode) ? l.MaterialName : $"{l.MaterialName} (HSN {l.HsnCode})";
                            table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).Text(l.MaterialCode).FontSize(8);
                            table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).Text(matText).FontSize(8.5f);
                            table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).Text(l.Unit);
                            table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).AlignRight().Text(Qty(l.OrderedQuantity));
                            table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).AlignRight().Text(Qty(l.ReceivedQuantity));
                            table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).AlignRight().Text(l.UnitRate.ToString("N2", CultureInfo.InvariantCulture));
                            table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).AlignRight().Text((l.OrderedQuantity * l.UnitRate).ToString("N2", CultureInfo.InvariantCulture));
                        }
                    });

                    col.Item().AlignRight().Width(240).Column(totals =>
                    {
                        totals.Spacing(3);
                        totals.Item().Row(r =>
                        {
                            r.RelativeItem().Text("Subtotal");
                            r.ConstantItem(120).AlignRight().Text(Money(cur, dto.SubTotalAmount));
                        });
                        totals.Item().Row(r =>
                        {
                            r.RelativeItem().Text($"GST ({dto.GstPercent:0.##}%)");
                            r.ConstantItem(120).AlignRight().Text(Money(cur, dto.GstAmount));
                        });
                        totals.Item().BorderTop(1).BorderColor(BrandColor).PaddingTop(4).Row(r =>
                        {
                            r.RelativeItem().Text("Grand Total").Bold().FontColor(BrandColor);
                            r.ConstantItem(120).AlignRight().Text(Money(cur, dto.TotalAmount)).Bold().FontColor(BrandColor);
                        });
                    });

                    if (!string.IsNullOrWhiteSpace(dto.Notes))
                        col.Item().Text($"Terms / Notes: {dto.Notes}").FontSize(8.5f).Italic();

                    col.Item().PaddingTop(14).Row(row =>
                    {
                        row.RelativeItem().Border(0.5f).BorderColor(BorderColor).Padding(8).Column(c =>
                        {
                            c.Item().Text("PREPARED BY").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().PaddingTop(12).Text(dto.CreatedByName).SemiBold().FontSize(9);
                        });
                        row.ConstantItem(8);
                        row.RelativeItem().Border(0.5f).BorderColor(BorderColor).Padding(8).Column(c =>
                        {
                            c.Item().Text("APPROVED BY").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().PaddingTop(12).Text(dto.ApprovedByName ?? "Pending").SemiBold().FontSize(9);
                            c.Item().Text(dto.ApprovedAtUtc.HasValue
                                ? $"{dto.ApprovedAtUtc.Value:yyyy-MM-dd HH:mm} UTC"
                                : "—").FontSize(7.5f).FontColor(Colors.Grey.Darken1);
                        });
                        row.ConstantItem(8);
                        row.RelativeItem().Border(0.5f).BorderColor(BorderColor).Padding(8).Column(c =>
                        {
                            c.Item().Text("ISSUED STATUS").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().PaddingTop(12).Text(dto.IssuedAtUtc.HasValue
                                ? $"Issued {dto.IssuedAtUtc.Value:yyyy-MM-dd HH:mm} UTC"
                                : $"{dto.Status}").FontSize(8.5f);
                        });
                    });
                });
            });
        }).GeneratePdf();
    }
    private static void StatusBanner(IContainer container, string label, string bgHex, string fgHex)
    {
        container.Background(bgHex).Border(0.5f).BorderColor(fgHex).PaddingVertical(5).PaddingHorizontal(10)
            .AlignCenter().Text(label).FontSize(9).Bold().FontColor(fgHex);
    }

    public static byte[] BuildClientInvoicePdf(ClientInvoicePdfDto dto)
    {
        var cur = dto.Company.CurrencyCode;
        var outstanding = dto.Status == "Voided" ? 0m : Math.Max(0m, dto.TotalAmount - dto.ReceivedAmount);

        var (bannerText, bannerBg, bannerFg) = dto.Status switch
        {
            "Paid" => ("PAYMENT STATUS: PAID IN FULL", "#DCFCE7", "#166534"),
            "PartiallyPaid" => ($"PAYMENT STATUS: PARTIALLY PAID  |  BALANCE DUE: {Money(cur, outstanding)}", "#FEF3C7", "#92400E"),
            "Voided" => ("STATUS: VOIDED / CANCELLED", "#FEE2E2", "#991B1B"),
            _ => ($"PAYMENT STATUS: UNPAID / DUE  |  AMOUNT DUE: {Money(cur, outstanding)}", "#DBEAFE", "#1E3A5F")
        };

        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(9.5f));
                page.Header().Element(c => ComposeHeader(c, dto.Company, "CLIENT TAX INVOICE", dto.InvoiceNumber));
                page.Footer().Element(ComposeFooter);

                page.Content().PaddingVertical(12).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Element(c => StatusBanner(c, bannerText, bannerBg, bannerFg));

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Background(SoftBg).Padding(8).Column(c =>
                        {
                            c.Item().Text("PROJECT / BILL TO").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().Text($"{dto.SiteName} ({dto.SiteCode})").SemiBold();
                            if (!string.IsNullOrWhiteSpace(dto.SiteLocation))
                                c.Item().Text(dto.SiteLocation).FontSize(8.5f);
                        });
                        row.ConstantItem(10);
                        row.RelativeItem().Background(SoftBg).Padding(8).Column(c =>
                        {
                            c.Item().Text("INVOICE DETAILS").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().Text($"Invoice Date: {dto.InvoiceDate:yyyy-MM-dd}").FontSize(8.5f);
                            c.Item().Text($"Due Date: {(dto.DueDate.HasValue ? dto.DueDate.Value.ToString("yyyy-MM-dd") : "On Receipt")}").FontSize(8.5f);
                            c.Item().Text($"Status: {dto.Status}").Bold().FontColor(BrandColor).FontSize(8.5f);
                        });
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(5);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(2);
                        });

                        table.Header(h =>
                        {
                            h.Cell().Background(BrandColor).Padding(6).Text("Milestone / Particulars").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(6).AlignRight().Text("Basis").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(6).AlignRight().Text($"Amount ({cur})").FontColor(Colors.White).Bold();
                        });

                        table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(6).Text(dto.MilestoneTitle).SemiBold();
                        table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(6).AlignRight().Text("Base");
                        table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(6).AlignRight().Text(dto.BaseAmount.ToString("N2", CultureInfo.InvariantCulture));

                        table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(6).Text($"GST ({dto.GstPercent:0.##}%)");
                        table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(6).AlignRight().Text("Tax");
                        table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(6).AlignRight().Text(dto.GstAmount.ToString("N2", CultureInfo.InvariantCulture));

                        table.Cell().Background(SoftBg).Padding(6).Text("Total Invoice Amount").Bold().FontColor(BrandColor);
                        table.Cell().Background(SoftBg).Padding(6).Text("");
                        table.Cell().Background(SoftBg).Padding(6).AlignRight().Text(Money(cur, dto.TotalAmount)).Bold().FontColor(BrandColor);

                        table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(6).Text("Less: Amount Received to Date");
                        table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(6).AlignRight().Text("Receipts");
                        table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(6).AlignRight().Text(dto.ReceivedAmount > 0m ? $"-{dto.ReceivedAmount:N2}" : "0.00");

                        table.Cell().BorderBottom(1).BorderColor(BrandColor).Padding(6).Text("Balance Due").Bold();
                        table.Cell().BorderBottom(1).BorderColor(BrandColor).Padding(6).Text("");
                        table.Cell().BorderBottom(1).BorderColor(BrandColor).Padding(6).AlignRight().Text(Money(cur, outstanding)).Bold();
                    });

                    if (dto.Receipts.Count > 0)
                    {
                        col.Item().PaddingTop(4).Text("Payment Receipts").FontSize(10).Bold().FontColor(BrandColor);
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(2);
                            });

                            table.Header(h =>
                            {
                                h.Cell().Background(SoftBg).Padding(4).Text("Receipt #").Bold();
                                h.Cell().Background(SoftBg).Padding(4).Text("Date").Bold();
                                h.Cell().Background(SoftBg).Padding(4).Text("Mode").Bold();
                                h.Cell().Background(SoftBg).Padding(4).Text("Reference").Bold();
                                h.Cell().Background(SoftBg).Padding(4).AlignRight().Text($"Received ({cur})").Bold();
                            });

                            foreach (var r in dto.Receipts)
                            {
                                table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(4).Text(r.ReceiptNumber);
                                table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(4).Text($"{r.ReceivedDate:yyyy-MM-dd}");
                                table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(4).Text(r.PaymentMode);
                                table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(4).Text(r.PaymentReference ?? "-");
                                table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(4).AlignRight().Text(r.Amount.ToString("N2", CultureInfo.InvariantCulture));
                            }
                        });
                    }

                    if (!string.IsNullOrWhiteSpace(dto.Notes))
                        col.Item().Text($"Notes: {dto.Notes}").FontSize(8.5f).Italic();

                    col.Item().PaddingTop(16).Row(row =>
                    {
                        row.RelativeItem().Border(0.5f).BorderColor(BorderColor).Padding(8).Column(c =>
                        {
                            c.Item().Text("ISSUED BY").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().PaddingTop(14).Text(dto.CreatedByName).SemiBold().FontSize(9);
                            c.Item().Text("Authorized Signatory").FontSize(7.5f).FontColor(Colors.Grey.Darken1);
                        });
                        row.ConstantItem(12);
                        row.RelativeItem().Border(0.5f).BorderColor(BorderColor).Padding(8).Column(c =>
                        {
                            c.Item().Text("CLIENT ACKNOWLEDGEMENT").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().PaddingTop(14).Text(" ").FontSize(9);
                            c.Item().Text("Signature & Stamp").FontSize(7.5f).FontColor(Colors.Grey.Darken1);
                        });
                    });
                });
            });
        }).GeneratePdf();
    }

    public static byte[] BuildSiteExpensePdf(SiteExpensePdfDto dto)
    {
        var cur = dto.Company.CurrencyCode;

        var (bannerText, bannerBg, bannerFg) = dto.Status switch
        {
            "Approved" => ("STATUS: APPROVED & POSTED TO LEDGER", "#DCFCE7", "#166534"),
            "Rejected" => ("STATUS: REJECTED", "#FEE2E2", "#991B1B"),
            "Reversed" => ("STATUS: REVERSED", "#FEE2E2", "#991B1B"),
            _ => ("STATUS: PENDING APPROVAL", "#FEF3C7", "#92400E")
        };

        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(9.5f));
                page.Header().Element(c => ComposeHeader(c, dto.Company, "SITE EXPENSE VOUCHER", dto.ExpenseNumber));
                page.Footer().Element(ComposeFooter);

                page.Content().PaddingVertical(12).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Element(c => StatusBanner(c, bannerText, bannerBg, bannerFg));

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Background(SoftBg).Padding(8).Column(c =>
                        {
                            c.Item().Text("PROJECT SITE").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().Text($"{dto.SiteName} ({dto.SiteCode})").SemiBold();
                            if (!string.IsNullOrWhiteSpace(dto.SiteLocation))
                                c.Item().Text(dto.SiteLocation).FontSize(8.5f);
                            c.Item().PaddingTop(4).Text($"Expense Date: {dto.ExpenseDate:yyyy-MM-dd}").FontSize(8.5f);
                        });
                        row.ConstantItem(10);
                        row.RelativeItem().Background(SoftBg).Padding(8).Column(c =>
                        {
                            c.Item().Text("PAYEE / PAYMENT DETAILS").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().Text(string.IsNullOrWhiteSpace(dto.VendorName) ? "Direct / Petty Expense" : dto.VendorName).SemiBold();
                            c.Item().Text($"Cost Head: {dto.CostHead}").FontSize(8.5f);
                            c.Item().Text($"Payment Mode: {dto.PaymentMode}").FontSize(8.5f);
                            if (!string.IsNullOrWhiteSpace(dto.PaymentReference))
                                c.Item().Text($"Reference: {dto.PaymentReference}").FontSize(8.5f);
                        });
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(5);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(2);
                        });

                        table.Header(h =>
                        {
                            h.Cell().Background(BrandColor).Padding(6).Text("Expense Description").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(6).Text("Cost Head").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(6).AlignRight().Text($"Amount ({cur})").FontColor(Colors.White).Bold();
                        });

                        table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(8).Text(dto.Description);
                        table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(8).Text(dto.CostHead);
                        table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(8).AlignRight().Text(dto.Amount.ToString("N2", CultureInfo.InvariantCulture));

                        table.Cell().ColumnSpan(2).Background(SoftBg).Padding(6).AlignRight().Text("Total Voucher Amount").Bold().FontColor(BrandColor);
                        table.Cell().Background(SoftBg).Padding(6).AlignRight().Text(Money(cur, dto.Amount)).Bold().FontColor(BrandColor);
                    });

                    if (!string.IsNullOrWhiteSpace(dto.RejectionOrReversalReason))
                        col.Item().Text($"Reason: {dto.RejectionOrReversalReason}").FontSize(8.5f).FontColor(Colors.Red.Darken2);

                    col.Item().PaddingTop(16).Row(row =>
                    {
                        row.RelativeItem().Border(0.5f).BorderColor(BorderColor).Padding(8).Column(c =>
                        {
                            c.Item().Text("RECORDED BY (MAKER)").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().PaddingTop(14).Text(dto.CreatedByName).SemiBold().FontSize(9);
                            c.Item().Text($"Date: {dto.ExpenseDate:yyyy-MM-dd}").FontSize(7.5f).FontColor(Colors.Grey.Darken1);
                        });
                        row.ConstantItem(12);
                        row.RelativeItem().Border(0.5f).BorderColor(BorderColor).Padding(8).Column(c =>
                        {
                            c.Item().Text("APPROVED BY (FINANCE / OWNER)").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().PaddingTop(14).Text(dto.ApprovedByName ?? "Pending").SemiBold().FontSize(9);
                            c.Item().Text(dto.ApprovedAtUtc.HasValue ? $"{dto.ApprovedAtUtc.Value:yyyy-MM-dd HH:mm} UTC" : "—")
                                .FontSize(7.5f).FontColor(Colors.Grey.Darken1);
                        });
                    });
                });
            });
        }).GeneratePdf();
    }

    public static byte[] BuildAdvancePdf(AdvancePdfDto dto)
    {
        var cur = dto.Company.CurrencyCode;

        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(9.5f));
                page.Header().Element(c => ComposeHeader(c, dto.Company, "ADVANCE PAYMENT VOUCHER", dto.VoucherNumber));
                page.Footer().Element(ComposeFooter);

                page.Content().PaddingVertical(12).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Element(c => StatusBanner(c, "PAYMENT STATUS: PAID — ADVANCE DISBURSED", "#DCFCE7", "#166534"));

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Background(SoftBg).Padding(8).Column(c =>
                        {
                            c.Item().Text("PROJECT SITE").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().Text($"{dto.SiteName} ({dto.SiteCode})").SemiBold();
                            if (!string.IsNullOrWhiteSpace(dto.SiteLocation))
                                c.Item().Text(dto.SiteLocation).FontSize(8.5f);
                            c.Item().PaddingTop(4).Text($"Paid Date: {dto.PaidDate:yyyy-MM-dd}").FontSize(8.5f);
                            c.Item().Text($"Work Order: {dto.WorkOrderNumber ?? "General Advance"}").FontSize(8.5f);
                        });
                        row.ConstantItem(10);
                        row.RelativeItem().Background(SoftBg).Padding(8).Column(c =>
                        {
                            c.Item().Text("PAID TO (CONTRACTOR)").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().Text($"{dto.ContractorName} ({dto.ContractorCode})").SemiBold();
                            if (!string.IsNullOrWhiteSpace(dto.ContractorPhone))
                                c.Item().Text($"Phone: {dto.ContractorPhone}").FontSize(8.5f);
                            if (!string.IsNullOrWhiteSpace(dto.ContractorGst))
                                c.Item().Text($"GSTIN: {dto.ContractorGst}").FontSize(8.5f);
                            if (!string.IsNullOrWhiteSpace(dto.ContractorPan))
                                c.Item().Text($"PAN: {dto.ContractorPan}").FontSize(8.5f);
                        });
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(4);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(2);
                        });

                        table.Header(h =>
                        {
                            h.Cell().Background(BrandColor).Padding(6).Text("Particulars").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(6).Text("Mode").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(6).Text("Reference").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(6).AlignRight().Text($"Amount ({cur})").FontColor(Colors.White).Bold();
                        });

                        var desc = dto.WorkOrderNumber is not null
                            ? $"Advance payment against Work Order {dto.WorkOrderNumber} (recoverable from RA bills)"
                            : "General mobilization advance (recoverable from future RA bills)";

                        table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(8).Text(desc);
                        table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(8).Text(dto.PaymentMode);
                        table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(8).Text(dto.PaymentReference ?? "-");
                        table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(8).AlignRight().Text(dto.Amount.ToString("N2", CultureInfo.InvariantCulture));

                        table.Cell().ColumnSpan(3).Background(SoftBg).Padding(6).AlignRight().Text("Total Advance Paid").Bold().FontColor(BrandColor);
                        table.Cell().Background(SoftBg).Padding(6).AlignRight().Text(Money(cur, dto.Amount)).Bold().FontColor(BrandColor);
                    });

                    if (!string.IsNullOrWhiteSpace(dto.Notes))
                        col.Item().Text($"Notes: {dto.Notes}").FontSize(8.5f).Italic();

                    col.Item().PaddingTop(16).Row(row =>
                    {
                        row.RelativeItem().Border(0.5f).BorderColor(BorderColor).Padding(8).Column(c =>
                        {
                            c.Item().Text("PAID / RECORDED BY").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().PaddingTop(14).Text(dto.RecordedByName).SemiBold().FontSize(9);
                            c.Item().Text($"Date: {dto.PaidDate:yyyy-MM-dd}").FontSize(7.5f).FontColor(Colors.Grey.Darken1);
                        });
                        row.ConstantItem(12);
                        row.RelativeItem().Border(0.5f).BorderColor(BorderColor).Padding(8).Column(c =>
                        {
                            c.Item().Text("RECEIVED BY (CONTRACTOR)").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().PaddingTop(14).Text(dto.ContractorName).SemiBold().FontSize(9);
                            c.Item().Text("Signature & Stamp").FontSize(7.5f).FontColor(Colors.Grey.Darken1);
                        });
                    });
                });
            });
        }).GeneratePdf();
    }
    public static byte[] BuildVendorQuotationPdf(VendorQuotationPdfDto dto)
    {
        var cur = dto.Company.CurrencyCode;

        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(9.5f));
                page.Header().Element(c => ComposeHeader(c, dto.Company, "VENDOR QUOTATION", dto.QuotationNumber));
                page.Footer().Element(ComposeFooter);

                page.Content().PaddingVertical(12).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Background(SoftBg).Padding(8).Column(c =>
                        {
                            c.Item().Text("PROJECT SITE").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().Text($"{dto.SiteName} ({dto.SiteCode})").SemiBold();
                            if (!string.IsNullOrWhiteSpace(dto.SiteLocation))
                                c.Item().Text(dto.SiteLocation).FontSize(8.5f);
                            c.Item().PaddingTop(4).Text($"Date: {dto.QuotationDate:yyyy-MM-dd}").FontSize(8.5f);
                            if (dto.ValidUntil.HasValue)
                                c.Item().Text($"Valid Until: {dto.ValidUntil:yyyy-MM-dd}").FontSize(8.5f);
                            if (!string.IsNullOrWhiteSpace(dto.RequisitionNumber))
                                c.Item().Text($"PR Ref: {dto.RequisitionNumber}").FontSize(8.5f);
                        });
                        row.ConstantItem(10);
                        row.RelativeItem().Background(SoftBg).Padding(8).Column(c =>
                        {
                            c.Item().Text("VENDOR").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().Text(string.IsNullOrWhiteSpace(dto.VendorCode)
                                ? dto.VendorName
                                : $"{dto.VendorName} ({dto.VendorCode})").SemiBold();
                            if (!string.IsNullOrWhiteSpace(dto.VendorPhone))
                                c.Item().Text($"Phone: {dto.VendorPhone}").FontSize(8.5f);
                            if (!string.IsNullOrWhiteSpace(dto.VendorGst))
                                c.Item().Text($"GSTIN: {dto.VendorGst}").FontSize(8.5f);
                            if (dto.DeliveryDays.HasValue)
                                c.Item().Text($"Delivery: {dto.DeliveryDays.Value} days").FontSize(8.5f);
                            if (!string.IsNullOrWhiteSpace(dto.PaymentTerms))
                                c.Item().Text($"Terms: {dto.PaymentTerms}").FontSize(8.5f);
                            c.Item().PaddingTop(4).Text($"Status: {dto.Status}").Bold().FontColor(BrandColor).FontSize(8.5f);
                        });
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.ConstantColumn(68);
                            cols.RelativeColumn(3.3f);
                            cols.ConstantColumn(40);
                            cols.RelativeColumn(1.3f);
                            cols.RelativeColumn(1.4f);
                            cols.ConstantColumn(45);
                            cols.RelativeColumn(1.7f);
                        });

                        table.Header(h =>
                        {
                            h.Cell().Background(BrandColor).Padding(5).Text("Code").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(5).Text("Item Description").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(5).Text("Unit").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(5).AlignRight().Text("Qty").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(5).AlignRight().Text("Rate").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(5).AlignRight().Text("GST %").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(5).AlignRight().Text($"Total ({cur})").FontColor(Colors.White).Bold();
                        });

                        foreach (var l in dto.Lines)
                        {
                            table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).Text(l.MaterialCode ?? "-").FontSize(8);
                            table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).Text(l.ItemDescription).FontSize(8.5f);
                            table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).Text(l.Unit);
                            table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).AlignRight().Text(Qty(l.Quantity));
                            table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).AlignRight().Text(l.UnitRate.ToString("N2", CultureInfo.InvariantCulture));
                            table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).AlignRight().Text($"{l.GstPercent:0.##}%");
                            table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).AlignRight().Text(l.LineTotal.ToString("N2", CultureInfo.InvariantCulture));
                        }
                    });

                    col.Item().AlignRight().Width(240).Column(totals =>
                    {
                        totals.Spacing(3);
                        totals.Item().Row(r =>
                        {
                            r.RelativeItem().Text("Subtotal");
                            r.ConstantItem(120).AlignRight().Text(Money(cur, dto.SubTotal));
                        });
                        totals.Item().Row(r =>
                        {
                            r.RelativeItem().Text("GST Amount");
                            r.ConstantItem(120).AlignRight().Text(Money(cur, dto.GstAmount));
                        });
                        if (dto.FreightAmount > 0m)
                        {
                            totals.Item().Row(r =>
                            {
                                r.RelativeItem().Text("Freight Charges");
                                r.ConstantItem(120).AlignRight().Text(Money(cur, dto.FreightAmount));
                            });
                        }
                        if (dto.DiscountAmount > 0m)
                        {
                            totals.Item().Row(r =>
                            {
                                r.RelativeItem().Text("Less: Discount");
                                r.ConstantItem(120).AlignRight().Text($"-{Money(cur, dto.DiscountAmount)}");
                            });
                        }
                        totals.Item().BorderTop(1).BorderColor(BrandColor).PaddingTop(4).Row(r =>
                        {
                            r.RelativeItem().Text("Grand Total").Bold().FontColor(BrandColor);
                            r.ConstantItem(120).AlignRight().Text(Money(cur, dto.TotalAmount)).Bold().FontColor(BrandColor);
                        });
                    });

                    if (!string.IsNullOrWhiteSpace(dto.Notes))
                        col.Item().Text($"Notes: {dto.Notes}").FontSize(8.5f).Italic();

                    col.Item().PaddingTop(10).Text($"Recorded by: {dto.CreatedByName}").FontSize(8).FontColor(Colors.Grey.Darken1);
                });
            });
        }).GeneratePdf();
    }

    public static byte[] BuildVendorInvoicePdf(VendorInvoicePdfDto dto)
    {
        var cur = dto.Company.CurrencyCode;
        var balanceDue = dto.Status == "Cancelled" ? 0m : Math.Max(0m, dto.NetPayableAmount - dto.PaidAmount);

        var (bannerText, bannerBg, bannerFg) = dto.Status switch
        {
            "Paid" => ("PAYMENT STATUS: PAID IN FULL", "#DCFCE7", "#166534"),
            "PartiallyPaid" => ($"PAYMENT STATUS: PARTIALLY PAID  |  BALANCE DUE: {Money(cur, balanceDue)}", "#FEF3C7", "#92400E"),
            "Disputed" => ("STATUS: DISPUTED", "#FEE2E2", "#991B1B"),
            "Cancelled" => ("STATUS: CANCELLED", "#FEE2E2", "#991B1B"),
            _ => ($"PAYMENT STATUS: PENDING  |  BALANCE DUE: {Money(cur, balanceDue)}", "#DBEAFE", "#1E3A5F")
        };

        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(9.5f));
                page.Header().Element(c => ComposeHeader(c, dto.Company, "VENDOR INVOICE & PAYMENT RECEIPT", dto.InvoiceNumber));
                page.Footer().Element(ComposeFooter);

                page.Content().PaddingVertical(12).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Element(c => StatusBanner(c, bannerText, bannerBg, bannerFg));

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Background(SoftBg).Padding(8).Column(c =>
                        {
                            c.Item().Text("PROJECT SITE & REFERENCES").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().Text($"{dto.SiteName} ({dto.SiteCode})").SemiBold();
                            if (!string.IsNullOrWhiteSpace(dto.SiteLocation))
                                c.Item().Text(dto.SiteLocation).FontSize(8.5f);
                            c.Item().PaddingTop(4).Text($"Invoice Date: {dto.InvoiceDate:yyyy-MM-dd}").FontSize(8.5f);
                            c.Item().Text($"Due Date: {(dto.DueDate.HasValue ? dto.DueDate.Value.ToString("yyyy-MM-dd") : "On Receipt")}").FontSize(8.5f);
                            if (!string.IsNullOrWhiteSpace(dto.VendorBillRef))
                                c.Item().Text($"Vendor Bill Ref: {dto.VendorBillRef}").FontSize(8.5f);
                            if (!string.IsNullOrWhiteSpace(dto.PoNumber))
                                c.Item().Text($"PO: {dto.PoNumber}").FontSize(8.5f);
                            if (!string.IsNullOrWhiteSpace(dto.GrnNumber))
                                c.Item().Text($"GRN: {dto.GrnNumber}").FontSize(8.5f);
                        });
                        row.ConstantItem(10);
                        row.RelativeItem().Background(SoftBg).Padding(8).Column(c =>
                        {
                            c.Item().Text("VENDOR").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().Text(string.IsNullOrWhiteSpace(dto.VendorCode)
                                ? dto.VendorName
                                : $"{dto.VendorName} ({dto.VendorCode})").SemiBold();
                            if (!string.IsNullOrWhiteSpace(dto.VendorPhone))
                                c.Item().Text($"Phone: {dto.VendorPhone}").FontSize(8.5f);
                            if (!string.IsNullOrWhiteSpace(dto.VendorGst))
                                c.Item().Text($"GSTIN: {dto.VendorGst}").FontSize(8.5f);
                            if (!string.IsNullOrWhiteSpace(dto.VendorPan))
                                c.Item().Text($"PAN: {dto.VendorPan}").FontSize(8.5f);
                        });
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(4);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(2);
                        });

                        table.Header(h =>
                        {
                            h.Cell().Background(BrandColor).Padding(5).Text("Description").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(5).AlignRight().Text("Basis").FontColor(Colors.White).Bold();
                            h.Cell().Background(BrandColor).Padding(5).AlignRight().Text($"Amount ({cur})").FontColor(Colors.White).Bold();
                        });

                        void AddRow(string label, string basis, decimal amt, bool isDeduction = false, bool bold = false)
                        {
                            var text = isDeduction && amt > 0m ? $"-{amt:N2}" : amt.ToString("N2", CultureInfo.InvariantCulture);
                            var c1 = table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).Text(label);
                            var c2 = table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).AlignRight().Text(basis);
                            var c3 = table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(5).AlignRight().Text(text);
                            if (bold)
                            {
                                c1.Bold();
                                c2.Bold();
                                c3.Bold();
                            }
                        }

                        AddRow("Taxable Value", "Base", dto.TaxableAmount, bold: true);
                        AddRow("Add: GST", "Tax", dto.GstAmount);
                        if (dto.OtherChargesAmount > 0m)
                            AddRow("Add: Freight / Other Charges", "Charge", dto.OtherChargesAmount);
                        if (dto.DiscountAmount > 0m)
                            AddRow("Less: Discount", "Discount", dto.DiscountAmount, isDeduction: true);
                        AddRow("Invoice Gross Total", "Gross", dto.TotalAmount, bold: true);
                        AddRow("Less: TDS Deducted", $"{dto.TdsPercent:0.##}%", dto.TdsAmount, isDeduction: true);

                        table.Cell().Background(SoftBg).Padding(6).Text("Net Payable Amount").Bold().FontColor(BrandColor);
                        table.Cell().Background(SoftBg).Padding(6).Text("");
                        table.Cell().Background(SoftBg).Padding(6).AlignRight().Text(Money(cur, dto.NetPayableAmount)).Bold().FontColor(BrandColor);

                        AddRow("Total Paid to Date", "Payments", dto.PaidAmount, isDeduction: true);
                        AddRow("Balance Due", "Outstanding", balanceDue, bold: true);
                    });

                    if (dto.Payments.Count > 0)
                    {
                        col.Item().PaddingTop(4).Text("Payment History").FontSize(10).Bold().FontColor(BrandColor);
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(2);
                            });

                            table.Header(h =>
                            {
                                h.Cell().Background(SoftBg).Padding(4).Text("Voucher #").Bold();
                                h.Cell().Background(SoftBg).Padding(4).Text("Date").Bold();
                                h.Cell().Background(SoftBg).Padding(4).Text("Mode").Bold();
                                h.Cell().Background(SoftBg).Padding(4).Text("Reference").Bold();
                                h.Cell().Background(SoftBg).Padding(4).AlignRight().Text($"Paid ({cur})").Bold();
                            });

                            foreach (var p in dto.Payments)
                            {
                                table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(4).Text(p.VoucherNumber);
                                table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(4).Text($"{p.PaidDate:yyyy-MM-dd}");
                                table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(4).Text(p.PaymentMode);
                                table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(4).Text(p.PaymentReference ?? "-");
                                table.Cell().BorderBottom(0.5f).BorderColor(BorderColor).Padding(4).AlignRight().Text(p.Amount.ToString("N2", CultureInfo.InvariantCulture));
                            }
                        });
                    }

                    if (!string.IsNullOrWhiteSpace(dto.Notes))
                        col.Item().Text($"Notes: {dto.Notes}").FontSize(8.5f).Italic();

                    col.Item().PaddingTop(14).Row(row =>
                    {
                        row.RelativeItem().Border(0.5f).BorderColor(BorderColor).Padding(8).Column(c =>
                        {
                            c.Item().Text("RECORDED BY").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().PaddingTop(14).Text(dto.CreatedByName).SemiBold().FontSize(9);
                            c.Item().Text($"Date: {dto.InvoiceDate:yyyy-MM-dd}").FontSize(7.5f).FontColor(Colors.Grey.Darken1);
                        });
                        row.ConstantItem(12);
                        row.RelativeItem().Border(0.5f).BorderColor(BorderColor).Padding(8).Column(c =>
                        {
                            c.Item().Text("VENDOR ACKNOWLEDGEMENT").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().PaddingTop(14).Text(dto.VendorName).SemiBold().FontSize(9);
                            c.Item().Text("Signature & Stamp").FontSize(7.5f).FontColor(Colors.Grey.Darken1);
                        });
                    });
                });
            });
        }).GeneratePdf();
    }
}