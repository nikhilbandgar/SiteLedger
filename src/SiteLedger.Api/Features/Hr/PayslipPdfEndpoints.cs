using System.Globalization;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Hr;

public static class PayslipPdfEndpoints
{
    private static readonly CultureInfo InrCulture = CultureInfo.GetCultureInfo("en-IN");

    private static bool HasFullPayrollAccess(UserRole? role) =>
        role is UserRole.Owner or UserRole.SuperAdmin or UserRole.HrAdmin or UserRole.Accountant;

    private static string Fmt(decimal amount) => $"₹{amount.ToString("N2", InrCulture)}";

    private static string MaskAccount(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "—";
        var trimmed = raw.Trim();
        return trimmed.Length <= 4 ? trimmed : $"XXXX{trimmed[^4..]}";
    }

    public static IEndpointRouteBuilder MapPayslipPdfEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/exports/payslips/{payslipId:guid}/pdf", async (
            Guid payslipId,
            bool? inline,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            HttpContext http,
            CancellationToken ct) =>
        {
            if (tenant.UserId is null || tenant.CompanyId is null)
                return Results.Unauthorized();

            var slip = await db.Payslips.AsNoTracking()
                .Include(p => p.PayrollRun)
                .Include(p => p.Employee)
                .Include(p => p.Payments)
                .FirstOrDefaultAsync(p => p.Id == payslipId, ct);

            if (slip is null)
                return Results.NotFound();

            var isFullAccess = HasFullPayrollAccess(tenant.Role);
            if (!isFullAccess)
            {
                var isOwnSlip = slip.Employee.LinkedUserId == tenant.UserId.Value;
                var isReleased = slip.PayrollRun.Status is
                    PayrollRunStatus.Approved or PayrollRunStatus.PartiallyPaid or PayrollRunStatus.Paid;

                if (!isOwnSlip || !isReleased)
                    return Results.Forbid();
            }

            var company = await db.Companies.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == tenant.CompanyId.Value, ct);

            var companyName = company?.Name ?? "SiteLedger";
            var periodLabel = new DateOnly(slip.PayrollRun.Year, slip.PayrollRun.Month, 1)
                .ToString("MMMM yyyy", CultureInfo.InvariantCulture);

            var pdfBytes = BuildPayslipPdf(companyName, periodLabel, slip);
            var fileName = $"{slip.PayslipNumber}_{slip.EmployeeCode}.pdf";

            if (inline == true)
            {
                http.Response.Headers.ContentDisposition = $"inline; filename=\"{fileName}\"";
                return Results.File(pdfBytes, "application/pdf");
            }

            return Results.File(pdfBytes, "application/pdf", fileName);
        })
        .WithTags("Exports")
        .RequireAuthorization();

        return app;
    }

    private static byte[] BuildPayslipPdf(string companyName, string periodLabel, Payslip slip)
    {
        var earnings = new (string Label, decimal Value)[]
        {
            ("Basic Salary", slip.ProratedBasic),
            ("House Rent Allowance (HRA)", slip.ProratedHra),
            ("Special Allowance", slip.ProratedSpecialAllowance),
            ("Other Allowance", slip.ProratedOtherAllowance),
            ($"Overtime ({slip.OvertimeHours:0.##} hrs)", slip.OvertimePay),
            ("Bonus / Incentive", slip.BonusAmount)
        };

        var deductions = new (string Label, decimal Value)[]
        {
            ("Provident Fund (PF)", slip.PfDeduction),
            ("ESIC", slip.EsiDeduction),
            ("Professional Tax (PT)", slip.ProfessionalTax),
            ("TDS", slip.TdsDeduction),
            ("Other Deductions", slip.OtherDeductions)
        };

        var rowCount = Math.Max(earnings.Length, deductions.Length);

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(t => t.FontSize(9.5f).FontColor(Colors.Grey.Darken4));

                page.Header().BorderBottom(1).BorderColor("#1e3a5f").PaddingBottom(8).Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text(companyName).FontSize(16).Bold().FontColor("#1e3a5f");
                        col.Item().Text($"Salary Slip — {periodLabel}").FontSize(11).SemiBold();
                    });
                    row.ConstantItem(170).AlignRight().Column(col =>
                    {
                        col.Item().Text($"Payslip #: {slip.PayslipNumber}").Bold();
                        col.Item().Text($"Run: {slip.PayrollRun.RunNumber}").FontSize(8.5f);
                        col.Item().Text($"Status: {slip.PaymentStatus}").FontSize(8.5f);
                    });
                });

                page.Content().PaddingVertical(12).Column(col =>
                {
                    col.Spacing(10);

                    // Employee & Bank Summary
                    col.Item().Border(0.75f).BorderColor(Colors.Grey.Lighten2).Padding(8).Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn();
                            c.RelativeColumn();
                        });

                        void Pair(string k1, string v1, string k2, string v2)
                        {
                            t.Cell().PaddingVertical(2).Text(txt =>
                            {
                                txt.Span($"{k1}: ").SemiBold();
                                txt.Span(v1);
                            });
                            t.Cell().PaddingVertical(2).Text(txt =>
                            {
                                txt.Span($"{k2}: ").SemiBold();
                                txt.Span(v2);
                            });
                        }

                        Pair("Employee", $"{slip.EmployeeName} ({slip.EmployeeCode})", "PAN", slip.PanNumber ?? "—");
                        Pair("Designation", slip.Designation, "PF UAN", slip.UanNumber ?? "—");
                        Pair("Department", slip.Department, "ESIC", slip.EsicNumber ?? "—");
                        Pair("Site", slip.SiteCode ?? "HQ", "Bank", slip.BankName ?? "—");
                        Pair("Payable Days", $"{slip.PayableDays:0.#} / {slip.DaysInMonth}", "Account / IFSC", $"{MaskAccount(slip.BankAccountNumber)} / {slip.BankIfsc ?? "—"}");
                    });

                    // Attendance Strip
                    col.Item().Background("#f8fafc").Padding(6).Text(
                        $"Attendance — Present: {slip.PresentDays:0.#} | Half Day: {slip.HalfDays:0.#} | Paid Leave: {slip.PaidLeaveDays:0.#} | LOP: {slip.LopDays:0.#} | Absent: {slip.AbsentDays:0.#} | Holiday/WO: {(slip.HolidayDays + slip.WeekOffDays):0.#}")
                        .FontSize(8.5f);

                    // Earnings vs Deductions Table
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(3);
                            c.RelativeColumn(1.6f);
                            c.RelativeColumn(3);
                            c.RelativeColumn(1.6f);
                        });

                        t.Header(h =>
                        {
                            static IContainer HeadCell(IContainer c) =>
                                c.Background("#1e3a5f").Padding(5);

                            h.Cell().Element(HeadCell).Text("Earnings").FontColor(Colors.White).Bold();
                            h.Cell().Element(HeadCell).AlignRight().Text("Amount").FontColor(Colors.White).Bold();
                            h.Cell().Element(HeadCell).Text("Deductions").FontColor(Colors.White).Bold();
                            h.Cell().Element(HeadCell).AlignRight().Text("Amount").FontColor(Colors.White).Bold();
                        });

                        for (var i = 0; i < rowCount; i++)
                        {
                            var bg = i % 2 == 0 ? "#ffffff" : "#f8fafc";
                            (string Label, decimal Value) e = i < earnings.Length ? earnings[i] : ("", 0m);
                            (string Label, decimal Value) d = i < deductions.Length ? deductions[i] : ("", 0m);

                            t.Cell().Background(bg).BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(e.Label);
                            t.Cell().Background(bg).BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten3).Padding(5).AlignRight().Text(e.Label.Length > 0 ? Fmt(e.Value) : "");
                            t.Cell().Background(bg).BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(d.Label);
                            t.Cell().Background(bg).BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten3).Padding(5).AlignRight().Text(d.Label.Length > 0 ? Fmt(d.Value) : "");
                        }

                        t.Cell().Background("#eef3f8").Padding(6).Text("Gross Earnings").Bold();
                        t.Cell().Background("#eef3f8").Padding(6).AlignRight().Text(Fmt(slip.GrossEarnings)).Bold();
                        t.Cell().Background("#eef3f8").Padding(6).Text("Total Deductions").Bold();
                        t.Cell().Background("#eef3f8").Padding(6).AlignRight().Text(Fmt(slip.TotalDeductions)).Bold();
                    });

                    // Net Pay Highlight
                    col.Item().Border(1).BorderColor("#1e3a5f").Background("#eef3f8").Padding(10).Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("Net Payable").FontSize(11).Bold().FontColor("#1e3a5f");
                            if (!string.IsNullOrWhiteSpace(slip.BonusRemarks) || !string.IsNullOrWhiteSpace(slip.DeductionRemarks))
                            {
                                c.Item().Text($"Notes: {string.Join(" | ", new[] { slip.BonusRemarks, slip.DeductionRemarks }.Where(x => !string.IsNullOrWhiteSpace(x)))}").FontSize(8);
                            }
                        });
                        row.ConstantItem(180).AlignRight().Column(c =>
                        {
                            c.Item().Text(Fmt(slip.NetPayable)).FontSize(14).Bold().FontColor("#1e3a5f");
                            c.Item().Text($"Paid: {Fmt(slip.PaidAmount)} | Due: {Fmt(Math.Max(0m, slip.NetPayable - slip.PaidAmount))}").FontSize(8.5f);
                        });
                    });

                    // Payout History (if any)
                    if (slip.Payments.Count > 0)
                    {
                        col.Item().Text("Disbursement History").Bold().FontSize(10);
                        col.Item().Table(t =>
                        {
                            t.ColumnsDefinition(c =>
                            {
                                c.RelativeColumn(2);
                                c.RelativeColumn(1.5f);
                                c.RelativeColumn(1.5f);
                                c.RelativeColumn(2.5f);
                                c.RelativeColumn(1.5f);
                            });

                            t.Header(h =>
                            {
                                h.Cell().BorderBottom(1).Padding(4).Text("Voucher").Bold();
                                h.Cell().BorderBottom(1).Padding(4).Text("Date").Bold();
                                h.Cell().BorderBottom(1).Padding(4).Text("Mode").Bold();
                                h.Cell().BorderBottom(1).Padding(4).Text("Reference").Bold();
                                h.Cell().BorderBottom(1).Padding(4).AlignRight().Text("Amount").Bold();
                            });

                            foreach (var p in slip.Payments.OrderBy(x => x.PaidDate))
                            {
                                t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten3).Padding(4).Text(p.VoucherNumber);
                                t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten3).Padding(4).Text(p.PaidDate.ToString("yyyy-MM-dd"));
                                t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten3).Padding(4).Text(p.PaymentMode.ToString());
                                t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten3).Padding(4).Text(p.PaymentReference ?? "—");
                                t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten3).Padding(4).AlignRight().Text(Fmt(p.Amount));
                            }
                        });
                    }
                });

                page.Footer().AlignCenter().Text("System-generated salary slip — no physical signature required.")
                    .FontSize(8).FontColor(Colors.Grey.Darken1);
            });
        }).GeneratePdf();
    }
}