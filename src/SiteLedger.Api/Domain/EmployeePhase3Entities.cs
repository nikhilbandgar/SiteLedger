namespace SiteLedger.Api.Domain;

public enum EmploymentType
{
    FullTime = 1,
    Contract = 2,
    PartTime = 3,
    DailyWageStaff = 4
}

public enum EmployeeStatus
{
    Active = 1,
    OnLeave = 2,
    NoticePeriod = 3,
    Resigned = 4,
    Terminated = 5
}

public enum AttendanceStatus
{
    Present = 1,
    Absent = 2,
    HalfDay = 3,
    Leave = 4,
    Holiday = 5,
    WeekOff = 6
}

public enum LeaveType
{
    Casual = 1,
    Sick = 2,
    Earned = 3,
    LossOfPay = 4,
    CompOff = 5
}

public enum LeaveRequestStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Cancelled = 4
}

public sealed class Employee : ITenantEntity, ISoftDeletable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public required string EmployeeCode { get; set; }
    public required string FullName { get; set; }
    public required string Designation { get; set; }
    public required string Department { get; set; }
    public EmploymentType EmploymentType { get; set; } = EmploymentType.FullTime;
    public EmployeeStatus Status { get; set; } = EmployeeStatus.Active;
    public Guid? AssignedSiteId { get; set; }
    public Guid? LinkedUserId { get; set; }
    public DateOnly DateOfJoining { get; set; }
    public DateOnly? DateOfExit { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactPhone { get; set; }
    public string? PanNumber { get; set; }
    public string? UanNumber { get; set; }
    public string? EsicNumber { get; set; }
    public string? BankName { get; set; }
    public string? BankAccountNumber { get; set; }
    public string? BankIfsc { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    public Site? AssignedSite { get; set; }
    public AppUser? LinkedUser { get; set; }
    public ICollection<EmployeeSalaryStructure> SalaryStructures { get; set; } = [];
    public ICollection<EmployeeAttendance> Attendances { get; set; } = [];
    public ICollection<EmployeeLeaveRequest> LeaveRequests { get; set; } = [];
}

public sealed class EmployeeSalaryStructure : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid EmployeeId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public decimal BasicMonthly { get; set; }
    public decimal HraMonthly { get; set; }
    public decimal SpecialAllowanceMonthly { get; set; }
    public decimal OtherAllowanceMonthly { get; set; }
    public decimal OvertimeHourlyRate { get; set; }
    public decimal PfEmployeeMonthly { get; set; }
    public decimal EsiEmployeeMonthly { get; set; }
    public decimal ProfessionalTaxMonthly { get; set; }
    public decimal TdsMonthly { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Employee Employee { get; set; } = null!;
}

public sealed class EmployeeAttendance : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? SiteId { get; set; }
    public DateOnly AttendanceDate { get; set; }
    public AttendanceStatus Status { get; set; } = AttendanceStatus.Present;
    public TimeOnly? CheckInTime { get; set; }
    public TimeOnly? CheckOutTime { get; set; }
    public decimal WorkedHours { get; set; }
    public decimal OvertimeHours { get; set; }
    public string? Remarks { get; set; }
    public Guid RecordedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public Employee Employee { get; set; } = null!;
    public Site? Site { get; set; }
}

public sealed class EmployeeLeaveRequest : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid EmployeeId { get; set; }
    public required string LeaveNumber { get; set; }
    public LeaveType LeaveType { get; set; } = LeaveType.Casual;
    public DateOnly FromDate { get; set; }
    public DateOnly ToDate { get; set; }
    public decimal TotalDays { get; set; }
    public bool IsHalfDay { get; set; }
    public required string Reason { get; set; }
    public LeaveRequestStatus Status { get; set; } = LeaveRequestStatus.Pending;
    public Guid RequestedByUserId { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public string? RejectionReason { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public uint Version { get; set; }

    public Employee Employee { get; set; } = null!;
}