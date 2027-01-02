using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Hr;

public sealed record GeneratePayrollRunRequest(
    int Year,
    int Month,
    Guid? SiteId,
    bool TreatUnmarkedAsPayable,
    string? Notes);

public sealed record AdjustPayslipRequest(
    decimal? PayableDays,
    decimal BonusAmount,
    string? BonusRemarks,
    decimal PfDeduction,
    decimal EsiDeduction,
    decimal ProfessionalTax,
    decimal TdsDeduction,
    decimal OtherDeductions,
    string? DeductionRemarks);

public sealed record RejectPayrollRunRequest(string Reason);

public sealed record RecordPayrollPaymentRequest(
    string? VoucherNumber,
    DateOnly PaidDate,
    decimal Amount,
    string? PaymentMode,
    string? PaymentReference,
    string? Notes,
    string? IdempotencyKey);
public sealed record BulkPayPayrollRunRequest(
    DateOnly PaidDate,
    string? PaymentMode,
    string? ReferencePrefix,
    string? Notes);

public static class PayrollEndpoints
{
    private static readonly string[] FullAccessRoles =
    [
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.HrAdmin),
        nameof(UserRole.Accountant)
    ];

    private static readonly string[] PrepareRoles =
    [
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.HrAdmin),
        nameof(UserRole.Accountant)
    ];

    private static readonly string[] ApproveRoles =
    [
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.HrAdmin),
        nameof(UserRole.Accountant)
    ];

    private static readonly string[] DisburseRoles =
    [
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.Accountant)
    ];

    private static decimal Round2(decimal v) =>
        Math.Round(v, 2, MidpointRounding.AwayFromZero);

    private static string? Clean(string? v) =>
        string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private static bool TryParsePaymentMode(string? raw, out PaymentMode mode)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            mode = Domain.PaymentMode.BankTransfer;
            return true;
        }
        return Enum.TryParse(raw.Trim(), ignoreCase: true, out mode) && Enum.IsDefined(mode);
    }

    private static bool IsDuplicateKey(DbUpdateException ex)
    {
        var msg = ex.InnerException?.Message ?? ex.Message;
        return msg.Contains("23505", StringComparison.OrdinalIgnoreCase)
            || msg.Contains("duplicate key", StringComparison.OrdinalIgnoreCase);
    }

    private static void RecomputeTotals(Payslip ps)
    {
        ps.GrossEarnings = Round2(
            ps.ProratedBasic +
            ps.ProratedHra +
            ps.ProratedSpecialAllowance +
            ps.ProratedOtherAllowance +
            ps.OvertimePay +
            ps.BonusAmount);

        ps.TotalDeductions = Round2(
            ps.PfDeduction +
            ps.EsiDeduction +
            ps.ProfessionalTax +
            ps.TdsDeduction +
            ps.OtherDeductions);

        ps.NetPayable = Math.Max(0m, Round2(ps.GrossEarnings - ps.TotalDeductions));
    }

    private static void RecomputeRunTotals(PayrollRun run, IReadOnlyCollection<Payslip> payslips)
    {
        run.EmployeeCount = payslips.Count;
        run.TotalGross = Round2(payslips.Sum(p => p.GrossEarnings));
        run.TotalOvertimePay = Round2(payslips.Sum(p => p.OvertimePay));
        run.TotalDeductions = Round2(payslips.Sum(p => p.TotalDeductions));
        run.TotalNetPayable = Round2(payslips.Sum(p => p.NetPayable));
        run.TotalPaid = Round2(payslips.Sum(p => p.PaidAmount));
        run.UpdatedAtUtc = DateTime.UtcNow;
    }

    private static void SyncPaymentStatuses(PayrollRun run)
    {
        foreach (var p in run.Payslips)
        {
            if (p.PaidAmount >= p.NetPayable && p.NetPayable > 0m)
                p.PaymentStatus = PayslipPaymentStatus.Paid;
            else if (p.PaidAmount > 0m)
                p.PaymentStatus = PayslipPaymentStatus.PartiallyPaid;
            else
                p.PaymentStatus = PayslipPaymentStatus.Unpaid;
        }

        run.TotalPaid = Round2(run.Payslips.Sum(p => p.PaidAmount));
        if (run.Payslips.Count > 0 && run.Payslips.All(p => p.PaymentStatus == PayslipPaymentStatus.Paid))
            run.Status = PayrollRunStatus.Paid;
        else if (run.TotalPaid > 0m)
            run.Status = PayrollRunStatus.PartiallyPaid;
        else if (run.Status is PayrollRunStatus.PartiallyPaid or PayrollRunStatus.Paid)
            run.Status = PayrollRunStatus.Approved;
        run.UpdatedAtUtc = DateTime.UtcNow;
    }

    private static async Task<int> GetNextSequenceAsync(
        IQueryable<string> existingQuery, string stem, CancellationToken ct)
    {
        var codes = await existingQuery.Where(c => c.StartsWith(stem)).ToListAsync(ct);
        var max = 0;
        foreach (var c in codes)
        {
            if (c.Length > stem.Length && int.TryParse(c[stem.Length..], out var n) && n > max)
                max = n;
        }
        return max + 1;
    }

    private sealed record CalculatedAttendance(
        decimal EmployedDays,
        decimal PresentDays,
        decimal AbsentDays,
        decimal HalfDays,
        decimal PaidLeaveDays,
        decimal LopDays,
        decimal HolidayDays,
        decimal WeekOffDays,
        decimal UnmarkedDays,
        decimal PayableDays,
        decimal WorkedHours,
        decimal OvertimeHours);

    private static CalculatedAttendance CalculateAttendance(
        Employee emp,
        DateOnly start,
        DateOnly end,
        bool treatUnmarkedAsPayable,
        List<EmployeeAttendance> attItems,
        List<EmployeeLeaveRequest> lopLeaves)
    {
        var activeStart = emp.DateOfJoining > start ? emp.DateOfJoining : start;
        var activeEnd = emp.DateOfExit.HasValue && emp.DateOfExit.Value < end ? emp.DateOfExit.Value : end;
        var employedDays = activeEnd < activeStart ? 0 : (activeEnd.DayNumber - activeStart.DayNumber) + 1;

        var attByDate = attItems
            .GroupBy(a => a.AttendanceDate)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.UpdatedAtUtc).First());

        var lopFullDates = new HashSet<DateOnly>();
        var lopHalfDates = new HashSet<DateOnly>();
        foreach (var lv in lopLeaves)
        {
            var lvStart = lv.FromDate < activeStart ? activeStart : lv.FromDate;
            var lvEnd = lv.ToDate > activeEnd ? activeEnd : lv.ToDate;
            for (var d = lvStart; d <= lvEnd; d = d.AddDays(1))
            {
                if (lv.IsHalfDay) lopHalfDates.Add(d);
                else lopFullDates.Add(d);
            }
        }

        decimal present = 0m, absent = 0m, half = 0m, paidLeave = 0m, lop = 0m, holiday = 0m, weekOff = 0m, unmarked = 0m;
        decimal workedHours = 0m, otHours = 0m;

        for (var d = activeStart; d <= activeEnd; d = d.AddDays(1))
        {
            if (attByDate.TryGetValue(d, out var a))
            {
                workedHours += a.WorkedHours;
                otHours += a.OvertimeHours;
                switch (a.Status)
                {
                    case AttendanceStatus.Present:
                        present += 1m;
                        break;
                    case AttendanceStatus.Absent:
                        absent += 1m;
                        break;
                    case AttendanceStatus.HalfDay:
                        half += 1m;
                        if (lopHalfDates.Contains(d)) lop += 0.5m;
                        break;
                    case AttendanceStatus.Leave:
                        if (lopFullDates.Contains(d)) lop += 1m;
                        else if (lopHalfDates.Contains(d)) { paidLeave += 0.5m; lop += 0.5m; }
                        else paidLeave += 1m;
                        break;
                    case AttendanceStatus.Holiday:
                        holiday += 1m;
                        break;
                    case AttendanceStatus.WeekOff:
                        weekOff += 1m;
                        break;
                }
            }
            else if (lopFullDates.Contains(d))
            {
                lop += 1m;
            }
            else if (lopHalfDates.Contains(d))
            {
                lop += 0.5m;
                unmarked += 0.5m;
            }
            else
            {
                unmarked += 1m;
            }
        }

        var rawPayable = present + paidLeave + holiday + weekOff + (half * 0.5m) + (treatUnmarkedAsPayable ? unmarked : 0m);
        var payable = Math.Min(employedDays, Math.Max(0m, rawPayable));

        return new CalculatedAttendance(
            employedDays, present, absent, half, paidLeave, lop, holiday, weekOff, unmarked,
            payable, Round2(workedHours), Round2(otHours));
    }

    private static void ApplyCalculationToPayslip(
        Payslip ps,
        Employee emp,
        EmployeeSalaryStructure sal,
        CalculatedAttendance att,
        int daysInMonth)
    {
        ps.SalaryStructureId = sal.Id;
        ps.EmployeeCode = emp.EmployeeCode;
        ps.EmployeeName = emp.FullName;
        ps.Designation = emp.Designation;
        ps.Department = emp.Department;
        ps.SiteCode = emp.AssignedSite?.SiteCode;
        ps.SiteName = emp.AssignedSite?.Name;
        ps.Phone = emp.Phone;
        ps.PanNumber = emp.PanNumber;
        ps.UanNumber = emp.UanNumber;
        ps.EsicNumber = emp.EsicNumber;
        ps.BankName = emp.BankName;
        ps.BankAccountNumber = emp.BankAccountNumber;
        ps.BankIfsc = emp.BankIfsc;

        ps.DaysInMonth = daysInMonth;
        ps.EmployedDays = att.EmployedDays;
        ps.PresentDays = att.PresentDays;
        ps.AbsentDays = att.AbsentDays;
        ps.HalfDays = att.HalfDays;
        ps.PaidLeaveDays = att.PaidLeaveDays;
        ps.LopDays = att.LopDays;
        ps.HolidayDays = att.HolidayDays;
        ps.WeekOffDays = att.WeekOffDays;
        ps.UnmarkedDays = att.UnmarkedDays;
        ps.PayableDays = att.PayableDays;
        ps.WorkedHours = att.WorkedHours;
        ps.OvertimeHours = att.OvertimeHours;

        var factor = daysInMonth > 0 ? Math.Min(1m, ps.PayableDays / daysInMonth) : 0m;
        ps.BaseMonthlyGross = Round2(
            sal.BasicMonthly + sal.HraMonthly + sal.SpecialAllowanceMonthly + sal.OtherAllowanceMonthly);
        ps.ProratedBasic = Round2(sal.BasicMonthly * factor);
        ps.ProratedHra = Round2(sal.HraMonthly * factor);
        ps.ProratedSpecialAllowance = Round2(sal.SpecialAllowanceMonthly * factor);
        ps.ProratedOtherAllowance = Round2(sal.OtherAllowanceMonthly * factor);
        ps.OvertimeHourlyRate = sal.OvertimeHourlyRate;
        ps.OvertimePay = Round2(att.OvertimeHours * sal.OvertimeHourlyRate);

        ps.PfDeduction = Round2(sal.PfEmployeeMonthly * factor);
        ps.EsiDeduction = Round2(sal.EsiEmployeeMonthly * factor);
        ps.ProfessionalTax = ps.PayableDays > 0m ? sal.ProfessionalTaxMonthly : 0m;
        ps.TdsDeduction = ps.PayableDays > 0m ? sal.TdsMonthly : 0m;
        ps.UpdatedAtUtc = DateTime.UtcNow;

        RecomputeTotals(ps);
    }

    public static IEndpointRouteBuilder MapPayrollEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/payroll")
            .WithTags("Payroll & Payslips")
            .RequireAuthorization();

        // 1. Self-service: any logged-in employee sees ONLY their own Approved/PartiallyPaid/Paid payslips
        //group.MapGet("/my-payslips", async (ITenantContext tenant, SiteLedgerDbContext db, CancellationToken ct) =>
        //{
        //    if (tenant.UserId is null) return Results.Unauthorized();

        //    var rows = await db.Payslips.AsNoTracking()
        //        .Include(p => p.PayrollRun)
        //        .Include(p => p.Employee)
        //        .Include(p => p.Payments)
        //        .Where(p =>
        //            p.Employee.LinkedUserId == tenant.UserId.Value &&
        //            p.PayrollRun.Status != PayrollRunStatus.Draft &&
        //            p.PayrollRun.Status != PayrollRunStatus.PendingApproval &&
        //            p.PayrollRun.Status != PayrollRunStatus.Rejected)
        //        .OrderByDescending(p => p.PayrollRun.Year)
        //        .ThenByDescending(p => p.PayrollRun.Month)
        //        .Select(p => new
        //        {
        //            p.Id,
        //            p.PayslipNumber,
        //            runNumber = p.PayrollRun.RunNumber,
        //            year = p.PayrollRun.Year,
        //            month = p.PayrollRun.Month,
        //            runStatus = p.PayrollRun.Status.ToString(),
        //            p.EmployeeCode,
        //            p.EmployeeName,
        //            p.Designation,
        //            p.Department,
        //            p.PayableDays,
        //            p.DaysInMonth,
        //            p.OvertimeHours,
        //            p.OvertimePay,
        //            p.BonusAmount,
        //            p.GrossEarnings,
        //            p.TotalDeductions,
        //            p.NetPayable,
        //            p.PaidAmount,
        //            balanceDue = p.NetPayable - p.PaidAmount,
        //            paymentStatus = p.PaymentStatus.ToString(),
        //            payments = p.Payments.OrderBy(v => v.PaidDate).Select(v => new
        //            {
        //                v.Id,
        //                v.VoucherNumber,
        //                v.PaidDate,
        //                v.Amount,
        //                paymentMode = v.PaymentMode.ToString(),
        //                v.PaymentReference
        //            })
        //        })
        //        .ToListAsync(ct);

        //    return Results.Ok(rows);
        //});

        group.MapGet("/my-payslips", async (
            int? year,
            int? month,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            if (tenant.UserId is null) return Results.Unauthorized();

            var q = db.Payslips.AsNoTracking()
                .Include(p => p.PayrollRun)
                .Include(p => p.Employee)
                .Include(p => p.Payments)
                .Where(p =>
                    p.Employee.LinkedUserId == tenant.UserId.Value &&
                    p.PayrollRun.Status != PayrollRunStatus.Draft &&
                    p.PayrollRun.Status != PayrollRunStatus.PendingApproval &&
                    p.PayrollRun.Status != PayrollRunStatus.Rejected);

            if (year.HasValue) q = q.Where(p => p.PayrollRun.Year == year.Value);
            if (month.HasValue) q = q.Where(p => p.PayrollRun.Month == month.Value);

            var rows = await q
                .OrderByDescending(p => p.PayrollRun.Year)
                .ThenByDescending(p => p.PayrollRun.Month)
                .Select(p => new
                {
                    p.Id,
                    p.PayslipNumber,
                    runNumber = p.PayrollRun.RunNumber,
                    year = p.PayrollRun.Year,
                    month = p.PayrollRun.Month,
                    runStatus = p.PayrollRun.Status.ToString(),
                    p.EmployeeCode,
                    p.EmployeeName,
                    p.Designation,
                    p.Department,
                    p.PayableDays,
                    p.DaysInMonth,
                    p.OvertimeHours,
                    p.OvertimePay,
                    p.BonusAmount,
                    p.GrossEarnings,
                    p.TotalDeductions,
                    p.NetPayable,
                    p.PaidAmount,
                    balanceDue = p.NetPayable - p.PaidAmount,
                    paymentStatus = p.PaymentStatus.ToString(),
                    payments = p.Payments.OrderBy(v => v.PaidDate).Select(v => new
                    {
                        v.Id,
                        v.VoucherNumber,
                        v.PaidDate,
                        v.Amount,
                        paymentMode = v.PaymentMode.ToString(),
                        v.PaymentReference
                    })
                })
                .ToListAsync(ct);

            return Results.Ok(rows);
        });
        // ...keep existing Select(...) and .ToListAsync(ct) unchanged

        // 2. Owner / Admin / Finance: list all runs
        group.MapGet("/runs", async ( int? year, int? month, PayrollRunStatus? status, SiteLedgerDbContext db,CancellationToken ct) =>
        {
            var q = db.PayrollRuns.AsNoTracking().Include(r => r.Site).AsQueryable();
            if (year.HasValue) q = q.Where(r => r.Year == year.Value);
            if (month.HasValue) q = q.Where(r => r.Month == month.Value);
            if (status.HasValue) q = q.Where(r => r.Status == status.Value);

            var rows = await q.OrderByDescending(r => r.Year)
                .ThenByDescending(r => r.Month)
                .ThenByDescending(r => r.CreatedAtUtc)
                .Select(r => new
                {
                    r.Id,
                    r.RunNumber,
                    r.Year,
                    r.Month,
                    r.DaysInMonth,
                    r.SiteId,
                    siteCode = r.Site != null ? r.Site.SiteCode : null,
                    status = r.Status.ToString(),
                    r.EmployeeCount,
                    r.TotalGross,
                    r.TotalOvertimePay,
                    r.TotalDeductions,
                    r.TotalNetPayable,
                    r.TotalPaid,
                    balanceDue = r.TotalNetPayable - r.TotalPaid,
                    r.Notes,
                    r.RejectionReason
                })
                .ToListAsync(ct);

            return Results.Ok(rows);
        }).RequireAuthorization(p => p.RequireRole(FullAccessRoles));

        // 3. Owner / Admin / Finance: get single run + payslips
        group.MapGet("/runs/{runId:guid}", async (Guid runId, SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var run = await db.PayrollRuns.AsNoTracking()
                .Include(r => r.Site)
                .Include(r => r.Payslips).ThenInclude(p => p.Payments)
                .FirstOrDefaultAsync(r => r.Id == runId, ct);
            if (run is null) return Results.NotFound();

            return Results.Ok(new
            {
                run.Id,
                run.RunNumber,
                run.Year,
                run.Month,
                run.DaysInMonth,
                siteCode = run.Site?.SiteCode,
                status = run.Status.ToString(),
                run.EmployeeCount,
                run.TotalGross,
                run.TotalOvertimePay,
                run.TotalDeductions,
                run.TotalNetPayable,
                run.TotalPaid,
                balanceDue = Round2(run.TotalNetPayable - run.TotalPaid),
                run.SubmittedByUserId,
                run.RejectionReason,
                payslips = run.Payslips.OrderBy(p => p.EmployeeCode).Select(p => new
                {
                    p.Id,
                    p.PayslipNumber,
                    p.EmployeeId,
                    p.EmployeeCode,
                    p.EmployeeName,
                    p.Designation,
                    p.Department,
                    p.Phone,
                    p.DaysInMonth,
                    p.PresentDays,
                    p.AbsentDays,
                    p.HalfDays,
                    p.PaidLeaveDays,
                    p.LopDays,
                    p.PayableDays,
                    p.OvertimeHours,
                    p.ProratedBasic,
                    p.ProratedHra,
                    p.ProratedSpecialAllowance,
                    p.ProratedOtherAllowance,
                    p.OvertimePay,
                    p.BonusAmount,
                    p.BonusRemarks,
                    p.GrossEarnings,
                    p.PfDeduction,
                    p.EsiDeduction,
                    p.ProfessionalTax,
                    p.TdsDeduction,
                    p.OtherDeductions,
                    p.DeductionRemarks,
                    p.TotalDeductions,
                    p.NetPayable,
                    p.PaidAmount,
                    balanceDue = Round2(p.NetPayable - p.PaidAmount),
                    paymentStatus = p.PaymentStatus.ToString(),
                    payments = p.Payments.OrderBy(v => v.PaidDate).Select(v => new
                    {
                        v.Id,
                        v.VoucherNumber,
                        v.PaidDate,
                        v.Amount,
                        paymentMode = v.PaymentMode.ToString(),
                        v.PaymentReference
                    })
                })
            });
        }).RequireAuthorization(p => p.RequireRole(FullAccessRoles));

        // 4. Generate Draft Payroll Run (fixes 405)
        group.MapPost("/runs", async (
            GeneratePayrollRunRequest req,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            if (tenant.CompanyId is null || tenant.UserId is null) return Results.Unauthorized();
            if (req.Year is < 2000 or > 2100) return Results.BadRequest(new { error = "Year must be between 2000 and 2100." });
            if (req.Month is < 1 or > 12) return Results.BadRequest(new { error = "Month must be between 1 and 12." });

            if (req.SiteId.HasValue && !await db.Sites.AsNoTracking().AnyAsync(s => s.Id == req.SiteId.Value, ct))
                return Results.BadRequest(new { error = "Site not found." });

            var existingRun = await db.PayrollRuns.AsNoTracking()
                .AnyAsync(r => r.Year == req.Year && r.Month == req.Month && r.SiteId == req.SiteId, ct);
            if (existingRun)
                return Results.Conflict(new { error = $"A payroll run already exists for {req.Year}-{req.Month:D2}." });

            var daysInMonth = DateTime.DaysInMonth(req.Year, req.Month);
            var start = new DateOnly(req.Year, req.Month, 1);
            var end = new DateOnly(req.Year, req.Month, daysInMonth);

            var empQuery = db.Employees.AsNoTracking()
                .Include(e => e.AssignedSite)
                .Where(e => e.DateOfJoining <= end && (!e.DateOfExit.HasValue || e.DateOfExit.Value >= start));

            if (req.SiteId.HasValue)
                empQuery = empQuery.Where(e => e.AssignedSiteId == req.SiteId.Value);

            var employees = await empQuery.OrderBy(e => e.EmployeeCode).ToListAsync(ct);
            if (employees.Count == 0)
                return Results.BadRequest(new { error = "No active employees found for the selected month and site filter." });

            var empIds = employees.Select(e => e.Id).ToList();

            var alreadyPaidIds = (await db.Payslips.AsNoTracking()
                .Where(p =>
                    empIds.Contains(p.EmployeeId) &&
                    p.PayrollRun.Year == req.Year &&
                    p.PayrollRun.Month == req.Month)
                .Select(p => p.EmployeeId)
                .ToListAsync(ct)).ToHashSet();

            var salByEmp = (await db.EmployeeSalaryStructures.AsNoTracking()
                .Where(s => empIds.Contains(s.EmployeeId) && s.IsActive && s.EffectiveFrom <= end)
                .OrderByDescending(s => s.EffectiveFrom)
                .ThenByDescending(s => s.CreatedAtUtc)
                .ToListAsync(ct))
                .GroupBy(s => s.EmployeeId)
                .ToDictionary(g => g.Key, g => g.First());

            var attByEmp = (await db.EmployeeAttendances.AsNoTracking()
                .Where(a => empIds.Contains(a.EmployeeId) && a.AttendanceDate >= start && a.AttendanceDate <= end)
                .ToListAsync(ct))
                .GroupBy(a => a.EmployeeId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var lopByEmp = (await db.EmployeeLeaveRequests.AsNoTracking()
                .Where(l =>
                    empIds.Contains(l.EmployeeId) &&
                    l.Status == LeaveRequestStatus.Approved &&
                    l.LeaveType == LeaveType.LossOfPay &&
                    l.FromDate <= end &&
                    l.ToDate >= start)
                .ToListAsync(ct))
                .GroupBy(l => l.EmployeeId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var runStem = $"PRUN-{req.Year}-{req.Month:D2}";
            var runNumber = await db.PayrollRuns.AsNoTracking().AnyAsync(r => r.RunNumber == runStem, ct)
                ? $"{runStem}-{await GetNextSequenceAsync(db.PayrollRuns.AsNoTracking().Select(r => r.RunNumber), $"{runStem}-", ct):D2}"
                : runStem;

            var psStem = $"PS-{req.Year}{req.Month:D2}-";
            var nextPsSeq = await GetNextSequenceAsync(db.Payslips.AsNoTracking().Select(p => p.PayslipNumber), psStem, ct);

            var run = new PayrollRun
            {
                CompanyId = tenant.CompanyId.Value,
                RunNumber = runNumber,
                Year = req.Year,
                Month = req.Month,
                PeriodStart = start,
                PeriodEnd = end,
                DaysInMonth = daysInMonth,
                SiteId = req.SiteId,
                TreatUnmarkedAsPayable = req.TreatUnmarkedAsPayable,
                Status = PayrollRunStatus.Draft,
                Notes = Clean(req.Notes),
                CreatedByUserId = tenant.UserId.Value
            };

            var payslips = new List<Payslip>();
            var skipped = new List<object>();

            foreach (var emp in employees)
            {
                if (alreadyPaidIds.Contains(emp.Id))
                {
                    skipped.Add(new { emp.EmployeeCode, emp.FullName, reason = "Already included in another run for this month" });
                    continue;
                }
                if (!salByEmp.TryGetValue(emp.Id, out var sal))
                {
                    skipped.Add(new { emp.EmployeeCode, emp.FullName, reason = "No active salary structure effective for this month" });
                    continue;
                }

                attByEmp.TryGetValue(emp.Id, out var empAtt);
                lopByEmp.TryGetValue(emp.Id, out var empLop);
                var calc = CalculateAttendance(emp, start, end, req.TreatUnmarkedAsPayable, empAtt ?? [], empLop ?? []);

                var ps = new Payslip
                {
                    CompanyId = tenant.CompanyId.Value,
                    PayrollRunId = run.Id,
                    EmployeeId = emp.Id,
                    PayslipNumber = $"{psStem}{nextPsSeq++:D3}",
                    EmployeeCode = emp.EmployeeCode,
                    EmployeeName = emp.FullName,
                    Designation = emp.Designation,
                    Department = emp.Department
                };
                ApplyCalculationToPayslip(ps, emp, sal, calc, daysInMonth);
                payslips.Add(ps);
            }

            if (payslips.Count == 0)
            {
                return Results.BadRequest(new
                {
                    error = "No eligible employees with active salary structures could be added to this payroll run.",
                    skipped
                });
            }

            RecomputeRunTotals(run, payslips);
            db.PayrollRuns.Add(run);
            db.Payslips.AddRange(payslips);

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (IsDuplicateKey(ex))
            {
                return Results.Conflict(new { error = "A payroll run or payslip already exists for this period." });
            }

            return Results.Created($"/api/payroll/runs/{run.Id}", new
            {
                run.Id,
                run.RunNumber,
                run.EmployeeCount,
                run.TotalNetPayable,
                skipped
            });
        }).RequireAuthorization(p => p.RequireRole(PrepareRoles));

        // 5. Recalculate Draft / Rejected Run
        group.MapPost("/runs/{runId:guid}/recalculate", async (
            Guid runId,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            if (tenant.CompanyId is null) return Results.Unauthorized();

            var run = await db.PayrollRuns
                .Include(r => r.Payslips)
                .FirstOrDefaultAsync(r => r.Id == runId, ct);
            if (run is null) return Results.NotFound();

            if (run.Status is not (PayrollRunStatus.Draft or PayrollRunStatus.Rejected))
                return Results.Conflict(new { error = $"Only Draft or Rejected runs can be recalculated (current: {run.Status})." });

            var empQuery = db.Employees.AsNoTracking()
                .Include(e => e.AssignedSite)
                .Where(e => e.DateOfJoining <= run.PeriodEnd && (!e.DateOfExit.HasValue || e.DateOfExit.Value >= run.PeriodStart));
            if (run.SiteId.HasValue)
                empQuery = empQuery.Where(e => e.AssignedSiteId == run.SiteId.Value);

            var employees = await empQuery.OrderBy(e => e.EmployeeCode).ToListAsync(ct);
            var empIds = employees.Select(e => e.Id).ToList();

            var otherRunEmpIds = (await db.Payslips.AsNoTracking()
                .Where(p =>
                    p.PayrollRunId != run.Id &&
                    empIds.Contains(p.EmployeeId) &&
                    p.PayrollRun.Year == run.Year &&
                    p.PayrollRun.Month == run.Month)
                .Select(p => p.EmployeeId)
                .ToListAsync(ct)).ToHashSet();

            var salByEmp = (await db.EmployeeSalaryStructures.AsNoTracking()
                .Where(s => empIds.Contains(s.EmployeeId) && s.IsActive && s.EffectiveFrom <= run.PeriodEnd)
                .OrderByDescending(s => s.EffectiveFrom)
                .ThenByDescending(s => s.CreatedAtUtc)
                .ToListAsync(ct))
                .GroupBy(s => s.EmployeeId)
                .ToDictionary(g => g.Key, g => g.First());

            var attByEmp = (await db.EmployeeAttendances.AsNoTracking()
                .Where(a => empIds.Contains(a.EmployeeId) && a.AttendanceDate >= run.PeriodStart && a.AttendanceDate <= run.PeriodEnd)
                .ToListAsync(ct))
                .GroupBy(a => a.EmployeeId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var lopByEmp = (await db.EmployeeLeaveRequests.AsNoTracking()
                .Where(l =>
                    empIds.Contains(l.EmployeeId) &&
                    l.Status == LeaveRequestStatus.Approved &&
                    l.LeaveType == LeaveType.LossOfPay &&
                    l.FromDate <= run.PeriodEnd &&
                    l.ToDate >= run.PeriodStart)
                .ToListAsync(ct))
                .GroupBy(l => l.EmployeeId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var existingByEmp = run.Payslips.ToDictionary(p => p.EmployeeId);
            var psStem = $"PS-{run.Year}{run.Month:D2}-";
            var nextPsSeq = await GetNextSequenceAsync(db.Payslips.AsNoTracking().Select(p => p.PayslipNumber), psStem, ct);

            var allPayslips = run.Payslips.ToList();
            foreach (var emp in employees)
            {
                if (otherRunEmpIds.Contains(emp.Id)) continue;
                if (!salByEmp.TryGetValue(emp.Id, out var sal)) continue;

                attByEmp.TryGetValue(emp.Id, out var empAtt);
                lopByEmp.TryGetValue(emp.Id, out var empLop);
                var calc = CalculateAttendance(emp, run.PeriodStart, run.PeriodEnd, run.TreatUnmarkedAsPayable, empAtt ?? [], empLop ?? []);

                if (existingByEmp.TryGetValue(emp.Id, out var existing))
                {
                    ApplyCalculationToPayslip(existing, emp, sal, calc, run.DaysInMonth);
                }
                else
                {
                    var ps = new Payslip
                    {
                        CompanyId = tenant.CompanyId.Value,
                        PayrollRunId = run.Id,
                        EmployeeId = emp.Id,
                        PayslipNumber = $"{psStem}{nextPsSeq++:D3}",
                        EmployeeCode = emp.EmployeeCode,
                        EmployeeName = emp.FullName,
                        Designation = emp.Designation,
                        Department = emp.Department
                    };
                    ApplyCalculationToPayslip(ps, emp, sal, calc, run.DaysInMonth);
                    db.Payslips.Add(ps);
                    allPayslips.Add(ps);
                }
            }

            RecomputeRunTotals(run, allPayslips);
            await db.SaveChangesAsync(ct);

            return Results.Ok(new { run.Id, run.RunNumber, run.EmployeeCount, run.TotalNetPayable });
        }).RequireAuthorization(p => p.RequireRole(PrepareRoles));

        // 6. Adjust Individual Payslip (Draft / Rejected)
        group.MapPut("/payslips/{payslipId:guid}", async (
            Guid payslipId,
            AdjustPayslipRequest req,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            if (req.BonusAmount < 0 || req.PfDeduction < 0 || req.EsiDeduction < 0 ||
                req.ProfessionalTax < 0 || req.TdsDeduction < 0 || req.OtherDeductions < 0)
                return Results.BadRequest(new { error = "Amounts cannot be negative." });

            var ps = await db.Payslips
                .Include(p => p.PayrollRun).ThenInclude(r => r.Payslips)
                .FirstOrDefaultAsync(p => p.Id == payslipId, ct);
            if (ps is null) return Results.NotFound();

            if (ps.PayrollRun.Status is not (PayrollRunStatus.Draft or PayrollRunStatus.Rejected))
                return Results.Conflict(new { error = $"Cannot edit payslips while run status is {ps.PayrollRun.Status}." });

            if (req.PayableDays.HasValue && req.PayableDays.Value != ps.PayableDays)
            {
                var sal = ps.SalaryStructureId.HasValue
                    ? await db.EmployeeSalaryStructures.AsNoTracking().FirstOrDefaultAsync(s => s.Id == ps.SalaryStructureId.Value, ct)
                    : null;
                if (sal is not null)
                {
                    ps.PayableDays = Math.Clamp(req.PayableDays.Value, 0m, ps.DaysInMonth);
                    var factor = ps.DaysInMonth > 0 ? Math.Min(1m, ps.PayableDays / ps.DaysInMonth) : 0m;
                    ps.ProratedBasic = Round2(sal.BasicMonthly * factor);
                    ps.ProratedHra = Round2(sal.HraMonthly * factor);
                    ps.ProratedSpecialAllowance = Round2(sal.SpecialAllowanceMonthly * factor);
                    ps.ProratedOtherAllowance = Round2(sal.OtherAllowanceMonthly * factor);
                }
            }

            ps.BonusAmount = Round2(req.BonusAmount);
            ps.BonusRemarks = Clean(req.BonusRemarks);
            ps.PfDeduction = Round2(req.PfDeduction);
            ps.EsiDeduction = Round2(req.EsiDeduction);
            ps.ProfessionalTax = Round2(req.ProfessionalTax);
            ps.TdsDeduction = Round2(req.TdsDeduction);
            ps.OtherDeductions = Round2(req.OtherDeductions);
            ps.DeductionRemarks = Clean(req.DeductionRemarks);
            ps.UpdatedAtUtc = DateTime.UtcNow;

            var grossCheck = Round2(
                ps.ProratedBasic + ps.ProratedHra + ps.ProratedSpecialAllowance +
                ps.ProratedOtherAllowance + ps.OvertimePay + ps.BonusAmount);
            var dedCheck = Round2(
                ps.PfDeduction + ps.EsiDeduction + ps.ProfessionalTax + ps.TdsDeduction + ps.OtherDeductions);
            if (dedCheck > grossCheck)
                return Results.BadRequest(new { error = "Total deductions cannot exceed gross earnings." });

            RecomputeTotals(ps);
            RecomputeRunTotals(ps.PayrollRun, ps.PayrollRun.Payslips.ToList());
            await db.SaveChangesAsync(ct);

            return Results.Ok(new { ps.Id, ps.PayslipNumber, ps.GrossEarnings, ps.TotalDeductions, ps.NetPayable });
        }).RequireAuthorization(p => p.RequireRole(PrepareRoles));

        // 7. Submit for approval
        group.MapPost("/runs/{runId:guid}/submit", async (Guid runId, ITenantContext tenant, SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var run = await db.PayrollRuns.FirstOrDefaultAsync(r => r.Id == runId, ct);
            if (run is null) return Results.NotFound();
            if (run.Status is not (PayrollRunStatus.Draft or PayrollRunStatus.Rejected))
                return Results.Conflict(new { error = $"Cannot submit from {run.Status}." });

            run.Status = PayrollRunStatus.PendingApproval;
            run.SubmittedByUserId = tenant.UserId;
            run.SubmittedAtUtc = DateTime.UtcNow;
            run.RejectionReason = null;
            run.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { run.Id, status = run.Status.ToString() });
        }).RequireAuthorization(p => p.RequireRole(PrepareRoles));

        // 8. Maker-Checker Approve
        group.MapPost("/runs/{runId:guid}/approve", async (Guid runId, ITenantContext tenant, SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var run = await db.PayrollRuns.FirstOrDefaultAsync(r => r.Id == runId, ct);
            if (run is null) return Results.NotFound();
            if (run.Status != PayrollRunStatus.PendingApproval)
                return Results.Conflict(new { error = $"Only PendingApproval runs can be approved (current: {run.Status})." });

            if (run.SubmittedByUserId == tenant.UserId && tenant.Role is not (UserRole.Owner or UserRole.SuperAdmin))
                return Results.Conflict(new { error = "Maker-Checker violation: you cannot approve a payroll run you submitted." });

            run.Status = PayrollRunStatus.Approved;
            run.ApprovedByUserId = tenant.UserId;
            run.ApprovedAtUtc = DateTime.UtcNow;
            run.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { run.Id, status = run.Status.ToString() });
        }).RequireAuthorization(p => p.RequireRole(ApproveRoles));

        // 9. Reject
        group.MapPost("/runs/{runId:guid}/reject", async (Guid runId, RejectPayrollRunRequest req, SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var run = await db.PayrollRuns.FirstOrDefaultAsync(r => r.Id == runId, ct);
            if (run is null) return Results.NotFound();
            if (run.Status != PayrollRunStatus.PendingApproval)
                return Results.Conflict(new { error = $"Only PendingApproval runs can be rejected (current: {run.Status})." });

            run.Status = PayrollRunStatus.Rejected;
            run.RejectionReason = Clean(req.Reason) ?? "Rejected during review";
            run.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { run.Id, status = run.Status.ToString(), run.RejectionReason });
        }).RequireAuthorization(p => p.RequireRole(ApproveRoles));

        // 10. Single payslip disbursement
        group.MapPost("/payslips/{payslipId:guid}/payments", async (
            Guid payslipId,
            RecordPayrollPaymentRequest req,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            if (tenant.CompanyId is null || tenant.UserId is null) return Results.Unauthorized();
            if (req.Amount <= 0) return Results.BadRequest(new { error = "Amount must be greater than zero." });
            if (!TryParsePaymentMode(req.PaymentMode, out var paymentMode))
                return Results.BadRequest(new { error = $"Invalid paymentMode '{req.PaymentMode}'. Valid: {string.Join(", ", Enum.GetNames<PaymentMode>())}" });

            if (!string.IsNullOrWhiteSpace(req.IdempotencyKey))
            {
                var dup = await db.PayrollPayments.AsNoTracking()
                    .FirstOrDefaultAsync(v => v.IdempotencyKey == req.IdempotencyKey.Trim(), ct);
                if (dup is not null)
                    return Results.Ok(new { dup.Id, dup.VoucherNumber, dup.Amount, idempotent = true });
            }

            var ps = await db.Payslips
                .Include(p => p.PayrollRun).ThenInclude(r => r.Payslips)
                .FirstOrDefaultAsync(p => p.Id == payslipId, ct);
            if (ps is null) return Results.NotFound();

            if (ps.PayrollRun.Status is not (PayrollRunStatus.Approved or PayrollRunStatus.PartiallyPaid))
                return Results.Conflict(new { error = $"Payroll run must be Approved before paying (current: {ps.PayrollRun.Status})." });

            var remaining = Round2(ps.NetPayable - ps.PaidAmount);
            if (req.Amount > remaining + 0.01m)
                return Results.BadRequest(new { error = $"Payment exceeds remaining balance ({remaining:N2})." });

            var stem = $"SAL-{ps.PayrollRun.Year}{ps.PayrollRun.Month:D2}-";
            var nextSeq = await GetNextSequenceAsync(db.PayrollPayments.AsNoTracking().Select(v => v.VoucherNumber), stem, ct);
            var voucher = string.IsNullOrWhiteSpace(req.VoucherNumber) ? $"{stem}{nextSeq:D3}" : req.VoucherNumber.Trim().ToUpperInvariant();

            var payment = new PayrollPayment
            {
                CompanyId = tenant.CompanyId.Value,
                PayrollRunId = ps.PayrollRunId,
                PayslipId = ps.Id,
                VoucherNumber = voucher,
                PaidDate = req.PaidDate,
                Amount = Round2(req.Amount),
                PaymentMode = paymentMode,
                PaymentReference = Clean(req.PaymentReference),
                Notes = Clean(req.Notes),
                IdempotencyKey = Clean(req.IdempotencyKey),
                RecordedByUserId = tenant.UserId.Value
            };

            ps.PaidAmount = Round2(ps.PaidAmount + payment.Amount);
            ps.UpdatedAtUtc = DateTime.UtcNow;
            SyncPaymentStatuses(ps.PayrollRun);

            db.PayrollPayments.Add(payment);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/payroll/payments/{payment.Id}", new
            {
                payment.Id,
                payment.VoucherNumber,
                payment.Amount,
                paidAmount = ps.PaidAmount,
                balanceDue = Round2(ps.NetPayable - ps.PaidAmount),
                runStatus = ps.PayrollRun.Status.ToString()
            });
        }).RequireAuthorization(p => p.RequireRole(DisburseRoles));

        // 11. Pay all remaining balances in an approved run
        group.MapPost("/runs/{runId:guid}/pay-all", async (
            Guid runId,
            BulkPayPayrollRunRequest req,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            if (tenant.CompanyId is null || tenant.UserId is null) return Results.Unauthorized();
            if (!TryParsePaymentMode(req.PaymentMode, out var paymentMode))
                return Results.BadRequest(new { error = $"Invalid paymentMode '{req.PaymentMode}'. Valid: {string.Join(", ", Enum.GetNames<PaymentMode>())}" });

            var run = await db.PayrollRuns.Include(r => r.Payslips)
                .FirstOrDefaultAsync(r => r.Id == runId, ct);
            if (run is null) return Results.NotFound();
            if (run.Status is not (PayrollRunStatus.Approved or PayrollRunStatus.PartiallyPaid))
                return Results.Conflict(new { error = $"Run must be Approved (current: {run.Status})." });

            var stem = $"SAL-{run.Year}{run.Month:D2}-";
            var seq = await GetNextSequenceAsync(db.PayrollPayments.AsNoTracking().Select(v => v.VoucherNumber), stem, ct);
            var paidCount = 0;

            foreach (var ps in run.Payslips.OrderBy(p => p.EmployeeCode))
            {
                var due = Round2(ps.NetPayable - ps.PaidAmount);
                if (due <= 0m) continue;

                db.PayrollPayments.Add(new PayrollPayment
                {
                    CompanyId = tenant.CompanyId.Value,
                    PayrollRunId = run.Id,
                    PayslipId = ps.Id,
                    VoucherNumber = $"{stem}{seq++:D3}",
                    PaidDate = req.PaidDate,
                    Amount = due,
                    PaymentMode = paymentMode,
                    PaymentReference = string.IsNullOrWhiteSpace(req.ReferencePrefix) ? null : $"{req.ReferencePrefix.Trim()}-{ps.EmployeeCode}",
                    Notes = Clean(req.Notes) ?? "Bulk payroll disbursement",
                    RecordedByUserId = tenant.UserId.Value
                });
                ps.PaidAmount = ps.NetPayable;
                ps.UpdatedAtUtc = DateTime.UtcNow;
                paidCount++;
            }

            SyncPaymentStatuses(run);
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { run.Id, paidCount, status = run.Status.ToString(), run.TotalPaid });
        }).RequireAuthorization(p => p.RequireRole(DisburseRoles));

        return app;
    }
}