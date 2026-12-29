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
    List<PurchaseOrderLinePdfDto> Lines);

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

                    col.Item().PaddingTop(14).Border(0.5f).BorderColor(BorderColor).Padding(8).Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("PREPARED BY").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().PaddingTop(12).Text(dto.CreatedByName).SemiBold();
                        });
                        row.RelativeItem().AlignRight().Column(c =>
                        {
                            c.Item().AlignRight().Text("ISSUED STATUS").FontSize(7.5f).Bold().FontColor(BrandColor);
                            c.Item().PaddingTop(12).AlignRight().Text(dto.IssuedAtUtc.HasValue
                                ? $"Issued {dto.IssuedAtUtc.Value:yyyy-MM-dd HH:mm} UTC"
                                : "Draft — Not Yet Issued").FontSize(8.5f);
                        });
                    });
                });
            });
        }).GeneratePdf();
    }
}