using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Features.Finance;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Hr;

public sealed record UpsertEmployeeRequest(
    string? EmployeeCode,
    string FullName,
    string Designation,
    string Department,
    EmploymentType EmploymentType,
    EmployeeStatus Status,
    Guid? AssignedSiteId,
    Guid? LinkedUserId,
    DateOnly DateOfJoining,
    DateOnly? DateOfExit,
    string? Phone,
    string? Email,
    string? Address,
    string? EmergencyContactName,
    string? EmergencyContactPhone,
    string? PanNumber,
    string? UanNumber,
    string? EsicNumber,
    string? BankName,
    string? BankAccountNumber,
    string? BankIfsc,
    string? Notes);

public sealed record CreateSalaryStructureRequest(
    DateOnly EffectiveFrom,
    decimal BasicMonthly,
    decimal HraMonthly,
    decimal SpecialAllowanceMonthly,
    decimal OtherAllowanceMonthly,
    decimal OvertimeHourlyRate,
    decimal PfEmployeeMonthly,
    decimal EsiEmployeeMonthly,
    decimal ProfessionalTaxMonthly,
    decimal TdsMonthly,
    string? Notes);

public sealed record UpsertAttendanceRequest(
    Guid EmployeeId,
    Guid? SiteId,
    DateOnly AttendanceDate,
    AttendanceStatus Status,
    TimeOnly? CheckInTime,
    TimeOnly? CheckOutTime,
    decimal WorkedHours,
    decimal OvertimeHours,
    string? Remarks);

public sealed record BulkAttendanceItem(
    Guid EmployeeId,
    AttendanceStatus Status,
    TimeOnly? CheckInTime,
    TimeOnly? CheckOutTime,
    decimal WorkedHours,
    decimal OvertimeHours,
    string? Remarks);

public sealed record BulkAttendanceRequest(
    DateOnly AttendanceDate,
    Guid? SiteId,
    List<BulkAttendanceItem> Items);

public sealed record CreateLeaveRequestDto(
    Guid EmployeeId,
    LeaveType LeaveType,
    DateOnly FromDate,
    DateOnly ToDate,
    bool IsHalfDay,
    string Reason);

public sealed record RejectLeaveRequest(string Reason);

public sealed class UpsertEmployeeValidator : AbstractValidator<UpsertEmployeeRequest>
{
    public UpsertEmployeeValidator()
    {
        RuleFor(x => x.EmployeeCode).MaximumLength(32);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Designation).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Department).NotEmpty().MaximumLength(80);
        RuleFor(x => x.EmploymentType).IsInEnum();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.DateOfExit)
            .GreaterThanOrEqualTo(x => x.DateOfJoining)
            .When(x => x.DateOfExit.HasValue)
            .WithMessage("Exit date cannot be earlier than joining date.");
        RuleFor(x => x.Phone)
            .Matches(@"^[0-9+\-\s()]{7,20}$")
            .When(x => !string.IsNullOrWhiteSpace(x.Phone))
            .WithMessage("Enter a valid phone number.");
        RuleFor(x => x.Email)
            .EmailAddress()
            .MaximumLength(160)
            .When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.PanNumber)
            .Matches(@"^[A-Za-z]{5}[0-9]{4}[A-Za-z]$")
            .When(x => !string.IsNullOrWhiteSpace(x.PanNumber))
            .WithMessage("PAN must match format AAAAA9999A.");
        RuleFor(x => x.BankIfsc)
            .Matches(@"^[A-Za-z]{4}0[A-Za-z0-9]{6}$")
            .When(x => !string.IsNullOrWhiteSpace(x.BankIfsc))
            .WithMessage("IFSC must match format AAAA0XXXXXX.");
        RuleFor(x => x.UanNumber).MaximumLength(20);
        RuleFor(x => x.EsicNumber).MaximumLength(24);
        RuleFor(x => x.Address).MaximumLength(400);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

public sealed class CreateSalaryStructureValidator : AbstractValidator<CreateSalaryStructureRequest>
{
    public CreateSalaryStructureValidator()
    {
        RuleFor(x => x.BasicMonthly).GreaterThanOrEqualTo(0);
        RuleFor(x => x.HraMonthly).GreaterThanOrEqualTo(0);
        RuleFor(x => x.SpecialAllowanceMonthly).GreaterThanOrEqualTo(0);
        RuleFor(x => x.OtherAllowanceMonthly).GreaterThanOrEqualTo(0);
        RuleFor(x => x.OvertimeHourlyRate).GreaterThanOrEqualTo(0);
        RuleFor(x => x.PfEmployeeMonthly).GreaterThanOrEqualTo(0);
        RuleFor(x => x.EsiEmployeeMonthly).GreaterThanOrEqualTo(0);
        RuleFor(x => x.ProfessionalTaxMonthly).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TdsMonthly).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Notes).MaximumLength(300);
    }
}

public sealed class UpsertAttendanceValidator : AbstractValidator<UpsertAttendanceRequest>
{
    public UpsertAttendanceValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.WorkedHours).InclusiveBetween(0m, 24m);
        RuleFor(x => x.OvertimeHours).InclusiveBetween(0m, 16m);
        RuleFor(x => x.Remarks).MaximumLength(300);
    }
}

public sealed class BulkAttendanceValidator : AbstractValidator<BulkAttendanceRequest>
{
    public BulkAttendanceValidator()
    {
        RuleFor(x => x.Items).NotEmpty();
        RuleForEach(x => x.Items).ChildRules(i =>
        {
            i.RuleFor(x => x.EmployeeId).NotEmpty();
            i.RuleFor(x => x.Status).IsInEnum();
            i.RuleFor(x => x.WorkedHours).InclusiveBetween(0m, 24m);
            i.RuleFor(x => x.OvertimeHours).InclusiveBetween(0m, 16m);
            i.RuleFor(x => x.Remarks).MaximumLength(300);
        });
    }
}

public sealed class CreateLeaveRequestValidator : AbstractValidator<CreateLeaveRequestDto>
{
    public CreateLeaveRequestValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.LeaveType).IsInEnum();
        RuleFor(x => x.ToDate)
            .GreaterThanOrEqualTo(x => x.FromDate)
            .WithMessage("To date cannot be earlier than From date.");
        RuleFor(x => x)
            .Must(x => (x.ToDate.DayNumber - x.FromDate.DayNumber) < 365)
            .WithMessage("Leave span cannot exceed 365 days.");
        RuleFor(x => x.IsHalfDay)
            .Must((req, half) => !half || req.FromDate == req.ToDate)
            .WithMessage("Half-day leave applies only when From Date and To Date are the same.");
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

public static class EmployeeEndpoints
{
    private static readonly string[] HrViewRoles =
    [
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.HrAdmin),
        nameof(UserRole.ProjectManager),
        nameof(UserRole.Accountant),
        nameof(UserRole.SiteEngineer),
        nameof(UserRole.Storekeeper)
    ];

    private static readonly string[] HrMasterRoles =
    [
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.HrAdmin)
    ];

    private static readonly string[] SalaryViewRoles =
    [
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.HrAdmin),
        nameof(UserRole.Accountant)
    ];

    private static readonly string[] AttendanceWriteRoles =
    [
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.HrAdmin),
        nameof(UserRole.ProjectManager),
        nameof(UserRole.SiteEngineer),
        nameof(UserRole.Accountant),
        nameof(UserRole.Storekeeper)
    ];

    private static readonly string[] LeaveSubmitRoles =
    [
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.HrAdmin),
        nameof(UserRole.ProjectManager),
        nameof(UserRole.SiteEngineer),
        nameof(UserRole.Accountant),
        nameof(UserRole.Storekeeper)
    ];

    private static readonly string[] LeaveApproveRoles =
    [
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.HrAdmin),
        nameof(UserRole.ProjectManager)
    ];

    private static bool CanViewSalary(UserRole? role) =>
        role is UserRole.Owner or UserRole.SuperAdmin or UserRole.HrAdmin or UserRole.Accountant;

    private static decimal Round2(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static string? Clean(string? value, bool upper = false)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return upper ? trimmed.ToUpperInvariant() : trimmed;
    }

    private static decimal ComputeWorkedHours(TimeOnly? checkIn, TimeOnly? checkOut, decimal explicitHours)
    {
        if (explicitHours > 0m) return Round2(explicitHours);
        if (checkIn.HasValue && checkOut.HasValue && checkOut.Value > checkIn.Value)
            return Round2((decimal)(checkOut.Value - checkIn.Value).TotalHours);
        return 0m;
    }

    private static decimal GrossOf(EmployeeSalaryStructure s) =>
        Round2(s.BasicMonthly + s.HraMonthly + s.SpecialAllowanceMonthly + s.OtherAllowanceMonthly);

    private static decimal DeductionsOf(EmployeeSalaryStructure s) =>
        Round2(s.PfEmployeeMonthly + s.EsiEmployeeMonthly + s.ProfessionalTaxMonthly + s.TdsMonthly);

    private static async Task<string> GenerateCodeAsync(
        IQueryable<string> existingCodesQuery, string prefix, CancellationToken ct)
    {
        var stem = $"{prefix}-{DateTime.UtcNow.Year}-";
        var codes = await existingCodesQuery
            .Where(c => c.StartsWith(stem))
            .ToListAsync(ct);

        var maxSeq = 0;
        foreach (var c in codes)
        {
            if (int.TryParse(c[stem.Length..], out var n) && n > maxSeq)
                maxSeq = n;
        }

        return $"{stem}{(maxSeq + 1):D3}";
    }

    private static async Task<List<Guid>?> GetRestrictedSiteIdsAsync(
        ITenantContext tenant, SiteLedgerDbContext db, CancellationToken ct)
    {
        if (tenant.Role is not (UserRole.SiteEngineer or UserRole.ProjectManager))
            return null;

        return await db.UserSiteAssignments.AsNoTracking()
            .Where(a => a.UserId == tenant.UserId!.Value)
            .Select(a => a.SiteId)
            .ToListAsync(ct);
    }

    private static bool IsSelf(Employee emp, ITenantContext tenant) =>
        emp.LinkedUserId.HasValue && emp.LinkedUserId == tenant.UserId;

    private static bool CanActOnEmployee(
        Employee emp,
        ITenantContext tenant,
        List<Guid>? restrictedSites)
    {
        if (tenant.Role is UserRole.Owner or UserRole.SuperAdmin or UserRole.HrAdmin)
            return true;

        if (IsSelf(emp, tenant))
            return true;

        if (tenant.Role is UserRole.ProjectManager or UserRole.SiteEngineer)
            return emp.AssignedSiteId.HasValue && (restrictedSites ?? []).Contains(emp.AssignedSiteId.Value);

        return false;
    }

    public static IEndpointRouteBuilder MapEmployeeEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/employees")
            .WithTags("Employees & Attendance")
            .RequireAuthorization();

        // --- 1. Lookup Users for Linking ---
        group.MapGet("/users-lookup", async (SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var users = await db.Users.AsNoTracking()
                .Where(u => u.IsActive)
                .OrderBy(u => u.FullName)
                .Select(u => new
                {
                    u.Id,
                    u.EmployeeCode,
                    u.FullName,
                    role = u.Role.ToString()
                })
                .ToListAsync(ct);

            return Results.Ok(users);
        }).RequireAuthorization(p => p.RequireRole(HrMasterRoles));

        // --- 2. Employees Master CRUD ---
        group.MapGet("/", async (
            string? search,
            Guid? siteId,
            string? department,
            EmployeeStatus? status,
            bool? activeOnly,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var restricted = await GetRestrictedSiteIdsAsync(tenant, db, ct);
            if (siteId.HasValue && !await access.CanAccessSiteAsync(siteId.Value, ct))
                return Results.NotFound();

            var query = db.Employees.AsNoTracking()
                .Include(e => e.AssignedSite)
                .Include(e => e.LinkedUser)
                .AsQueryable();

            var uid = tenant.UserId!.Value;
            if (tenant.Role == UserRole.Storekeeper)
                query = query.Where(e => e.LinkedUserId == uid);
            else if (restricted is not null)
                query = query.Where(e =>
                    e.LinkedUserId == uid ||
                    (e.AssignedSiteId.HasValue && restricted.Contains(e.AssignedSiteId.Value)));

            if (siteId.HasValue)
                query = query.Where(e => e.AssignedSiteId == siteId.Value);
            if (!string.IsNullOrWhiteSpace(department))
            {
                var dept = department.Trim().ToLower();
                query = query.Where(e => e.Department.ToLower() == dept);
            }
            if (status.HasValue)
                query = query.Where(e => e.Status == status.Value);
            if (activeOnly == true)
                query = query.Where(e =>
                    e.Status == EmployeeStatus.Active ||
                    e.Status == EmployeeStatus.OnLeave ||
                    e.Status == EmployeeStatus.NoticePeriod);
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(e =>
                    e.EmployeeCode.ToLower().Contains(term) ||
                    e.FullName.ToLower().Contains(term) ||
                    e.Designation.ToLower().Contains(term) ||
                    e.Department.ToLower().Contains(term) ||
                    (e.Phone != null && e.Phone.Contains(term)));
            }

            var list = await query
                .OrderBy(e => e.EmployeeCode)
                .ToListAsync(ct);

            var canSeeSalary = CanViewSalary(tenant.Role);
            var empIds = list.Select(e => e.Id).ToList();

            var latestSalaries = canSeeSalary && empIds.Count > 0
                ? (await db.EmployeeSalaryStructures.AsNoTracking()
                    .Where(s => empIds.Contains(s.EmployeeId) && s.IsActive)
                    .OrderByDescending(s => s.EffectiveFrom)
                    .ThenByDescending(s => s.CreatedAtUtc)
                    .ToListAsync(ct))
                    .GroupBy(s => s.EmployeeId)
                    .ToDictionary(g => g.Key, g => g.First())
                : [];

            var result = list.Select(e =>
            {
                latestSalaries.TryGetValue(e.Id, out var sal);
                var gross = sal is not null ? GrossOf(sal) : (decimal?)null;
                var deductions = sal is not null ? DeductionsOf(sal) : (decimal?)null;

                return new
                {
                    e.Id,
                    e.EmployeeCode,
                    e.FullName,
                    e.Designation,
                    e.Department,
                    employmentType = e.EmploymentType.ToString(),
                    employmentTypeValue = (int)e.EmploymentType,
                    status = e.Status.ToString(),
                    statusValue = (int)e.Status,
                    e.AssignedSiteId,
                    assignedSiteCode = e.AssignedSite?.SiteCode,
                    assignedSiteName = e.AssignedSite?.Name,
                    e.LinkedUserId,
                    linkedUserCode = e.LinkedUser?.EmployeeCode,
                    isSelf = IsSelf(e, tenant),
                    e.DateOfJoining,
                    e.DateOfExit,
                    e.Phone,
                    e.Email,
                    e.Address,
                    e.EmergencyContactName,
                    e.EmergencyContactPhone,
                    panNumber = canSeeSalary ? e.PanNumber : null,
                    uanNumber = canSeeSalary ? e.UanNumber : null,
                    esicNumber = canSeeSalary ? e.EsicNumber : null,
                    bankName = canSeeSalary ? e.BankName : null,
                    bankAccountNumber = canSeeSalary ? e.BankAccountNumber : null,
                    bankIfsc = canSeeSalary ? e.BankIfsc : null,
                    e.Notes,
                    grossMonthly = gross,
                    netMonthly = gross.HasValue && deductions.HasValue ? Round2(gross.Value - deductions.Value) : (decimal?)null,
                    overtimeHourlyRate = sal?.OvertimeHourlyRate
                };
            });

            return Results.Ok(result);
        }).RequireAuthorization(p => p.RequireRole(HrViewRoles));

        group.MapPost("/", async (
            UpsertEmployeeRequest req,
            IValidator<UpsertEmployeeRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (req.AssignedSiteId.HasValue &&
                !await db.Sites.AsNoTracking().AnyAsync(s => s.Id == req.AssignedSiteId.Value, ct))
            {
                return Results.BadRequest(new { error = "Assigned site not found." });
            }

            if (req.LinkedUserId.HasValue)
            {
                if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == req.LinkedUserId.Value, ct))
                    return Results.BadRequest(new { error = "Linked login user not found." });
                if (await db.Employees.AnyAsync(e => e.LinkedUserId == req.LinkedUserId.Value, ct))
                    return Results.Conflict(new { error = "That login user is already linked to another employee." });
            }

            var code = string.IsNullOrWhiteSpace(req.EmployeeCode)
                ? await GenerateCodeAsync(
                    db.Employees.IgnoreQueryFilters([FilterNames.SoftDelete]).AsNoTracking().Select(e => e.EmployeeCode),
                    "EMP",
                    ct)
                : req.EmployeeCode.Trim().ToUpperInvariant();

            if (await db.Employees.AnyAsync(e => e.EmployeeCode == code, ct))
                return Results.Conflict(new { error = $"Employee code '{code}' already exists." });

            var pan = Clean(req.PanNumber, upper: true);
            if (pan is not null && await db.Employees.AnyAsync(e => e.PanNumber == pan, ct))
                return Results.Conflict(new { error = $"PAN '{pan}' is already registered for another employee." });

            var emp = new Employee
            {
                CompanyId = tenant.CompanyId!.Value,
                EmployeeCode = code,
                FullName = req.FullName.Trim(),
                Designation = req.Designation.Trim(),
                Department = req.Department.Trim(),
                EmploymentType = req.EmploymentType,
                Status = req.Status,
                AssignedSiteId = req.AssignedSiteId,
                LinkedUserId = req.LinkedUserId,
                DateOfJoining = req.DateOfJoining,
                DateOfExit = req.DateOfExit,
                Phone = Clean(req.Phone),
                Email = Clean(req.Email),
                Address = Clean(req.Address),
                EmergencyContactName = Clean(req.EmergencyContactName),
                EmergencyContactPhone = Clean(req.EmergencyContactPhone),
                PanNumber = pan,
                UanNumber = Clean(req.UanNumber, upper: true),
                EsicNumber = Clean(req.EsicNumber, upper: true),
                BankName = Clean(req.BankName),
                BankAccountNumber = Clean(req.BankAccountNumber),
                BankIfsc = Clean(req.BankIfsc, upper: true),
                Notes = Clean(req.Notes)
            };

            db.Employees.Add(emp);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (FinanceHelpers.IsUniqueViolation(ex))
            {
                return Results.Conflict(new { error = "Duplicate employee code, PAN, or linked user." });
            }

            return Results.Created($"/api/employees/{emp.Id}", new { emp.Id, emp.EmployeeCode, emp.FullName });
        }).RequireAuthorization(p => p.RequireRole(HrMasterRoles));

        group.MapPut("/{id:guid}", async (
            Guid id,
            UpsertEmployeeRequest req,
            IValidator<UpsertEmployeeRequest> validator,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            var emp = await db.Employees.FirstOrDefaultAsync(e => e.Id == id, ct);
            if (emp is null) return Results.NotFound();

            if (req.AssignedSiteId.HasValue &&
                !await db.Sites.AsNoTracking().AnyAsync(s => s.Id == req.AssignedSiteId.Value, ct))
            {
                return Results.BadRequest(new { error = "Assigned site not found." });
            }

            if (req.LinkedUserId.HasValue)
            {
                if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == req.LinkedUserId.Value, ct))
                    return Results.BadRequest(new { error = "Linked login user not found." });
                if (await db.Employees.AnyAsync(e => e.Id != id && e.LinkedUserId == req.LinkedUserId.Value, ct))
                    return Results.Conflict(new { error = "That login user is already linked to another employee." });
            }

            var code = string.IsNullOrWhiteSpace(req.EmployeeCode)
                ? emp.EmployeeCode
                : req.EmployeeCode.Trim().ToUpperInvariant();
            if (code != emp.EmployeeCode && await db.Employees.AnyAsync(e => e.Id != id && e.EmployeeCode == code, ct))
                return Results.Conflict(new { error = $"Employee code '{code}' already exists." });

            var pan = Clean(req.PanNumber, upper: true);
            if (pan is not null && await db.Employees.AnyAsync(e => e.Id != id && e.PanNumber == pan, ct))
                return Results.Conflict(new { error = $"PAN '{pan}' is already registered for another employee." });

            emp.EmployeeCode = code;
            emp.FullName = req.FullName.Trim();
            emp.Designation = req.Designation.Trim();
            emp.Department = req.Department.Trim();
            emp.EmploymentType = req.EmploymentType;
            emp.Status = req.Status;
            emp.AssignedSiteId = req.AssignedSiteId;
            emp.LinkedUserId = req.LinkedUserId;
            emp.DateOfJoining = req.DateOfJoining;
            emp.DateOfExit = req.DateOfExit;
            emp.Phone = Clean(req.Phone);
            emp.Email = Clean(req.Email);
            emp.Address = Clean(req.Address);
            emp.EmergencyContactName = Clean(req.EmergencyContactName);
            emp.EmergencyContactPhone = Clean(req.EmergencyContactPhone);
            emp.PanNumber = pan;
            emp.UanNumber = Clean(req.UanNumber, upper: true);
            emp.EsicNumber = Clean(req.EsicNumber, upper: true);
            emp.BankName = Clean(req.BankName);
            emp.BankAccountNumber = Clean(req.BankAccountNumber);
            emp.BankIfsc = Clean(req.BankIfsc, upper: true);
            emp.Notes = Clean(req.Notes);
            emp.UpdatedAtUtc = DateTime.UtcNow;

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (FinanceHelpers.IsUniqueViolation(ex))
            {
                return Results.Conflict(new { error = "Duplicate employee code, PAN, or linked user." });
            }

            return Results.Ok(new { emp.Id, emp.EmployeeCode, emp.FullName, status = emp.Status.ToString() });
        }).RequireAuthorization(p => p.RequireRole(HrMasterRoles));

        group.MapDelete("/{id:guid}", async (Guid id, SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var emp = await db.Employees.FirstOrDefaultAsync(e => e.Id == id, ct);
            if (emp is null) return Results.NotFound();

            emp.IsDeleted = true;
            emp.DeletedAtUtc = DateTime.UtcNow;
            emp.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization(p => p.RequireRole(HrMasterRoles));

        // --- 3. Salary Structures ---
        group.MapGet("/{id:guid}/salary-structures", async (
            Guid id, SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var exists = await db.Employees.AsNoTracking().AnyAsync(e => e.Id == id, ct);
            if (!exists) return Results.NotFound();

            var rows = await db.EmployeeSalaryStructures.AsNoTracking()
                .Where(s => s.EmployeeId == id)
                .OrderByDescending(s => s.EffectiveFrom)
                .ThenByDescending(s => s.CreatedAtUtc)
                .ToListAsync(ct);

            return Results.Ok(rows.Select(s =>
            {
                var gross = GrossOf(s);
                var ded = DeductionsOf(s);
                return new
                {
                    s.Id,
                    s.EffectiveFrom,
                    s.BasicMonthly,
                    s.HraMonthly,
                    s.SpecialAllowanceMonthly,
                    s.OtherAllowanceMonthly,
                    s.OvertimeHourlyRate,
                    s.PfEmployeeMonthly,
                    s.EsiEmployeeMonthly,
                    s.ProfessionalTaxMonthly,
                    s.TdsMonthly,
                    grossMonthly = gross,
                    totalDeductionsMonthly = ded,
                    netMonthly = Round2(gross - ded),
                    s.Notes,
                    s.IsActive
                };
            }));
        }).RequireAuthorization(p => p.RequireRole(SalaryViewRoles));

        group.MapPost("/{id:guid}/salary-structures", async (
            Guid id,
            CreateSalaryStructureRequest req,
            IValidator<CreateSalaryStructureRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (!await db.Employees.AsNoTracking().AnyAsync(e => e.Id == id, ct))
                return Results.NotFound();

            if (await db.EmployeeSalaryStructures.AnyAsync(s => s.EmployeeId == id && s.EffectiveFrom == req.EffectiveFrom, ct))
                return Results.Conflict(new { error = $"A salary structure already exists effective {req.EffectiveFrom:yyyy-MM-dd}." });

            var entry = new EmployeeSalaryStructure
            {
                CompanyId = tenant.CompanyId!.Value,
                EmployeeId = id,
                EffectiveFrom = req.EffectiveFrom,
                BasicMonthly = Round2(req.BasicMonthly),
                HraMonthly = Round2(req.HraMonthly),
                SpecialAllowanceMonthly = Round2(req.SpecialAllowanceMonthly),
                OtherAllowanceMonthly = Round2(req.OtherAllowanceMonthly),
                OvertimeHourlyRate = Round2(req.OvertimeHourlyRate),
                PfEmployeeMonthly = Round2(req.PfEmployeeMonthly),
                EsiEmployeeMonthly = Round2(req.EsiEmployeeMonthly),
                ProfessionalTaxMonthly = Round2(req.ProfessionalTaxMonthly),
                TdsMonthly = Round2(req.TdsMonthly),
                Notes = Clean(req.Notes),
                IsActive = true,
                CreatedByUserId = tenant.UserId!.Value
            };

            db.EmployeeSalaryStructures.Add(entry);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (FinanceHelpers.IsUniqueViolation(ex))
            {
                return Results.Conflict(new { error = $"A salary structure already exists effective {req.EffectiveFrom:yyyy-MM-dd}." });
            }

            var gross = GrossOf(entry);
            var ded = DeductionsOf(entry);
            return Results.Created($"/api/employees/{id}/salary-structures", new
            {
                entry.Id,
                entry.EffectiveFrom,
                grossMonthly = gross,
                netMonthly = Round2(gross - ded)
            });
        }).RequireAuthorization(p => p.RequireRole(HrMasterRoles));

        // --- 4. Attendance ---
        var attendance = group.MapGroup("/attendance");

        attendance.MapGet("/", async (
            DateOnly? date,
            DateOnly? from,
            DateOnly? to,
            Guid? siteId,
            Guid? employeeId,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var restricted = await GetRestrictedSiteIdsAsync(tenant, db, ct);
            if (siteId.HasValue && !await access.CanAccessSiteAsync(siteId.Value, ct))
                return Results.NotFound();

            var query = db.EmployeeAttendances.AsNoTracking()
                .Include(a => a.Employee)
                .Include(a => a.Site)
                .AsQueryable();

            if (date.HasValue)
                query = query.Where(a => a.AttendanceDate == date.Value);
            if (from.HasValue)
                query = query.Where(a => a.AttendanceDate >= from.Value);
            if (to.HasValue)
                query = query.Where(a => a.AttendanceDate <= to.Value);
            if (employeeId.HasValue)
                query = query.Where(a => a.EmployeeId == employeeId.Value);
            if (siteId.HasValue)
                query = query.Where(a => a.SiteId == siteId.Value || a.Employee.AssignedSiteId == siteId.Value);

            var uid = tenant.UserId!.Value;
            if (tenant.Role == UserRole.Storekeeper)
                query = query.Where(a => a.Employee.LinkedUserId == uid);
            else if (restricted is not null)
                query = query.Where(a =>
                    a.Employee.LinkedUserId == uid ||
                    (a.SiteId.HasValue && restricted.Contains(a.SiteId.Value)) ||
                    (a.Employee.AssignedSiteId.HasValue && restricted.Contains(a.Employee.AssignedSiteId.Value)));

            var entities = await query
                .OrderByDescending(a => a.AttendanceDate)
                .ThenBy(a => a.Employee.EmployeeCode)
                .ToListAsync(ct);

            var rows = entities.Select(a => new
            {
                a.Id,
                a.EmployeeId,
                employeeCode = a.Employee.EmployeeCode,
                employeeName = a.Employee.FullName,
                designation = a.Employee.Designation,
                department = a.Employee.Department,
                a.SiteId,
                siteCode = a.Site != null ? a.Site.SiteCode : null,
                a.AttendanceDate,
                status = a.Status.ToString(),
                statusValue = (int)a.Status,
                a.CheckInTime,
                a.CheckOutTime,
                a.WorkedHours,
                a.OvertimeHours,
                a.Remarks
            });

            return Results.Ok(rows);
        }).RequireAuthorization(p => p.RequireRole(HrViewRoles));

        attendance.MapPut("/", async (
            UpsertAttendanceRequest req,
            IValidator<UpsertAttendanceRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            var emp = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == req.EmployeeId, ct);
            if (emp is null) return Results.BadRequest(new { error = "Employee not found." });

            var restricted = await GetRestrictedSiteIdsAsync(tenant, db, ct);
            if (!CanActOnEmployee(emp, tenant, restricted))
                return Results.Forbid();

            var effectiveSiteId = req.SiteId ?? emp.AssignedSiteId;
            if (req.SiteId.HasValue)
            {
                if (tenant.Role is UserRole.ProjectManager or UserRole.SiteEngineer or UserRole.Storekeeper)
                {
                    if (!await access.CanAccessSiteAsync(req.SiteId.Value, ct))
                        return Results.NotFound();
                }
                else if (!await db.Sites.AsNoTracking().AnyAsync(s => s.Id == req.SiteId.Value, ct))
                {
                    return Results.BadRequest(new { error = "Site not found." });
                }
            }

            var hours = ComputeWorkedHours(req.CheckInTime, req.CheckOutTime, req.WorkedHours);
            var existing = await db.EmployeeAttendances
                .FirstOrDefaultAsync(a => a.EmployeeId == req.EmployeeId && a.AttendanceDate == req.AttendanceDate, ct);

            if (existing is not null)
            {
                existing.SiteId = effectiveSiteId;
                existing.Status = req.Status;
                existing.CheckInTime = req.CheckInTime;
                existing.CheckOutTime = req.CheckOutTime;
                existing.WorkedHours = hours;
                existing.OvertimeHours = Round2(req.OvertimeHours);
                existing.Remarks = Clean(req.Remarks);
                existing.RecordedByUserId = tenant.UserId!.Value;
                existing.UpdatedAtUtc = DateTime.UtcNow;
            }
            else
            {
                existing = new EmployeeAttendance
                {
                    CompanyId = tenant.CompanyId!.Value,
                    EmployeeId = req.EmployeeId,
                    SiteId = effectiveSiteId,
                    AttendanceDate = req.AttendanceDate,
                    Status = req.Status,
                    CheckInTime = req.CheckInTime,
                    CheckOutTime = req.CheckOutTime,
                    WorkedHours = hours,
                    OvertimeHours = Round2(req.OvertimeHours),
                    Remarks = Clean(req.Remarks),
                    RecordedByUserId = tenant.UserId!.Value
                };
                db.EmployeeAttendances.Add(existing);
            }

            await db.SaveChangesAsync(ct);
            return Results.Ok(new
            {
                existing.Id,
                existing.AttendanceDate,
                status = existing.Status.ToString(),
                existing.WorkedHours,
                existing.OvertimeHours
            });
        }).RequireAuthorization(p => p.RequireRole(AttendanceWriteRoles));

        attendance.MapPut("/bulk", async (
            BulkAttendanceRequest req,
            IValidator<BulkAttendanceRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (req.SiteId.HasValue)
            {
                if (tenant.Role is UserRole.ProjectManager or UserRole.SiteEngineer or UserRole.Storekeeper)
                {
                    if (!await access.CanAccessSiteAsync(req.SiteId.Value, ct))
                        return Results.NotFound();
                }
                else if (!await db.Sites.AsNoTracking().AnyAsync(s => s.Id == req.SiteId.Value, ct))
                {
                    return Results.BadRequest(new { error = "Site not found." });
                }
            }

            var empIds = req.Items.Select(i => i.EmployeeId).Distinct().ToList();
            var employees = await db.Employees.AsNoTracking()
                .Where(e => empIds.Contains(e.Id))
                .ToDictionaryAsync(e => e.Id, ct);

            if (employees.Count != empIds.Count)
                return Results.BadRequest(new { error = "One or more employees were not found." });

            var restricted = await GetRestrictedSiteIdsAsync(tenant, db, ct);
            foreach (var item in req.Items)
            {
                if (!CanActOnEmployee(employees[item.EmployeeId], tenant, restricted))
                    return Results.Forbid();
            }

            var existingMap = await db.EmployeeAttendances
                .Where(a => a.AttendanceDate == req.AttendanceDate && empIds.Contains(a.EmployeeId))
                .ToDictionaryAsync(a => a.EmployeeId, ct);

            var saved = 0;
            foreach (var item in req.Items.GroupBy(x => x.EmployeeId).Select(g => g.Last()))
            {
                var sid = req.SiteId ?? employees[item.EmployeeId].AssignedSiteId;
                var hours = ComputeWorkedHours(item.CheckInTime, item.CheckOutTime, item.WorkedHours);

                if (existingMap.TryGetValue(item.EmployeeId, out var row))
                {
                    row.SiteId = sid;
                    row.Status = item.Status;
                    row.CheckInTime = item.CheckInTime;
                    row.CheckOutTime = item.CheckOutTime;
                    row.WorkedHours = hours;
                    row.OvertimeHours = Round2(item.OvertimeHours);
                    row.Remarks = Clean(item.Remarks);
                    row.RecordedByUserId = tenant.UserId!.Value;
                    row.UpdatedAtUtc = DateTime.UtcNow;
                }
                else
                {
                    db.EmployeeAttendances.Add(new EmployeeAttendance
                    {
                        CompanyId = tenant.CompanyId!.Value,
                        EmployeeId = item.EmployeeId,
                        SiteId = sid,
                        AttendanceDate = req.AttendanceDate,
                        Status = item.Status,
                        CheckInTime = item.CheckInTime,
                        CheckOutTime = item.CheckOutTime,
                        WorkedHours = hours,
                        OvertimeHours = Round2(item.OvertimeHours),
                        Remarks = Clean(item.Remarks),
                        RecordedByUserId = tenant.UserId!.Value
                    });
                }
                saved++;
            }

            await db.SaveChangesAsync(ct);
            return Results.Ok(new { date = req.AttendanceDate, saved });
        }).RequireAuthorization(p => p.RequireRole(AttendanceWriteRoles));

        attendance.MapGet("/monthly-report", async (
            int year,
            int month,
            Guid? siteId,
            string? department,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (year is < 2000 or > 2100 || month is < 1 or > 12)
                return Results.BadRequest(new { error = "Provide a valid year (2000-2100) and month (1-12)." });

            var restricted = await GetRestrictedSiteIdsAsync(tenant, db, ct);
            if (siteId.HasValue && !await access.CanAccessSiteAsync(siteId.Value, ct))
                return Results.NotFound();

            var start = new DateOnly(year, month, 1);
            var daysInMonth = DateTime.DaysInMonth(year, month);
            var end = new DateOnly(year, month, daysInMonth);

            var empQuery = db.Employees.AsNoTracking()
                .Include(e => e.AssignedSite)
                .Where(e => e.DateOfJoining <= end && (!e.DateOfExit.HasValue || e.DateOfExit.Value >= start));

            var uid = tenant.UserId!.Value;
            if (tenant.Role == UserRole.Storekeeper)
                empQuery = empQuery.Where(e => e.LinkedUserId == uid);
            else if (restricted is not null)
                empQuery = empQuery.Where(e =>
                    e.LinkedUserId == uid ||
                    (e.AssignedSiteId.HasValue && restricted.Contains(e.AssignedSiteId.Value)));

            if (siteId.HasValue)
                empQuery = empQuery.Where(e => e.AssignedSiteId == siteId.Value);
            if (!string.IsNullOrWhiteSpace(department))
            {
                var dept = department.Trim().ToLower();
                empQuery = empQuery.Where(e => e.Department.ToLower() == dept);
            }

            var employees = await empQuery.OrderBy(e => e.EmployeeCode).ToListAsync(ct);
            var empIds = employees.Select(e => e.Id).ToList();

            var attendances = empIds.Count > 0
                ? await db.EmployeeAttendances.AsNoTracking()
                    .Where(a => empIds.Contains(a.EmployeeId) && a.AttendanceDate >= start && a.AttendanceDate <= end)
                    .ToListAsync(ct)
                : [];
            var attByEmp = attendances.GroupBy(a => a.EmployeeId).ToDictionary(g => g.Key, g => g.ToList());

            var canSeeSalary = CanViewSalary(tenant.Role);
            var salByEmp = canSeeSalary && empIds.Count > 0
                ? (await db.EmployeeSalaryStructures.AsNoTracking()
                    .Where(s => empIds.Contains(s.EmployeeId) && s.IsActive && s.EffectiveFrom <= end)
                    .OrderByDescending(s => s.EffectiveFrom)
                    .ThenByDescending(s => s.CreatedAtUtc)
                    .ToListAsync(ct))
                    .GroupBy(s => s.EmployeeId)
                    .ToDictionary(g => g.Key, g => g.First())
                : [];

            var rows = employees.Select(e =>
            {
                attByEmp.TryGetValue(e.Id, out var empAtt);
                var items = empAtt ?? [];
                var present = items.Count(x => x.Status == AttendanceStatus.Present);
                var absent = items.Count(x => x.Status == AttendanceStatus.Absent);
                var halfDay = items.Count(x => x.Status == AttendanceStatus.HalfDay);
                var leave = items.Count(x => x.Status == AttendanceStatus.Leave);
                var holiday = items.Count(x => x.Status == AttendanceStatus.Holiday);
                var weekOff = items.Count(x => x.Status == AttendanceStatus.WeekOff);
                var marked = present + absent + halfDay + leave + holiday + weekOff;
                var payableDays = present + leave + holiday + weekOff + (halfDay * 0.5m);
                var workedHours = Round2(items.Sum(x => x.WorkedHours));
                var otHours = Round2(items.Sum(x => x.OvertimeHours));

                salByEmp.TryGetValue(e.Id, out var sal);
                decimal? gross = sal is not null ? GrossOf(sal) : null;
                decimal? net = sal is not null ? Round2(GrossOf(sal) - DeductionsOf(sal)) : null;
                decimal? otPay = sal is not null ? Round2(otHours * sal.OvertimeHourlyRate) : null;
                decimal? estGross = gross.HasValue ? Round2((gross.Value / daysInMonth) * payableDays + (otPay ?? 0m)) : null;
                decimal? estNet = net.HasValue ? Round2((net.Value / daysInMonth) * payableDays + (otPay ?? 0m)) : null;

                return new
                {
                    employeeId = e.Id,
                    e.EmployeeCode,
                    e.FullName,
                    e.Designation,
                    e.Department,
                    siteCode = e.AssignedSite?.SiteCode,
                    presentDays = present,
                    absentDays = absent,
                    halfDays = halfDay,
                    leaveDays = leave,
                    holidayDays = holiday,
                    weekOffDays = weekOff,
                    unmarkedDays = Math.Max(0, daysInMonth - marked),
                    payableDays,
                    totalWorkedHours = workedHours,
                    totalOvertimeHours = otHours,
                    grossMonthly = gross,
                    netMonthly = net,
                    overtimeHourlyRate = sal?.OvertimeHourlyRate,
                    estimatedGrossPayable = estGross,
                    estimatedNetPayable = estNet
                };
            }).ToList();

            return Results.Ok(new
            {
                year,
                month,
                daysInMonth,
                canViewSalary = canSeeSalary,
                totals = new
                {
                    employeeCount = rows.Count,
                    presentDays = rows.Sum(r => r.presentDays),
                    absentDays = rows.Sum(r => r.absentDays),
                    leaveDays = rows.Sum(r => r.leaveDays),
                    overtimeHours = Round2(rows.Sum(r => r.totalOvertimeHours)),
                    estimatedGrossTotal = canSeeSalary ? Round2(rows.Sum(r => r.estimatedGrossPayable ?? 0m)) : (decimal?)null,
                    estimatedNetTotal = canSeeSalary ? Round2(rows.Sum(r => r.estimatedNetPayable ?? 0m)) : (decimal?)null
                },
                rows
            });
        }).RequireAuthorization(p => p.RequireRole(HrViewRoles));

        // --- 5. Leave Requests (Maker-Checker) ---
        var leaves = group.MapGroup("/leaves");

        leaves.MapGet("/", async (
            LeaveRequestStatus? status,
            Guid? employeeId,
            Guid? siteId,
            int? year,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var restricted = await GetRestrictedSiteIdsAsync(tenant, db, ct);
            if (siteId.HasValue && !await access.CanAccessSiteAsync(siteId.Value, ct))
                return Results.NotFound();

            var query = db.EmployeeLeaveRequests.AsNoTracking()
                .Include(l => l.Employee)
                .ThenInclude(e => e.AssignedSite)
                .AsQueryable();

            var uid = tenant.UserId!.Value;
            if (tenant.Role == UserRole.Storekeeper)
                query = query.Where(l => l.Employee.LinkedUserId == uid);
            else if (restricted is not null)
                query = query.Where(l =>
                    l.Employee.LinkedUserId == uid ||
                    (l.Employee.AssignedSiteId.HasValue && restricted.Contains(l.Employee.AssignedSiteId.Value)));

            if (siteId.HasValue)
                query = query.Where(l => l.Employee.AssignedSiteId == siteId.Value);
            if (employeeId.HasValue)
                query = query.Where(l => l.EmployeeId == employeeId.Value);
            if (status.HasValue)
                query = query.Where(l => l.Status == status.Value);
            if (year.HasValue)
                query = query.Where(l => l.FromDate.Year == year.Value || l.ToDate.Year == year.Value);

            var rows = await query
                .OrderByDescending(l => l.CreatedAtUtc)
                .Select(l => new
                {
                    l.Id,
                    l.LeaveNumber,
                    l.EmployeeId,
                    employeeCode = l.Employee.EmployeeCode,
                    employeeName = l.Employee.FullName,
                    department = l.Employee.Department,
                    siteCode = l.Employee.AssignedSite != null ? l.Employee.AssignedSite.SiteCode : null,
                    leaveType = l.LeaveType.ToString(),
                    l.FromDate,
                    l.ToDate,
                    l.TotalDays,
                    l.IsHalfDay,
                    l.Reason,
                    status = l.Status.ToString(),
                    l.RequestedByUserId,
                    l.ApprovedByUserId,
                    l.ApprovedAtUtc,
                    l.RejectionReason
                })
                .ToListAsync(ct);

            return Results.Ok(rows);
        }).RequireAuthorization(p => p.RequireRole(HrViewRoles));

        leaves.MapPost("/", async (
            CreateLeaveRequestDto req,
            IValidator<CreateLeaveRequestDto> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            var emp = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == req.EmployeeId, ct);
            if (emp is null) return Results.BadRequest(new { error = "Employee not found." });

            var restricted = await GetRestrictedSiteIdsAsync(tenant, db, ct);
            if (!CanActOnEmployee(emp, tenant, restricted))
                return Results.Forbid();

            var overlaps = await db.EmployeeLeaveRequests.AsNoTracking().AnyAsync(l =>
                l.EmployeeId == req.EmployeeId &&
                (l.Status == LeaveRequestStatus.Pending || l.Status == LeaveRequestStatus.Approved) &&
                l.FromDate <= req.ToDate &&
                l.ToDate >= req.FromDate, ct);
            if (overlaps)
                return Results.Conflict(new { error = "An overlapping Pending or Approved leave request already exists for this employee." });

            var leaveNo = await GenerateCodeAsync(
                db.EmployeeLeaveRequests.AsNoTracking().Select(l => l.LeaveNumber),
                "LVE",
                ct);

            var totalDays = req.IsHalfDay
                ? 0.5m
                : (req.ToDate.DayNumber - req.FromDate.DayNumber) + 1;

            var leave = new EmployeeLeaveRequest
            {
                CompanyId = tenant.CompanyId!.Value,
                EmployeeId = req.EmployeeId,
                LeaveNumber = leaveNo,
                LeaveType = req.LeaveType,
                FromDate = req.FromDate,
                ToDate = req.ToDate,
                TotalDays = totalDays,
                IsHalfDay = req.IsHalfDay,
                Reason = req.Reason.Trim(),
                Status = LeaveRequestStatus.Pending,
                RequestedByUserId = tenant.UserId!.Value
            };

            db.EmployeeLeaveRequests.Add(leave);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (FinanceHelpers.IsUniqueViolation(ex))
            {
                return Results.Conflict(new { error = "Leave number collision; please retry." });
            }

            return Results.Created($"/api/employees/leaves/{leave.Id}", new
            {
                leave.Id,
                leave.LeaveNumber,
                leave.TotalDays,
                status = leave.Status.ToString()
            });
        }).RequireAuthorization(p => p.RequireRole(LeaveSubmitRoles));

        leaves.MapPost("/{leaveId:guid}/approve", async (
            Guid leaveId,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var strategy = db.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);

                var leave = await db.EmployeeLeaveRequests
                    .Include(l => l.Employee)
                    .FirstOrDefaultAsync(l => l.Id == leaveId, ct);
                if (leave is null) return Results.NotFound();

                if (tenant.Role is UserRole.ProjectManager)
                {
                    var restricted = await GetRestrictedSiteIdsAsync(tenant, db, ct) ?? [];
                    if (!leave.Employee.AssignedSiteId.HasValue || !restricted.Contains(leave.Employee.AssignedSiteId.Value))
                        return Results.Forbid();
                }

                if (leave.Status != LeaveRequestStatus.Pending)
                    return Results.Conflict(new { error = $"Only Pending leaves can be approved (current: {leave.Status})." });

                if (leave.RequestedByUserId == tenant.UserId && tenant.Role is not (UserRole.Owner or UserRole.SuperAdmin))
                    return Results.Conflict(new { error = "Maker-Checker violation: you cannot approve a leave request you submitted." });

                leave.Status = LeaveRequestStatus.Approved;
                leave.ApprovedByUserId = tenant.UserId;
                leave.ApprovedAtUtc = DateTime.UtcNow;
                leave.UpdatedAtUtc = DateTime.UtcNow;

                var existingAtt = await db.EmployeeAttendances
                    .Where(a => a.EmployeeId == leave.EmployeeId && a.AttendanceDate >= leave.FromDate && a.AttendanceDate <= leave.ToDate)
                    .ToDictionaryAsync(a => a.AttendanceDate, ct);

                var targetStatus = leave.IsHalfDay ? AttendanceStatus.HalfDay : AttendanceStatus.Leave;
                var synced = 0;
                var skipped = 0;

                for (var d = leave.FromDate; d <= leave.ToDate; d = d.AddDays(1))
                {
                    if (existingAtt.TryGetValue(d, out var att))
                    {
                        if (att.Status is AttendanceStatus.Present or AttendanceStatus.Holiday or AttendanceStatus.WeekOff)
                        {
                            skipped++;
                            continue;
                        }
                        att.Status = targetStatus;
                        att.Remarks = $"Leave {leave.LeaveNumber} ({leave.LeaveType})";
                        att.RecordedByUserId = tenant.UserId!.Value;
                        att.UpdatedAtUtc = DateTime.UtcNow;
                        synced++;
                    }
                    else
                    {
                        db.EmployeeAttendances.Add(new EmployeeAttendance
                        {
                            CompanyId = tenant.CompanyId!.Value,
                            EmployeeId = leave.EmployeeId,
                            SiteId = leave.Employee.AssignedSiteId,
                            AttendanceDate = d,
                            Status = targetStatus,
                            Remarks = $"Leave {leave.LeaveNumber} ({leave.LeaveType})",
                            RecordedByUserId = tenant.UserId!.Value
                        });
                        synced++;
                    }
                }

                try
                {
                    await db.SaveChangesAsync(ct);
                    await tx.CommitAsync(ct);
                }
                catch (DbUpdateConcurrencyException)
                {
                    return Results.Conflict(new { error = "Leave request was updated concurrently; refresh and retry." });
                }

                return Results.Ok(new
                {
                    leave.Id,
                    leave.LeaveNumber,
                    status = leave.Status.ToString(),
                    attendanceSyncedDays = synced,
                    attendanceSkippedDays = skipped
                });
            });
        }).RequireAuthorization(p => p.RequireRole(LeaveApproveRoles));

        leaves.MapPost("/{leaveId:guid}/reject", async (
            Guid leaveId,
            RejectLeaveRequest req,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var leave = await db.EmployeeLeaveRequests
                .Include(l => l.Employee)
                .FirstOrDefaultAsync(l => l.Id == leaveId, ct);
            if (leave is null) return Results.NotFound();

            if (tenant.Role is UserRole.ProjectManager)
            {
                var restricted = await GetRestrictedSiteIdsAsync(tenant, db, ct) ?? [];
                if (!leave.Employee.AssignedSiteId.HasValue || !restricted.Contains(leave.Employee.AssignedSiteId.Value))
                    return Results.Forbid();
            }

            if (leave.Status != LeaveRequestStatus.Pending)
                return Results.Conflict(new { error = $"Only Pending leaves can be rejected (current: {leave.Status})." });

            leave.Status = LeaveRequestStatus.Rejected;
            leave.RejectionReason = string.IsNullOrWhiteSpace(req.Reason) ? "Rejected during review" : req.Reason.Trim();
            leave.UpdatedAtUtc = DateTime.UtcNow;

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Results.Conflict(new { error = "Leave request was updated concurrently; refresh and retry." });
            }

            return Results.Ok(new { leave.Id, leave.LeaveNumber, status = leave.Status.ToString(), leave.RejectionReason });
        }).RequireAuthorization(p => p.RequireRole(LeaveApproveRoles));

        leaves.MapPost("/{leaveId:guid}/cancel", async (
            Guid leaveId,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var strategy = db.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);

                var leave = await db.EmployeeLeaveRequests
                    .Include(l => l.Employee)
                    .FirstOrDefaultAsync(l => l.Id == leaveId, ct);
                if (leave is null) return Results.NotFound();

                var isHr = tenant.Role is UserRole.Owner or UserRole.SuperAdmin or UserRole.HrAdmin;
                var isCreator = leave.RequestedByUserId == tenant.UserId;
                var isSitePm = false;
                if (tenant.Role is UserRole.ProjectManager)
                {
                    var restricted = await GetRestrictedSiteIdsAsync(tenant, db, ct) ?? [];
                    isSitePm = leave.Employee.AssignedSiteId.HasValue && restricted.Contains(leave.Employee.AssignedSiteId.Value);
                }

                if (leave.Status == LeaveRequestStatus.Pending)
                {
                    if (!isHr && !isSitePm && !isCreator) return Results.Forbid();
                }
                else if (leave.Status == LeaveRequestStatus.Approved)
                {
                    if (!isHr) return Results.Forbid();
                    var marker = $"Leave {leave.LeaveNumber}";
                    var targetStatus = leave.IsHalfDay ? AttendanceStatus.HalfDay : AttendanceStatus.Leave;
                    var syncedRows = await db.EmployeeAttendances
                        .Where(a =>
                            a.EmployeeId == leave.EmployeeId &&
                            a.AttendanceDate >= leave.FromDate &&
                            a.AttendanceDate <= leave.ToDate &&
                            a.Status == targetStatus &&
                            a.Remarks != null &&
                            a.Remarks.StartsWith(marker))
                        .ToListAsync(ct);
                    if (syncedRows.Count > 0) db.EmployeeAttendances.RemoveRange(syncedRows);
                }
                else
                {
                    return Results.Conflict(new { error = $"Leave cannot be cancelled from status {leave.Status}." });
                }

                leave.Status = LeaveRequestStatus.Cancelled;
                leave.UpdatedAtUtc = DateTime.UtcNow;

                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);

                return Results.Ok(new { leave.Id, leave.LeaveNumber, status = leave.Status.ToString() });
            });
        }).RequireAuthorization(p => p.RequireRole(LeaveSubmitRoles));

        return app;
    }
}