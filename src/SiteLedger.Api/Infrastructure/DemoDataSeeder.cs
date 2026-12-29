using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;

namespace SiteLedger.Api.Infrastructure;

public static class DemoDataSeeder
{
    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SiteLedgerDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>();

        if (await db.Companies.IgnoreQueryFilters().AnyAsync(c => c.CompanyCode == "APEX-BUILD", ct))
            return;

        var company = new Company
        {
            CompanyCode = "APEX-BUILD",
            Name = "Apex BuildTech Pvt Ltd"
        };

        var settings = new CompanySettings
        {
            CompanyId = company.Id,
            DisplayName = "Apex BuildTech Pvt Ltd",
            TaxRegistrationNumber = "27AABCA1234F1Z5",
            Address = "Ghodbunder Road, Thane West, Maharashtra",
            ContactPhone = "9820000000",
            CurrencyCode = "INR",
            DefaultRetentionPercent = 5.00m,
            DefaultTdsPercent = 1.00m
        };

        AppUser NewUser(string name, string code, string email, string mobile, UserRole role)
        {
            var u = new AppUser
            {
                CompanyId = company.Id,
                FullName = name,
                EmployeeCode = code,
                Email = email,
                Mobile = mobile,
                PasswordHash = string.Empty,
                Role = role
            };
            u.PasswordHash = hasher.HashPassword(u, "SiteDemo@2026");
            return u;
        }

        var owner = NewUser("Rajesh Kulkarni", "ADM-001", "owner@apexbuild.demo", "9820000001", UserRole.Owner);
        var pm = NewUser("Sandeep Patil", "PM-001", "pm@apexbuild.demo", "9820000002", UserRole.ProjectManager);
        var eng = NewUser("Amit Deshmukh", "ENG-101", "eng1@apexbuild.demo", "9820000003", UserRole.SiteEngineer);
        var accountant = NewUser("Priya Joshi", "ACC-001", "accounts@apexbuild.demo", "9820000004", UserRole.Accountant);

        var siteA = new Site
        {
            CompanyId = company.Id,
            SiteCode = "SITE-THN-01",
            Name = "Skyline Residency - Phase II",
            ClientName = "Skyline Developers",
            Location = "Majiwada, Thane West",
            Status = SiteStatus.Active,
            ApprovedBudget = 24500000m,
            StartDate = new DateOnly(2026, 9, 1),
            TargetEndDate = new DateOnly(2027, 12, 31)
        };

        var siteB = new Site
        {
            CompanyId = company.Id,
            SiteCode = "SITE-PNE-01",
            Name = "Horizon Commercial Hub",
            ClientName = "Horizon Realty",
            Location = "Baner, Pune",
            Status = SiteStatus.Planning,
            ApprovedBudget = 41000000m,
            StartDate = new DateOnly(2027, 1, 15),
            TargetEndDate = new DateOnly(2028, 6, 30)
        };

        // PM and ENG-101 are scoped strictly to Site A to demonstrate per-site access isolation
        var assignments = new[]
        {
            new UserSiteAssignment { CompanyId = company.Id, UserId = pm.Id, SiteId = siteA.Id, AssignedByUserId = owner.Id },
            new UserSiteAssignment { CompanyId = company.Id, UserId = eng.Id, SiteId = siteA.Id, AssignedByUserId = owner.Id }
        };

        var boqItems = new[]
        {
            new BoqItem { CompanyId = company.Id, SiteId = siteA.Id, ItemCode = "EXC-01", CostHead = "Earthwork", Description = "Foundation excavation in hard murum", Unit = "Cu.M.", Quantity = 650m, UnitRate = 480m },
            new BoqItem { CompanyId = company.Id, SiteId = siteA.Id, ItemCode = "RCC-01", CostHead = "Structural", Description = "M25 grade ready-mix concrete for footings & columns", Unit = "Cu.M.", Quantity = 1200m, UnitRate = 6200m },
            new BoqItem { CompanyId = company.Id, SiteId = siteA.Id, ItemCode = "STL-01", CostHead = "Structural", Description = "Fe550D TMT reinforcement steel cutting, bending & binding", Unit = "MT", Quantity = 145m, UnitRate = 71500m },
            new BoqItem { CompanyId = company.Id, SiteId = siteA.Id, ItemCode = "MSN-01", CostHead = "Masonry", Description = "150mm AAC blockwork with polymer mortar", Unit = "Sq.M.", Quantity = 2400m, UnitRate = 950m },
            new BoqItem { CompanyId = company.Id, SiteId = siteB.Id, ItemCode = "EXC-01", CostHead = "Earthwork", Description = "Basement bulk excavation with dewatering", Unit = "Cu.M.", Quantity = 2100m, UnitRate = 520m },
            new BoqItem { CompanyId = company.Id, SiteId = siteB.Id, ItemCode = "PIL-01", CostHead = "Foundation", Description = "600mm bored cast-in-situ concrete piles", Unit = "R.M.", Quantity = 980m, UnitRate = 4300m }
        };

        db.Companies.Add(company);
        db.CompanySettings.Add(settings);
        db.Users.AddRange(owner, pm, eng, accountant);
        db.Sites.AddRange(siteA, siteB);
        db.UserSiteAssignments.AddRange(assignments);
        db.BoqItems.AddRange(boqItems);

        await db.SaveChangesAsync(ct);
    }
    public static async Task SeedPhase2Async(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SiteLedgerDbContext>();

        var company = await db.Companies.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.CompanyCode == "APEX-BUILD", ct);
        if (company is null) return;

        if (await db.Contractors.IgnoreQueryFilters().AnyAsync(c => c.CompanyId == company.Id, ct))
            return;

        var siteA = await db.Sites.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.CompanyId == company.Id && s.SiteCode == "SITE-THN-01", ct);
        if (siteA is null) return;

        var users = await db.Users.IgnoreQueryFilters()
            .Where(u => u.CompanyId == company.Id)
            .ToListAsync(ct);

        var pm = users.FirstOrDefault(u => u.Role == UserRole.ProjectManager);
        var eng = users.FirstOrDefault(u => u.Role == UserRole.SiteEngineer);
        if (pm is null || eng is null) return;

        var boqRcc = await db.BoqItems.IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.CompanyId == company.Id && b.SiteId == siteA.Id && b.ItemCode == "RCC-01", ct);
        var boqStl = await db.BoqItems.IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.CompanyId == company.Id && b.SiteId == siteA.Id && b.ItemCode == "STL-01", ct);

        var rccContractor = new Contractor
        {
            CompanyId = company.Id,
            ContractorCode = "CON-001",
            Name = "Shree Ganesh RCC Works",
            TradeSpecialty = "RCC & Shuttering",
            ContactPerson = "Mahesh Pawar",
            Phone = "9821100001",
            TaxRegistrationNumber = "27AABCS1234D1Z2",
            PanNumber = "AABCS1234D",
            Address = "Wagle Estate, Thane West"
        };

        var masonryContractor = new Contractor
        {
            CompanyId = company.Id,
            ContractorCode = "CON-002",
            Name = "Omkar Masonry & Plastering",
            TradeSpecialty = "AAC Blockwork & Plaster",
            ContactPerson = "Suresh Shinde",
            Phone = "9821100002",
            Address = "Kalyan West, Maharashtra"
        };

        var workOrder = new WorkOrder
        {
            CompanyId = company.Id,
            SiteId = siteA.Id,
            ContractorId = rccContractor.Id,
            WorkOrderNumber = "WO-THN-2026-001",
            ScopeSummary = "Tower A plinth to 4th slab RCC casting, shuttering, and TMT steel binding",
            Status = WorkOrderStatus.Active,
            RetentionPercent = 5.00m,
            StartDate = new DateOnly(2026, 9, 10),
            TargetEndDate = new DateOnly(2027, 4, 30),
            CreatedByUserId = pm.Id,
            Lines =
            [
                new WorkOrderLine
            {
                CompanyId = company.Id,
                BoqItemId = boqRcc?.Id,
                Description = "M25 RCC pouring & vibration labour + shuttering",
                Unit = "Cu.M.",
                Quantity = 600m,
                AgreedRate = 1850m
            },
            new WorkOrderLine
            {
                CompanyId = company.Id,
                BoqItemId = boqStl?.Id,
                Description = "Fe550D steel cutting, bending, and tying",
                Unit = "MT",
                Quantity = 75m,
                AgreedRate = 6800m
            }
            ]
        };

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var yesterday = today.AddDays(-1);

        var dpr = new DailyProgressReport
        {
            CompanyId = company.Id,
            SiteId = siteA.Id,
            ReportDate = yesterday,
            Weather = WeatherCondition.Clear,
            ZoneOrFloor = "Tower A — 2nd Floor Slab",
            WorkSummary = "Completed beam bottom shuttering for grids A1-C4 and started reinforcement placement.",
            ProgressPercentDelta = 1.50m,
            MachineryNotes = "1 Tower crane (7 hrs), 2 needle vibrators standby",
            BlockersOrDelays = "Bar bender batch arrived 45 mins late",
            Status = DprStatus.Submitted,
            CreatedByUserId = eng.Id,
            SubmittedAtUtc = DateTime.UtcNow.AddHours(-12)
        };

        var muster = new[]
        {
        new LabourMusterEntry
        {
            CompanyId = company.Id, SiteId = siteA.Id, ContractorId = rccContractor.Id,
            WorkDate = yesterday, Trade = LabourTrade.BarBender, SkillLevel = LabourSkillLevel.Skilled,
            WorkerCount = 8, DailyWageRate = 950m, OvertimeHours = 4m, RecordedByUserId = eng.Id
        },
        new LabourMusterEntry
        {
            CompanyId = company.Id, SiteId = siteA.Id, ContractorId = rccContractor.Id,
            WorkDate = yesterday, Trade = LabourTrade.Carpenter, SkillLevel = LabourSkillLevel.Skilled,
            WorkerCount = 6, DailyWageRate = 900m, OvertimeHours = 0m, RecordedByUserId = eng.Id
        },
        new LabourMusterEntry
        {
            CompanyId = company.Id, SiteId = siteA.Id, ContractorId = rccContractor.Id,
            WorkDate = yesterday, Trade = LabourTrade.Helper, SkillLevel = LabourSkillLevel.Unskilled,
            WorkerCount = 12, DailyWageRate = 550m, OvertimeHours = 6m, RecordedByUserId = eng.Id
        }
    };

        var snags = new[]
        {
        new SnagItem
        {
            CompanyId = company.Id, SiteId = siteA.Id, SnagNumber = "SNG-001",
            Title = "Honeycombing on column C3",
            Description = "Minor concrete honeycombing (~300mm patch) noticed after deshuttering at 1st floor podium.",
            ZoneOrFloor = "Tower A — 1st Floor Podium",
            Severity = SnagSeverity.High,
            Status = SnagStatus.Assigned,
            AssignedContractorId = rccContractor.Id,
            TargetDate = today.AddDays(3),
            RaisedByUserId = eng.Id
        },
        new SnagItem
        {
            CompanyId = company.Id, SiteId = siteA.Id, SnagNumber = "SNG-002",
            Title = "Missing guardrail near lift shaft",
            Description = "Temporary safety barricade needed along east edge of lobby shaft before slab pour.",
            ZoneOrFloor = "Tower A — 2nd Floor Core",
            Severity = SnagSeverity.Critical,
            Status = SnagStatus.Open,
            TargetDate = today.AddDays(1),
            RaisedByUserId = eng.Id
        }
    };

        db.Contractors.AddRange(rccContractor, masonryContractor);
        db.WorkOrders.Add(workOrder);
        db.DailyProgressReports.Add(dpr);
        db.LabourMusterEntries.AddRange(muster);
        db.SnagItems.AddRange(snags);

        await db.SaveChangesAsync(ct);
    }
}