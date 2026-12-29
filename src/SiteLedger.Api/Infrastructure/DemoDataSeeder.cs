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
}