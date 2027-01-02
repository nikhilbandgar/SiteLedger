using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Dashboard;

public static class DashboardEndpoints
{
    private static decimal Round2(decimal v) =>
        Math.Round(v, 2, MidpointRounding.AwayFromZero);

    private static bool IsCompanyWideRole(UserRole? role) =>
        role is UserRole.Owner or UserRole.SuperAdmin or UserRole.Accountant or UserRole.HrAdmin or UserRole.PurchaseManager;

    private static bool CanViewFinance(UserRole? role) =>
        role is UserRole.Owner or UserRole.SuperAdmin or UserRole.Accountant or UserRole.ProjectManager;

    private static bool CanViewPayroll(UserRole? role) =>
        role is UserRole.Owner or UserRole.SuperAdmin or UserRole.Accountant or UserRole.HrAdmin;

    private static bool InSet(string value, params string[] targets) =>
        targets.Any(t => string.Equals(value, t, StringComparison.OrdinalIgnoreCase));

    public static IEndpointRouteBuilder MapDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/dashboard")
            .WithTags("Executive Dashboard")
            .RequireAuthorization();

        group.MapGet("/summary", async (
            Guid? siteId,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            if (tenant.CompanyId is null || tenant.UserId is null)
                return Results.Unauthorized();

            var companyWide = IsCompanyWideRole(tenant.Role);
            var showFinance = CanViewFinance(tenant.Role);
            var showPayroll = CanViewPayroll(tenant.Role);

            // Resolve allowed site scope
            List<Guid>? scopedSiteIds = null;
            if (!companyWide)
            {
                var assignedIds = await db.UserSiteAssignments.AsNoTracking()
                    .Where(a => a.UserId == tenant.UserId.Value && !a.IsDeleted)
                    .Select(a => a.SiteId)
                    .Distinct()
                    .ToListAsync(ct);

                if (siteId.HasValue)
                {
                    if (!assignedIds.Contains(siteId.Value))
                        return Results.Forbid();
                    scopedSiteIds = [siteId.Value];
                }
                else
                {
                    scopedSiteIds = assignedIds;
                }
            }
            else if (siteId.HasValue)
            {
                scopedSiteIds = [siteId.Value];
            }

            // IST "today" (UTC+5:30) without container tzdata dependency
            var today = DateOnly.FromDateTime(DateTime.UtcNow.AddMinutes(330));
            var sixMonthsStart = new DateOnly(today.Year, today.Month, 1).AddMonths(-5);

            // 1. Sites & Projects
            var sitesQ = db.Sites.AsNoTracking().Where(s => !s.IsDeleted);
            if (scopedSiteIds is not null)
                sitesQ = sitesQ.Where(s => scopedSiteIds.Contains(s.Id));

            var sites = await sitesQ
                .OrderBy(s => s.SiteCode)
                .Select(s => new
                {
                    s.Id,
                    s.SiteCode,
                    s.Name,
                    s.ClientName,
                    s.Location,
                    Status = s.Status.ToString(),
                    s.ApprovedBudget,
                    s.ProjectId
                })
                .ToListAsync(ct);

            var visibleSiteIds = sites.Select(s => s.Id).ToList();
            var totalBudget = Round2(sites.Sum(s => s.ApprovedBudget));
            var activeSitesCount = sites.Count(s => InSet(s.Status, "Active", "InProgress"));

            var projectIdsFromSites = sites
                .Where(s => s.ProjectId.HasValue)
                .Select(s => s.ProjectId!.Value)
                .Distinct()
                .ToList();

            var projectsQ = db.Projects.AsNoTracking().Where(p => !p.IsDeleted);
            if (scopedSiteIds is not null)
                projectsQ = projectsQ.Where(p => projectIdsFromSites.Contains(p.Id));

            var projectStats = await projectsQ
                .Select(p => new { Status = p.Status.ToString(), p.CompletionPercent })
                .ToListAsync(ct);

            var overdueMilestones = await db.ProjectMilestones.AsNoTracking()
                .Where(m => !m.IsDeleted && !m.IsCompleted && m.DueDate.HasValue && m.DueDate.Value < today)
                .Where(m => scopedSiteIds == null || projectIdsFromSites.Contains(m.ProjectId))
                .CountAsync(ct);

            // 2. Finance & Procurement Aggregates
            var raRows = await db.RaBills.AsNoTracking()
                .Where(b => !b.IsDeleted && visibleSiteIds.Contains(b.SiteId))
                .Select(b => new
                {
                    b.SiteId,
                    Status = b.Status.ToString(),
                    b.GrossWorkAmount,
                    b.RetentionAmount,
                    b.TdsAmount,
                    b.NetPayableAmount,
                    b.PaidAmount
                })
                .ToListAsync(ct);

            var expenseRows = await db.SiteExpenses.AsNoTracking()
                .Where(e => !e.IsDeleted && visibleSiteIds.Contains(e.SiteId))
                .Select(e => new
                {
                    e.SiteId,
                    Status = e.Status.ToString(),
                    e.Amount,
                    e.ExpenseDate
                })
                .ToListAsync(ct);

            var clientInvRows = await db.ClientInvoices.AsNoTracking()
                .Where(i => visibleSiteIds.Contains(i.SiteId))
                .Select(i => new
                {
                    i.SiteId,
                    Status = i.Status.ToString(),
                    i.TotalAmount,
                    i.ReceivedAmount,
                    i.DueDate
                })
                .ToListAsync(ct);

            var vendorInvRows = await db.VendorInvoices.AsNoTracking()
                .Where(v => !v.IsDeleted && visibleSiteIds.Contains(v.SiteId))
                .Select(v => new
                {
                    v.SiteId,
                    Status = v.Status.ToString(),
                    v.NetPayableAmount,
                    v.PaidAmount,
                    v.DueDate
                })
                .ToListAsync(ct);

            var poStatusRows = await db.PurchaseOrders.AsNoTracking()
                .Where(p => !p.IsDeleted && visibleSiteIds.Contains(p.SiteId))
                .GroupBy(p => p.Status)
                .Select(g => new { Status = g.Key, Count = g.Count(), Total = g.Sum(x => x.TotalAmount) })
                .ToListAsync(ct);

            var prStatusRows = await db.MaterialRequisitions.AsNoTracking()
                .Where(r => !r.IsDeleted && visibleSiteIds.Contains(r.SiteId))
                .GroupBy(r => r.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToListAsync(ct);

            // Pending Approval Counts
            var pendingRaBills = raRows.Count(b => InSet(b.Status, "Submitted", "Verified", "PendingApproval"));
            var pendingExpenses = expenseRows.Count(e => InSet(e.Status, "PendingApproval", "Submitted"));
            var pendingPos = poStatusRows.Where(x => InSet(x.Status.ToString(), "PendingApproval", "Submitted")).Sum(x => x.Count);
            var pendingPrs = prStatusRows.Where(x => InSet(x.Status.ToString(), "PendingApproval", "Submitted")).Sum(x => x.Count);
            var openPoValue = Round2(poStatusRows
                .Where(x => InSet(x.Status.ToString(), "Approved", "Issued", "PartiallyReceived"))
                .Sum(x => x.Total));

            // Accrued Cost & Payables/Receivables
            var validRaBills = raRows.Where(b => InSet(b.Status, "Approved", "PartiallyPaid", "Paid")).ToList();
            var validExpenses = expenseRows.Where(e => InSet(e.Status, "Approved", "Paid")).ToList();

            var accruedCost = Round2(validRaBills.Sum(b => b.GrossWorkAmount) + validExpenses.Sum(e => e.Amount));
            var contractorPayableDue = Round2(validRaBills.Sum(b => Math.Max(0m, b.NetPayableAmount - b.PaidAmount)));
            var retentionHeld = Round2(validRaBills.Sum(b => b.RetentionAmount));
            var tdsWithheld = Round2(validRaBills.Sum(b => b.TdsAmount));

            var activeClientInvs = clientInvRows.Where(i => !InSet(i.Status, "Cancelled", "Draft")).ToList();
            var clientReceivableDue = Round2(activeClientInvs.Sum(i => Math.Max(0m, i.TotalAmount - i.ReceivedAmount)));
            var overdueClientReceivables = activeClientInvs.Count(i =>
                i.DueDate.HasValue && i.DueDate.Value < today && (i.TotalAmount - i.ReceivedAmount) > 0.01m);

            var activeVendorInvs = vendorInvRows.Where(v => !InSet(v.Status, "Cancelled", "Rejected", "Draft")).ToList();
            var vendorPayableDue = Round2(activeVendorInvs.Sum(v => Math.Max(0m, v.NetPayableAmount - v.PaidAmount)));
            var overdueVendorInvoices = activeVendorInvs.Count(v =>
                v.DueDate.HasValue && v.DueDate.Value < today && (v.NetPayableAmount - v.PaidAmount) > 0.01m);

            // 3. Inventory & Stock Alerts (explicit join so no navigation assumption is needed)
            var stockRows = await (
                from b in db.SiteStockBalances.AsNoTracking()
                join m in db.Materials.AsNoTracking() on b.MaterialId equals m.Id
                where visibleSiteIds.Contains(b.SiteId) && m.IsActive && !m.IsDeleted
                select new
                {
                    b.SiteId,
                    b.QuantityOnHand,
                    b.AverageUnitCost,
                    EffectiveReorder = b.ReorderLevelOverride ?? m.ReorderLevel
                }).ToListAsync(ct);

            var totalStockValue = Round2(stockRows.Sum(s => s.QuantityOnHand * s.AverageUnitCost));
            var lowStockItems = stockRows.Count(s => s.EffectiveReorder > 0m && s.QuantityOnHand <= s.EffectiveReorder);
            var outOfStockItems = stockRows.Count(s => s.QuantityOnHand <= 0m);

            // 4. Field Operations (Snags & Today's DPRs)
            var snagRows = await db.SnagItems.AsNoTracking()
                .Where(s => !s.IsDeleted && visibleSiteIds.Contains(s.SiteId))
                .Select(s => new { s.SiteId, Status = s.Status.ToString(), s.TargetDate })
                .ToListAsync(ct);

            var openSnags = snagRows.Where(s => !InSet(s.Status, "Closed", "Resolved", "Verified")).ToList();
            var overdueSnags = openSnags.Count(s => s.TargetDate.HasValue && s.TargetDate.Value < today);

            var dprsToday = await db.DailyProgressReports.AsNoTracking()
                .Where(d => !d.IsDeleted && visibleSiteIds.Contains(d.SiteId) && d.ReportDate == today)
                .CountAsync(ct);

            // 5. Workforce, Today's Attendance & Leave Approvals
            var empQ = db.Employees.AsNoTracking().Where(e => !e.IsDeleted && e.Status == EmployeeStatus.Active);
            if (scopedSiteIds is not null)
                empQ = empQ.Where(e => e.AssignedSiteId.HasValue && visibleSiteIds.Contains(e.AssignedSiteId.Value));

            var employees = await empQ
                .Select(e => new { e.Id, e.AssignedSiteId })
                .ToListAsync(ct);

            var visibleEmpIds = employees.Select(e => e.Id).ToList();

            var todayAtt = await db.EmployeeAttendances.AsNoTracking()
                .Where(a => visibleEmpIds.Contains(a.EmployeeId) && a.AttendanceDate == today)
                .Select(a => a.Status)
                .ToListAsync(ct);

            var presentToday = todayAtt.Count(s => s is AttendanceStatus.Present or AttendanceStatus.HalfDay);
            var absentToday = todayAtt.Count(s => s == AttendanceStatus.Absent);
            var onLeaveToday = todayAtt.Count(s => s == AttendanceStatus.Leave);

            var pendingLeaves = await db.EmployeeLeaveRequests.AsNoTracking()
                .Where(l => visibleEmpIds.Contains(l.EmployeeId) && l.Status == LeaveRequestStatus.Pending)
                .CountAsync(ct);

            // 6. Payroll Runs Summary (Finance / HR / Owner only)
            var pendingPayrollRuns = 0;
            object? latestPayroll = null;
            List<Guid> visiblePayrollRunIds = [];

            if (showPayroll)
            {
                var payrollQ = db.PayrollRuns.AsNoTracking().AsQueryable();
                if (scopedSiteIds is not null)
                    payrollQ = payrollQ.Where(r => r.SiteId == null || visibleSiteIds.Contains(r.SiteId.Value));

                pendingPayrollRuns = await payrollQ.CountAsync(r => r.Status == PayrollRunStatus.PendingApproval, ct);
                visiblePayrollRunIds = await payrollQ.Select(r => r.Id).ToListAsync(ct);

                latestPayroll = await payrollQ
                    .OrderByDescending(r => r.Year)
                    .ThenByDescending(r => r.Month)
                    .ThenByDescending(r => r.CreatedAtUtc)
                    .Select(r => new
                    {
                        r.Id,
                        r.RunNumber,
                        r.Year,
                        r.Month,
                        status = r.Status.ToString(),
                        r.EmployeeCount,
                        r.TotalGross,
                        r.TotalNetPayable,
                        r.TotalPaid,
                        balanceDue = r.TotalNetPayable - r.TotalPaid
                    })
                    .FirstOrDefaultAsync(ct);
            }

            // 7. Cashflow Summary & 6-Month Trend (Finance roles)
            decimal totalCashIn = 0m;
            decimal totalCashOut = 0m;
            var cashflowTrend = new List<object>();

            if (showFinance)
            {
                var receipts = await db.ClientReceipts.AsNoTracking()
                    .Where(r => visibleSiteIds.Contains(r.SiteId))
                    .Select(r => new { r.ReceivedDate, r.Amount })
                    .ToListAsync(ct);

                var contractorPayouts = await db.ContractorPayouts.AsNoTracking()
                    .Where(p => visibleSiteIds.Contains(p.SiteId))
                    .Select(p => new { Date = p.PaidDate, p.Amount })
                    .ToListAsync(ct);

                var contractorAdvances = await db.ContractorAdvances.AsNoTracking()
                    .Where(a => visibleSiteIds.Contains(a.SiteId))
                    .Select(a => new { Date = a.PaidDate, a.Amount })
                    .ToListAsync(ct);

                var retentionReleases = await db.RetentionReleases.AsNoTracking()
                    .Where(r => visibleSiteIds.Contains(r.SiteId))
                    .Select(r => new { Date = r.PaidDate, r.Amount })
                    .ToListAsync(ct);

                var vendorPayments = await db.VendorPayments.AsNoTracking()
                    .Where(v => visibleSiteIds.Contains(v.SiteId))
                    .Select(v => new { Date = v.PaidDate, v.Amount })
                    .ToListAsync(ct);

                var payrollPayments = showPayroll && visiblePayrollRunIds.Count > 0
                    ? await db.PayrollPayments.AsNoTracking()
                        .Where(p => visiblePayrollRunIds.Contains(p.PayrollRunId))
                        .Select(p => new { Date = p.PaidDate, p.Amount })
                        .ToListAsync(ct)
                    : [];

                totalCashIn = Round2(receipts.Sum(r => r.Amount));
                totalCashOut = Round2(
                    contractorPayouts.Sum(x => x.Amount) +
                    contractorAdvances.Sum(x => x.Amount) +
                    retentionReleases.Sum(x => x.Amount) +
                    vendorPayments.Sum(x => x.Amount) +
                    validExpenses.Sum(x => x.Amount) +
                    payrollPayments.Sum(x => x.Amount));

                for (var i = 0; i < 6; i++)
                {
                    var mStart = sixMonthsStart.AddMonths(i);
                    var mEnd = mStart.AddMonths(1).AddDays(-1);

                    var mIn = Round2(receipts
                        .Where(r => r.ReceivedDate >= mStart && r.ReceivedDate <= mEnd)
                        .Sum(r => r.Amount));

                    var mOut = Round2(
                        contractorPayouts.Where(x => x.Date >= mStart && x.Date <= mEnd).Sum(x => x.Amount) +
                        contractorAdvances.Where(x => x.Date >= mStart && x.Date <= mEnd).Sum(x => x.Amount) +
                        retentionReleases.Where(x => x.Date >= mStart && x.Date <= mEnd).Sum(x => x.Amount) +
                        vendorPayments.Where(x => x.Date >= mStart && x.Date <= mEnd).Sum(x => x.Amount) +
                        validExpenses.Where(x => x.ExpenseDate >= mStart && x.ExpenseDate <= mEnd).Sum(x => x.Amount) +
                        payrollPayments.Where(x => x.Date >= mStart && x.Date <= mEnd).Sum(x => x.Amount));

                    cashflowTrend.Add(new
                    {
                        year = mStart.Year,
                        month = mStart.Month,
                        label = mStart.ToString("MMM yy"),
                        cashIn = mIn,
                        cashOut = mOut,
                        net = Round2(mIn - mOut)
                    });
                }
            }

            // 8. Site-by-Site Health Breakdown
            var siteBreakdown = sites.Select(s =>
            {
                var sRa = validRaBills.Where(b => b.SiteId == s.Id).ToList();
                var sExp = validExpenses.Where(e => e.SiteId == s.Id).ToList();
                var sAccrued = Round2(sRa.Sum(b => b.GrossWorkAmount) + sExp.Sum(e => e.Amount));
                var sBudgetPct = s.ApprovedBudget > 0m ? Round2((sAccrued / s.ApprovedBudget) * 100m) : 0m;
                var sReceivable = Round2(activeClientInvs.Where(i => i.SiteId == s.Id).Sum(i => Math.Max(0m, i.TotalAmount - i.ReceivedAmount)));
                var sPayable = Round2(
                    sRa.Sum(b => Math.Max(0m, b.NetPayableAmount - b.PaidAmount)) +
                    activeVendorInvs.Where(v => v.SiteId == s.Id).Sum(v => Math.Max(0m, v.NetPayableAmount - v.PaidAmount)));
                var sLowStock = stockRows.Count(st => st.SiteId == s.Id && st.EffectiveReorder > 0m && st.QuantityOnHand <= st.EffectiveReorder);
                var sOpenSnags = openSnags.Count(sn => sn.SiteId == s.Id);
                var sStaff = employees.Count(e => e.AssignedSiteId == s.Id);

                return new
                {
                    s.Id,
                    s.SiteCode,
                    s.Name,
                    s.Status,
                    s.ApprovedBudget,
                    accruedCost = showFinance ? sAccrued : 0m,
                    budgetUsedPercent = showFinance ? sBudgetPct : 0m,
                    clientReceivable = showFinance ? sReceivable : 0m,
                    totalPayableDue = showFinance ? sPayable : 0m,
                    lowStockItems = sLowStock,
                    openSnags = sOpenSnags,
                    staffCount = sStaff
                };
            }).ToList();

            return Results.Ok(new
            {
                asOfDate = today,
                scope = new
                {
                    companyWide,
                    filteredSiteId = siteId,
                    canViewFinance = showFinance,
                    canViewPayroll = showPayroll
                },
                portfolio = new
                {
                    totalSites = sites.Count,
                    activeSites = activeSitesCount,
                    totalProjects = projectStats.Count,
                    avgProjectCompletion = projectStats.Count > 0 ? Round2(projectStats.Average(p => p.CompletionPercent)) : 0m,
                    overdueMilestones,
                    totalBudget
                },
                finance = showFinance ? new
                {
                    accruedCost,
                    budgetUsedPercent = totalBudget > 0m ? Round2((accruedCost / totalBudget) * 100m) : 0m,
                    totalCashIn,
                    totalCashOut,
                    netCashflow = Round2(totalCashIn - totalCashOut),
                    clientReceivableDue,
                    overdueClientReceivables,
                    vendorPayableDue,
                    overdueVendorInvoices,
                    contractorPayableDue,
                    retentionHeld,
                    tdsWithheld,
                    openPoValue
                } : null,
                approvals = new
                {
                    pendingRaBills = showFinance ? pendingRaBills : 0,
                    pendingExpenses = showFinance ? pendingExpenses : 0,
                    pendingPurchaseOrders = pendingPos,
                    pendingMaterialRequisitions = pendingPrs,
                    pendingLeaveRequests = pendingLeaves,
                    pendingPayrollRuns = showPayroll ? pendingPayrollRuns : 0,
                    totalPending =
                        (showFinance ? pendingRaBills + pendingExpenses : 0) +
                        pendingPos + pendingPrs + pendingLeaves +
                        (showPayroll ? pendingPayrollRuns : 0)
                },
                operations = new
                {
                    totalStockValue,
                    lowStockItems,
                    outOfStockItems,
                    openSnags = openSnags.Count,
                    overdueSnags,
                    dprsToday
                },
                workforce = new
                {
                    activeEmployees = employees.Count,
                    presentToday,
                    absentToday,
                    onLeaveToday,
                    unmarkedToday = Math.Max(0, employees.Count - todayAtt.Count)
                },
                latestPayroll,
                cashflowTrend,
                sites = siteBreakdown
            });
        });

        return app;
    }
}