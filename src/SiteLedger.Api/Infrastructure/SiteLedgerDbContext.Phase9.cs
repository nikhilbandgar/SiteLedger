using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;

namespace SiteLedger.Api.Infrastructure;

public sealed partial class SiteLedgerDbContext
{
    public DbSet<PayrollRun> PayrollRuns => Set<PayrollRun>();
    public DbSet<Payslip> Payslips => Set<Payslip>();
    public DbSet<PayrollPayment> PayrollPayments => Set<PayrollPayment>();

    partial void ConfigurePhase9(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PayrollRun>(e =>
        {
            e.ToTable("payroll_runs");
            e.HasKey(x => x.Id);
            e.Property(x => x.RunNumber).HasMaxLength(32).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.TotalGross).HasPrecision(18, 2);
            e.Property(x => x.TotalOvertimePay).HasPrecision(18, 2);
            e.Property(x => x.TotalDeductions).HasPrecision(18, 2);
            e.Property(x => x.TotalNetPayable).HasPrecision(18, 2);
            e.Property(x => x.TotalPaid).HasPrecision(18, 2);
            e.Property(x => x.Notes).HasMaxLength(600);
            e.Property(x => x.RejectionReason).HasMaxLength(400);
            e.Property(x => x.Version).IsRowVersion();

            e.HasIndex(x => new { x.CompanyId, x.RunNumber }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.Year, x.Month })
                .IsUnique()
                .HasFilter("\"SiteId\" IS NULL");
            e.HasIndex(x => new { x.CompanyId, x.Year, x.Month, x.SiteId })
                .IsUnique()
                .HasFilter("\"SiteId\" IS NOT NULL");

            e.HasOne(x => x.Site)
                .WithMany()
                .HasForeignKey(x => x.SiteId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });

        modelBuilder.Entity<Payslip>(e =>
        {
            e.ToTable("payslips");
            e.HasKey(x => x.Id);
            e.Property(x => x.PayslipNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.EmployeeCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.EmployeeName).HasMaxLength(160).IsRequired();
            e.Property(x => x.Designation).HasMaxLength(100).IsRequired();
            e.Property(x => x.Department).HasMaxLength(80).IsRequired();
            e.Property(x => x.SiteCode).HasMaxLength(32);
            e.Property(x => x.SiteName).HasMaxLength(160);
            e.Property(x => x.Phone).HasMaxLength(20);
            e.Property(x => x.PanNumber).HasMaxLength(10);
            e.Property(x => x.UanNumber).HasMaxLength(20);
            e.Property(x => x.EsicNumber).HasMaxLength(24);
            e.Property(x => x.BankName).HasMaxLength(120);
            e.Property(x => x.BankAccountNumber).HasMaxLength(40);
            e.Property(x => x.BankIfsc).HasMaxLength(20);

            e.Property(x => x.EmployedDays).HasPrecision(5, 1);
            e.Property(x => x.PresentDays).HasPrecision(5, 1);
            e.Property(x => x.AbsentDays).HasPrecision(5, 1);
            e.Property(x => x.HalfDays).HasPrecision(5, 1);
            e.Property(x => x.PaidLeaveDays).HasPrecision(5, 1);
            e.Property(x => x.LopDays).HasPrecision(5, 1);
            e.Property(x => x.HolidayDays).HasPrecision(5, 1);
            e.Property(x => x.WeekOffDays).HasPrecision(5, 1);
            e.Property(x => x.UnmarkedDays).HasPrecision(5, 1);
            e.Property(x => x.PayableDays).HasPrecision(5, 1);
            e.Property(x => x.WorkedHours).HasPrecision(7, 2);
            e.Property(x => x.OvertimeHours).HasPrecision(7, 2);

            e.Property(x => x.BaseMonthlyGross).HasPrecision(18, 2);
            e.Property(x => x.ProratedBasic).HasPrecision(18, 2);
            e.Property(x => x.ProratedHra).HasPrecision(18, 2);
            e.Property(x => x.ProratedSpecialAllowance).HasPrecision(18, 2);
            e.Property(x => x.ProratedOtherAllowance).HasPrecision(18, 2);
            e.Property(x => x.OvertimeHourlyRate).HasPrecision(18, 2);
            e.Property(x => x.OvertimePay).HasPrecision(18, 2);
            e.Property(x => x.BonusAmount).HasPrecision(18, 2);
            e.Property(x => x.BonusRemarks).HasMaxLength(300);
            e.Property(x => x.GrossEarnings).HasPrecision(18, 2);

            e.Property(x => x.PfDeduction).HasPrecision(18, 2);
            e.Property(x => x.EsiDeduction).HasPrecision(18, 2);
            e.Property(x => x.ProfessionalTax).HasPrecision(18, 2);
            e.Property(x => x.TdsDeduction).HasPrecision(18, 2);
            e.Property(x => x.OtherDeductions).HasPrecision(18, 2);
            e.Property(x => x.DeductionRemarks).HasMaxLength(300);
            e.Property(x => x.TotalDeductions).HasPrecision(18, 2);

            e.Property(x => x.NetPayable).HasPrecision(18, 2);
            e.Property(x => x.PaidAmount).HasPrecision(18, 2);
            e.Property(x => x.PaymentStatus).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.Version).IsRowVersion();

            e.HasIndex(x => new { x.CompanyId, x.PayslipNumber }).IsUnique();
            e.HasIndex(x => new { x.PayrollRunId, x.EmployeeId }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.EmployeeId });

            e.HasOne(x => x.PayrollRun)
                .WithMany(r => r.Payslips)
                .HasForeignKey(x => x.PayrollRunId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Employee)
                .WithMany()
                .HasForeignKey(x => x.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });

        modelBuilder.Entity<PayrollPayment>(e =>
        {
            e.ToTable("payroll_payments");
            e.HasKey(x => x.Id);
            e.Property(x => x.VoucherNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.PaymentMode).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.PaymentReference).HasMaxLength(120);
            e.Property(x => x.Notes).HasMaxLength(400);
            e.Property(x => x.IdempotencyKey).HasMaxLength(80);

            e.HasIndex(x => new { x.CompanyId, x.VoucherNumber }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.IdempotencyKey })
                .IsUnique()
                .HasFilter("\"IdempotencyKey\" IS NOT NULL");

            e.HasOne(x => x.Payslip)
                .WithMany(p => p.Payments)
                .HasForeignKey(x => x.PayslipId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });
    }
}