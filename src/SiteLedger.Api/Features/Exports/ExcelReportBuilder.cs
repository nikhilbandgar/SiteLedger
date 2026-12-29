using ClosedXML.Excel;

namespace SiteLedger.Api.Features.Exports;

public sealed record FinanceLedgerRowDto(
    DateOnly EntryDate,
    string EntryType,
    decimal Amount,
    string? CostHead,
    string? ContractorName,
    string ReferenceType,
    string ReferenceNumber,
    string Description,
    string RecordedBy);

public sealed record RaBillExcelRowDto(
    string BillNumber,
    DateOnly BillDate,
    string ContractorName,
    string WorkOrderNumber,
    decimal GrossWorkAmount,
    decimal GstAmount,
    decimal RetentionAmount,
    decimal AdvanceRecoveryAmount,
    decimal OtherDeductionsAmount,
    decimal TdsAmount,
    decimal NetPayableAmount,
    decimal PaidAmount,
    string Status);

public sealed record ClientInvoiceExcelRowDto(
    string InvoiceNumber,
    DateOnly InvoiceDate,
    DateOnly? DueDate,
    string MilestoneTitle,
    decimal BaseAmount,
    decimal GstAmount,
    decimal TotalAmount,
    decimal ReceivedAmount,
    string Status);

public sealed record BoqExcelRowDto(
    string ItemCode,
    string CostHead,
    string Description,
    string Unit,
    decimal Quantity,
    decimal UnitRate);

public sealed record StockBalanceExcelRowDto(
    string MaterialCode,
    string MaterialName,
    string Category,
    string Unit,
    decimal QuantityOnHand,
    decimal ReorderLevel,
    decimal AverageUnitCost,
    bool IsLowStock);

public sealed record StockLedgerExcelRowDto(
    DateOnly MovementDate,
    string MaterialCode,
    string MaterialName,
    string Unit,
    string MovementType,
    decimal QuantityDelta,
    decimal BalanceAfter,
    decimal UnitCost,
    string ReferenceType,
    string ReferenceNumber,
    string? Remarks);

public static class ExcelReportBuilder
{
    private static readonly XLColor HeaderFill = XLColor.FromHtml("#1E3A5F");
    private static readonly XLColor TotalFill = XLColor.FromHtml("#E2E8F0");

    private static void StyleHeader(IXLWorksheet ws, int row, int colCount)
    {
        var range = ws.Range(row, 1, row, colCount);
        range.Style.Font.Bold = true;
        range.Style.Font.FontColor = XLColor.White;
        range.Style.Fill.BackgroundColor = HeaderFill;
        ws.SheetView.FreezeRows(row);
    }

    private static void WriteDate(IXLCell cell, DateOnly? date)
    {
        if (!date.HasValue) return;
        cell.Value = date.Value.ToDateTime(TimeOnly.MinValue);
        cell.Style.DateFormat.Format = "yyyy-mm-dd";
    }

    public static byte[] BuildFinanceWorkbook(
        string companyName,
        string siteCode,
        string siteName,
        string currency,
        decimal approvedBudget,
        decimal earnedContractorCost,
        decimal siteExpenses,
        decimal clientBilled,
        decimal clientReceived,
        decimal cashOutflow,
        decimal unrecoveredAdvances,
        decimal netPayableDue,
        decimal retentionHeld,
        decimal tdsWithheld,
        List<FinanceLedgerRowDto> ledger,
        List<RaBillExcelRowDto> raBills,
        List<ClientInvoiceExcelRowDto> clientInvoices)
    {
        using var wb = new XLWorkbook();

        // Sheet 1: Summary
        var s = wb.Worksheets.Add("Summary");
        s.Cell(1, 1).Value = $"{companyName} — Site Finance Summary ({siteCode})";
        s.Cell(1, 1).Style.Font.Bold = true;
        s.Cell(1, 1).Style.Font.FontSize = 13;
        s.Cell(2, 1).Value = $"{siteName} | Currency: {currency} | Exported: {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC";

        var kpis = new (string Label, decimal Value)[]
        {
            ("Approved Budget", approvedBudget),
            ("Earned Contractor Cost", earnedContractorCost),
            ("Approved Site Expenses (net)", siteExpenses),
            ("Total Accrued Cost", earnedContractorCost + siteExpenses),
            ("Remaining Budget", approvedBudget - (earnedContractorCost + siteExpenses)),
            ("Client Billed (net of void)", clientBilled),
            ("Client Received", clientReceived),
            ("Client Receivable", clientBilled - clientReceived),
            ("Cash Outflow", cashOutflow),
            ("Net Cashflow", clientReceived - cashOutflow),
            ("Unrecovered Contractor Advances", unrecoveredAdvances),
            ("Contractor Net Payable Due", netPayableDue),
            ("Retention Held Balance", retentionHeld),
            ("TDS Withheld", tdsWithheld)
        };

        s.Cell(4, 1).Value = "Metric";
        s.Cell(4, 2).Value = $"Amount ({currency})";
        StyleHeader(s, 4, 2);

        for (var i = 0; i < kpis.Length; i++)
        {
            s.Cell(5 + i, 1).Value = kpis[i].Label;
            s.Cell(5 + i, 2).Value = kpis[i].Value;
            s.Cell(5 + i, 2).Style.NumberFormat.Format = "#,##0.00";
        }
        s.Columns().AdjustToContents(1, 200);

        // Sheet 2: Immutable Ledger
        var l = wb.Worksheets.Add("Ledger");
        string[] lHeaders = ["Date", "Entry Type", $"Amount ({currency})", "Cost Head", "Contractor", "Ref Type", "Ref Number", "Description", "Recorded By"];
        for (var c = 0; c < lHeaders.Length; c++) l.Cell(1, c + 1).Value = lHeaders[c];
        StyleHeader(l, 1, lHeaders.Length);

        for (var i = 0; i < ledger.Count; i++)
        {
            var r = i + 2;
            var item = ledger[i];
            WriteDate(l.Cell(r, 1), item.EntryDate);
            l.Cell(r, 2).Value = item.EntryType;
            l.Cell(r, 3).Value = item.Amount;
            l.Cell(r, 4).Value = item.CostHead ?? "";
            l.Cell(r, 5).Value = item.ContractorName ?? "";
            l.Cell(r, 6).Value = item.ReferenceType;
            l.Cell(r, 7).Value = item.ReferenceNumber;
            l.Cell(r, 8).Value = item.Description;
            l.Cell(r, 9).Value = item.RecordedBy;
        }
        l.Column(3).Style.NumberFormat.Format = "#,##0.00";
        l.Columns().AdjustToContents(1, 500);

        // Sheet 3: RA Bills
        var b = wb.Worksheets.Add("RA Bills");
        string[] bHeaders = ["Bill #", "Bill Date", "Contractor", "Work Order", "Gross", "GST", "Retention", "Adv Recovery", "Other Ded.", "TDS", "Net Payable", "Paid", "Balance Due", "Status"];
        for (var c = 0; c < bHeaders.Length; c++) b.Cell(1, c + 1).Value = bHeaders[c];
        StyleHeader(b, 1, bHeaders.Length);

        for (var i = 0; i < raBills.Count; i++)
        {
            var r = i + 2;
            var x = raBills[i];
            b.Cell(r, 1).Value = x.BillNumber;
            WriteDate(b.Cell(r, 2), x.BillDate);
            b.Cell(r, 3).Value = x.ContractorName;
            b.Cell(r, 4).Value = x.WorkOrderNumber;
            b.Cell(r, 5).Value = x.GrossWorkAmount;
            b.Cell(r, 6).Value = x.GstAmount;
            b.Cell(r, 7).Value = x.RetentionAmount;
            b.Cell(r, 8).Value = x.AdvanceRecoveryAmount;
            b.Cell(r, 9).Value = x.OtherDeductionsAmount;
            b.Cell(r, 10).Value = x.TdsAmount;
            b.Cell(r, 11).Value = x.NetPayableAmount;
            b.Cell(r, 12).Value = x.PaidAmount;
            b.Cell(r, 13).FormulaA1 = $"=K{r}-L{r}";
            b.Cell(r, 14).Value = x.Status;
        }
        b.Columns(5, 13).Style.NumberFormat.Format = "#,##0.00";
        b.Columns().AdjustToContents(1, 500);

        // Sheet 4: Client Invoices
        var inv = wb.Worksheets.Add("Client Invoices");
        string[] iHeaders = ["Invoice #", "Invoice Date", "Due Date", "Milestone", "Base", "GST", "Total", "Received", "Outstanding", "Status"];
        for (var c = 0; c < iHeaders.Length; c++) inv.Cell(1, c + 1).Value = iHeaders[c];
        StyleHeader(inv, 1, iHeaders.Length);

        for (var i = 0; i < clientInvoices.Count; i++)
        {
            var r = i + 2;
            var x = clientInvoices[i];
            inv.Cell(r, 1).Value = x.InvoiceNumber;
            WriteDate(inv.Cell(r, 2), x.InvoiceDate);
            WriteDate(inv.Cell(r, 3), x.DueDate);
            inv.Cell(r, 4).Value = x.MilestoneTitle;
            inv.Cell(r, 5).Value = x.BaseAmount;
            inv.Cell(r, 6).Value = x.GstAmount;
            inv.Cell(r, 7).Value = x.TotalAmount;
            inv.Cell(r, 8).Value = x.ReceivedAmount;
            inv.Cell(r, 9).FormulaA1 = $"=IF(J{r}=\"Voided\",0,G{r}-H{r})";
            inv.Cell(r, 10).Value = x.Status;
        }
        inv.Columns(5, 9).Style.NumberFormat.Format = "#,##0.00";
        inv.Columns().AdjustToContents(1, 500);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public static byte[] BuildBoqWorkbook(
        string companyName,
        string siteCode,
        string siteName,
        string currency,
        List<BoqExcelRowDto> items)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("BOQ");

        ws.Cell(1, 1).Value = $"{companyName} — Bill of Quantities ({siteCode}: {siteName})";
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 12;

        string[] headers = ["Item Code", "Cost Head", "Description", "Unit", "Quantity", $"Unit Rate ({currency})", $"Planned Amount ({currency})"];
        for (var c = 0; c < headers.Length; c++) ws.Cell(3, c + 1).Value = headers[c];
        StyleHeader(ws, 3, headers.Length);

        var firstDataRow = 4;
        for (var i = 0; i < items.Count; i++)
        {
            var r = firstDataRow + i;
            var x = items[i];
            ws.Cell(r, 1).Value = x.ItemCode;
            ws.Cell(r, 2).Value = x.CostHead;
            ws.Cell(r, 3).Value = x.Description;
            ws.Cell(r, 4).Value = x.Unit;
            ws.Cell(r, 5).Value = x.Quantity;
            ws.Cell(r, 6).Value = x.UnitRate;
            ws.Cell(r, 7).FormulaA1 = $"=E{r}*F{r}";
        }

        if (items.Count > 0)
        {
            var lastDataRow = firstDataRow + items.Count - 1;
            var totalRow = lastDataRow + 1;
            ws.Cell(totalRow, 6).Value = "Total Planned";
            ws.Cell(totalRow, 7).FormulaA1 = $"=SUM(G{firstDataRow}:G{lastDataRow})";
            ws.Range(totalRow, 1, totalRow, 7).Style.Font.Bold = true;
            ws.Range(totalRow, 1, totalRow, 7).Style.Fill.BackgroundColor = TotalFill;
        }

        ws.Column(5).Style.NumberFormat.Format = "#,##0.000";
        ws.Columns(6, 7).Style.NumberFormat.Format = "#,##0.00";
        ws.Columns().AdjustToContents(1, 500);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public static byte[] BuildStockWorkbook(
        string companyName,
        string siteCode,
        string siteName,
        string currency,
        List<StockBalanceExcelRowDto> balances,
        List<StockLedgerExcelRowDto> ledger)
    {
        using var wb = new XLWorkbook();

        var s = wb.Worksheets.Add("Current Stock");
        string[] sHeaders = ["Code", "Material", "Category", "Unit", "On Hand", "Reorder Level", $"Avg Cost ({currency})", $"Stock Value ({currency})", "Alert"];
        for (var c = 0; c < sHeaders.Length; c++) s.Cell(1, c + 1).Value = sHeaders[c];
        StyleHeader(s, 1, sHeaders.Length);

        for (var i = 0; i < balances.Count; i++)
        {
            var r = i + 2;
            var x = balances[i];
            s.Cell(r, 1).Value = x.MaterialCode;
            s.Cell(r, 2).Value = x.MaterialName;
            s.Cell(r, 3).Value = x.Category;
            s.Cell(r, 4).Value = x.Unit;
            s.Cell(r, 5).Value = x.QuantityOnHand;
            s.Cell(r, 6).Value = x.ReorderLevel;
            s.Cell(r, 7).Value = x.AverageUnitCost;
            s.Cell(r, 8).FormulaA1 = $"=E{r}*G{r}";
            s.Cell(r, 9).Value = x.IsLowStock ? "LOW STOCK" : "OK";
        }
        s.Columns(5, 6).Style.NumberFormat.Format = "#,##0.000";
        s.Columns(7, 8).Style.NumberFormat.Format = "#,##0.00";
        s.Columns().AdjustToContents(1, 500);

        var l = wb.Worksheets.Add("Stock Ledger");
        string[] lHeaders = ["Date", "Code", "Material", "Unit", "Movement", "Delta", "Balance After", $"Unit Cost ({currency})", "Ref Type", "Ref Number", "Remarks"];
        for (var c = 0; c < lHeaders.Length; c++) l.Cell(1, c + 1).Value = lHeaders[c];
        StyleHeader(l, 1, lHeaders.Length);

        for (var i = 0; i < ledger.Count; i++)
        {
            var r = i + 2;
            var x = ledger[i];
            WriteDate(l.Cell(r, 1), x.MovementDate);
            l.Cell(r, 2).Value = x.MaterialCode;
            l.Cell(r, 3).Value = x.MaterialName;
            l.Cell(r, 4).Value = x.Unit;
            l.Cell(r, 5).Value = x.MovementType;
            l.Cell(r, 6).Value = x.QuantityDelta;
            l.Cell(r, 7).Value = x.BalanceAfter;
            l.Cell(r, 8).Value = x.UnitCost;
            l.Cell(r, 9).Value = x.ReferenceType;
            l.Cell(r, 10).Value = x.ReferenceNumber;
            l.Cell(r, 11).Value = x.Remarks ?? "";
        }
        l.Columns(6, 7).Style.NumberFormat.Format = "#,##0.000";
        l.Column(8).Style.NumberFormat.Format = "#,##0.00";
        l.Columns().AdjustToContents(1, 500);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}