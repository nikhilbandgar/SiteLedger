using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;

namespace SiteLedger.Api.Infrastructure;

public sealed partial class SiteLedgerDbContext
{
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<EmployeeSalaryStructure> EmployeeSalaryStructures => Set<EmployeeSalaryStructure>();
    public DbSet<EmployeeAttendance> EmployeeAttendances => Set<EmployeeAttendance>();
    public DbSet<EmployeeLeaveRequest> EmployeeLeaveRequests => Set<EmployeeLeaveRequest>();

    partial void ConfigurePhase8(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Employee>(e =>
        {
            e.ToTable("employees");
            e.HasKey(x => x.Id);
            e.Property(x => x.EmployeeCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(160).IsRequired();
            e.Property(x => x.Designation).HasMaxLength(100).IsRequired();
            e.Property(x => x.Department).HasMaxLength(80).IsRequired();
            e.Property(x => x.EmploymentType).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.Phone).HasMaxLength(20);
            e.Property(x => x.Email).HasMaxLength(160);
            e.Property(x => x.Address).HasMaxLength(400);
            e.Property(x => x.EmergencyContactName).HasMaxLength(120);
            e.Property(x => x.EmergencyContactPhone).HasMaxLength(20);
            e.Property(x => x.PanNumber).HasMaxLength(10);
            e.Property(x => x.UanNumber).HasMaxLength(20);
            e.Property(x => x.EsicNumber).HasMaxLength(24);
            e.Property(x => x.BankName).HasMaxLength(120);
            e.Property(x => x.BankAccountNumber).HasMaxLength(40);
            e.Property(x => x.BankIfsc).HasMaxLength(20);
            e.Property(x => x.Notes).HasMaxLength(1000);

            e.HasIndex(x => new { x.CompanyId, x.EmployeeCode })
                .IsUnique()
                .HasFilter("\"IsDeleted\" = false");
            e.HasIndex(x => new { x.CompanyId, x.LinkedUserId })
                .IsUnique()
                .HasFilter("\"LinkedUserId\" IS NOT NULL AND \"IsDeleted\" = false");
            e.HasIndex(x => new { x.CompanyId, x.PanNumber })
                .IsUnique()
                .HasFilter("\"PanNumber\" IS NOT NULL AND \"IsDeleted\" = false");
            e.HasIndex(x => new { x.CompanyId, x.AssignedSiteId, x.Status });

            e.HasOne(x => x.AssignedSite)
                .WithMany()
                .HasForeignKey(x => x.AssignedSiteId)
                .OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.LinkedUser)
                .WithMany()
                .HasForeignKey(x => x.LinkedUserId)
                .OnDelete(DeleteBehavior.SetNull);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
            e.HasQueryFilter(FilterNames.SoftDelete, x => !x.IsDeleted);
        });

        modelBuilder.Entity<EmployeeSalaryStructure>(e =>
        {
            e.ToTable("employee_salary_structures");
            e.HasKey(x => x.Id);
            e.Property(x => x.BasicMonthly).HasPrecision(18, 2);
            e.Property(x => x.HraMonthly).HasPrecision(18, 2);
            e.Property(x => x.SpecialAllowanceMonthly).HasPrecision(18, 2);
            e.Property(x => x.OtherAllowanceMonthly).HasPrecision(18, 2);
            e.Property(x => x.OvertimeHourlyRate).HasPrecision(18, 2);
            e.Property(x => x.PfEmployeeMonthly).HasPrecision(18, 2);
            e.Property(x => x.EsiEmployeeMonthly).HasPrecision(18, 2);
            e.Property(x => x.ProfessionalTaxMonthly).HasPrecision(18, 2);
            e.Property(x => x.TdsMonthly).HasPrecision(18, 2);
            e.Property(x => x.Notes).HasMaxLength(300);

            e.HasIndex(x => new { x.CompanyId, x.EmployeeId, x.EffectiveFrom }).IsUnique();

            e.HasOne(x => x.Employee)
                .WithMany(emp => emp.SalaryStructures)
                .HasForeignKey(x => x.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });

        modelBuilder.Entity<EmployeeAttendance>(e =>
        {
            e.ToTable("employee_attendance");
            e.HasKey(x => x.Id);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.WorkedHours).HasPrecision(5, 2);
            e.Property(x => x.OvertimeHours).HasPrecision(5, 2);
            e.Property(x => x.Remarks).HasMaxLength(300);

            e.HasIndex(x => new { x.CompanyId, x.EmployeeId, x.AttendanceDate }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.AttendanceDate, x.SiteId });

            e.HasOne(x => x.Employee)
                .WithMany(emp => emp.Attendances)
                .HasForeignKey(x => x.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Site)
                .WithMany()
                .HasForeignKey(x => x.SiteId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });

        modelBuilder.Entity<EmployeeLeaveRequest>(e =>
        {
            e.ToTable("employee_leave_requests");
            e.HasKey(x => x.Id);
            e.Property(x => x.LeaveNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.LeaveType).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.TotalDays).HasPrecision(5, 1);
            e.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.RejectionReason).HasMaxLength(400);
            e.Property(x => x.Version).IsRowVersion();

            e.HasIndex(x => new { x.CompanyId, x.LeaveNumber }).IsUnique();
            e.HasIndex(x => new { x.CompanyId, x.EmployeeId, x.Status });

            e.HasOne(x => x.Employee)
                .WithMany(emp => emp.LeaveRequests)
                .HasForeignKey(x => x.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(FilterNames.Tenant, x => x.CompanyId == CurrentCompanyId);
        });
    }
}