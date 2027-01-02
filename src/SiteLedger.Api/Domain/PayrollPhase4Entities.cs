namespace SiteLedger.Api.Domain;

public enum PayrollRunStatus
{
    Draft = 0,
    PendingApproval = 1,
    Approved = 2,
    PartiallyPaid = 3,
    Paid = 4,
    Rejected = 5
}

public enum PayslipPaymentStatus
{
    Unpaid = 0,
    PartiallyPaid = 1,
    Paid = 2
}

public sealed class PayrollRun : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public required string RunNumber { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public int DaysInMonth { get; set; }
    public Guid? SiteId { get; set; }
    public bool TreatUnmarkedAsPayable { get; set; }
    public PayrollRunStatus Status { get; set; } = PayrollRunStatus.Draft;
    public int EmployeeCount { get; set; }
    public decimal TotalGross { get; set; }
    public decimal TotalOvertimePay { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal TotalNetPayable { get; set; }
    public decimal TotalPaid { get; set; }
    public string? Notes { get; set; }
    public string? RejectionReason { get; set; }
    public Guid CreatedByUserId { get; set; }
    public Guid? SubmittedByUserId { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public uint Version { get; set; }

    public Site? Site { get; set; }
    public ICollection<Payslip> Payslips { get; set; } = [];
}

public sealed class Payslip : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid PayrollRunId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? SalaryStructureId { get; set; }
    public required string PayslipNumber { get; set; }

    // Employee snapshot at payroll generation time
    public required string EmployeeCode { get; set; }
    public required string EmployeeName { get; set; }
    public required string Designation { get; set; }
    public required string Department { get; set; }
    public string? SiteCode { get; set; }
    public string? SiteName { get; set; }
    public string? Phone { get; set; }
    public string? PanNumber { get; set; }
    public string? UanNumber { get; set; }
    public string? EsicNumber { get; set; }
    public string? BankName { get; set; }
    public string? BankAccountNumber { get; set; }
    public string? BankIfsc { get; set; }

    // Attendance snapshot
    public int DaysInMonth { get; set; }
    public decimal EmployedDays { get; set; }
    public decimal PresentDays { get; set; }
    public decimal AbsentDays { get; set; }
    public decimal HalfDays { get; set; }
    public decimal PaidLeaveDays { get; set; }
    public decimal LopDays { get; set; }
    public decimal HolidayDays { get; set; }
    public decimal WeekOffDays { get; set; }
    public decimal UnmarkedDays { get; set; }
    public decimal PayableDays { get; set; }
    public decimal WorkedHours { get; set; }
    public decimal OvertimeHours { get; set; }

    // Earnings
    public decimal BaseMonthlyGross { get; set; }
    public decimal ProratedBasic { get; set; }
    public decimal ProratedHra { get; set; }
    public decimal ProratedSpecialAllowance { get; set; }
    public decimal ProratedOtherAllowance { get; set; }
    public decimal OvertimeHourlyRate { get; set; }
    public decimal OvertimePay { get; set; }
    public decimal BonusAmount { get; set; }
    public string? BonusRemarks { get; set; }
    public decimal GrossEarnings { get; set; }

    // Deductions
    public decimal PfDeduction { get; set; }
    public decimal EsiDeduction { get; set; }
    public decimal ProfessionalTax { get; set; }
    public decimal TdsDeduction { get; set; }
    public decimal OtherDeductions { get; set; }
    public string? DeductionRemarks { get; set; }
    public decimal TotalDeductions { get; set; }

    // Net & Payouts
    public decimal NetPayable { get; set; }
    public decimal PaidAmount { get; set; }
    public PayslipPaymentStatus PaymentStatus { get; set; } = PayslipPaymentStatus.Unpaid;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public uint Version { get; set; }

    public PayrollRun PayrollRun { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
    public ICollection<PayrollPayment> Payments { get; set; } = [];
}

public sealed class PayrollPayment : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public Guid PayrollRunId { get; set; }
    public Guid PayslipId { get; set; }
    public required string VoucherNumber { get; set; }
    public DateOnly PaidDate { get; set; }
    public decimal Amount { get; set; }
    public PaymentMode PaymentMode { get; set; } = PaymentMode.BankTransfer;
    public string? PaymentReference { get; set; }
    public string? Notes { get; set; }
    public string? IdempotencyKey { get; set; }
    public Guid RecordedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Payslip Payslip { get; set; } = null!;
}