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

    public static async Task SeedPhase3Async(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SiteLedgerDbContext>();

        var company = await db.Companies.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.CompanyCode == "APEX-BUILD", ct);
        if (company is null) return;

        if (await db.LedgerEntries.IgnoreQueryFilters().AnyAsync(l => l.CompanyId == company.Id, ct))
            return;

        var siteA = await db.Sites.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.CompanyId == company.Id && s.SiteCode == "SITE-THN-01", ct);
        var contractor = await db.Contractors.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.CompanyId == company.Id && c.ContractorCode == "CON-001", ct);
        var wo = await db.WorkOrders.IgnoreQueryFilters()
            .FirstOrDefaultAsync(w => w.CompanyId == company.Id && w.WorkOrderNumber == "WO-THN-2026-001", ct);

        if (siteA is null || contractor is null || wo is null) return;

        var users = await db.Users.IgnoreQueryFilters()
            .Where(u => u.CompanyId == company.Id)
            .ToListAsync(ct);

        var owner = users.FirstOrDefault(u => u.Role == UserRole.Owner);
        var pm = users.FirstOrDefault(u => u.Role == UserRole.ProjectManager);
        var eng = users.FirstOrDefault(u => u.Role == UserRole.SiteEngineer);
        var accountant = users.FirstOrDefault(u => u.Role == UserRole.Accountant);
        if (owner is null || pm is null || eng is null || accountant is null) return;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // 1. Mobilization Advance: 1,50,000 paid
        var advance = new ContractorAdvance
        {
            CompanyId = company.Id,
            SiteId = siteA.Id,
            ContractorId = contractor.Id,
            WorkOrderId = wo.Id,
            VoucherNumber = "ADV-THN-001",
            PaidDate = today.AddDays(-25),
            Amount = 150000m,
            PaymentMode = PaymentMode.BankTransfer,
            PaymentReference = "UTR-ADV-2026001",
            Notes = "Mobilization advance for Tower A shuttering setup",
            IdempotencyKey = "seed-adv-thn-001",
            RecordedByUserId = accountant.Id
        };

        // 2. RA Bill #1: Approved & Partially Paid
        // Gross 4,00,000 + GST 18% (72,000) - Ret 5% (20,000) - AdvRec 50,000 - Ded 5,000 - TDS 1% (4,000) = 3,93,000
        var bill1 = new RaBill
        {
            CompanyId = company.Id,
            SiteId = siteA.Id,
            ContractorId = contractor.Id,
            WorkOrderId = wo.Id,
            BillNumber = "RA-THN-2026-001",
            BillDate = today.AddDays(-14),
            PeriodFrom = today.AddDays(-45),
            PeriodTo = today.AddDays(-15),
            GrossWorkAmount = 400000m,
            RetentionPercent = 5.00m,
            RetentionAmount = 20000m,
            AdvanceRecoveryAmount = 50000m,
            OtherDeductionsAmount = 5000m,
            DeductionNotes = "Site water & temporary power chargeback",
            GstPercent = 18.00m,
            GstAmount = 72000m,
            TdsPercent = 1.00m,
            TdsAmount = 4000m,
            NetPayableAmount = 393000m,
            PaidAmount = 250000m,
            Status = RaBillStatus.PartiallyPaid,
            Notes = "Plinth & podium slab casting certified",
            CreatedByUserId = pm.Id,
            SubmittedAtUtc = DateTime.UtcNow.AddDays(-14),
            VerifiedByUserId = owner.Id,
            VerifiedAtUtc = DateTime.UtcNow.AddDays(-13),
            ApprovedByUserId = accountant.Id,
            ApprovedAtUtc = DateTime.UtcNow.AddDays(-12)
        };

        var payout1 = new ContractorPayout
        {
            CompanyId = company.Id,
            SiteId = siteA.Id,
            ContractorId = contractor.Id,
            RaBillId = bill1.Id,
            VoucherNumber = "PAY-THN-001",
            PaidDate = today.AddDays(-10),
            Amount = 250000m,
            PaymentMode = PaymentMode.BankTransfer,
            PaymentReference = "UTR-PAY-2026001",
            Notes = "Tranche 1 against RA-THN-2026-001",
            IdempotencyKey = "seed-pay-thn-001",
            RecordedByUserId = accountant.Id
        };

        // 3. RA Bill #2: Submitted by PM-001 (ready for Maker-Checker smoke test)
        // Gross 2,50,000 + GST 18% (45,000) - Ret 5% (12,500) - AdvRec 30,000 - TDS 1% (2,500) = 2,50,000
        var bill2 = new RaBill
        {
            CompanyId = company.Id,
            SiteId = siteA.Id,
            ContractorId = contractor.Id,
            WorkOrderId = wo.Id,
            BillNumber = "RA-THN-2026-002",
            BillDate = today.AddDays(-2),
            PeriodFrom = today.AddDays(-14),
            PeriodTo = today.AddDays(-2),
            GrossWorkAmount = 250000m,
            RetentionPercent = 5.00m,
            RetentionAmount = 12500m,
            AdvanceRecoveryAmount = 30000m,
            OtherDeductionsAmount = 0m,
            GstPercent = 18.00m,
            GstAmount = 45000m,
            TdsPercent = 1.00m,
            TdsAmount = 2500m,
            NetPayableAmount = 250000m,
            PaidAmount = 0m,
            Status = RaBillStatus.Submitted,
            Notes = "1st floor columns & beam shuttering",
            CreatedByUserId = pm.Id,
            SubmittedAtUtc = DateTime.UtcNow.AddDays(-2)
        };

        // 4. Site Expenses (1 Approved, 1 Pending Approval)
        var exp1 = new SiteExpense
        {
            CompanyId = company.Id,
            SiteId = siteA.Id,
            ExpenseNumber = "EXP-THN-001",
            ExpenseDate = today.AddDays(-7),
            CostHead = "Site Utilities",
            VendorName = "Maharashtra State Power & Water",
            Description = "Temporary site electricity & curing water tanker supply",
            Amount = 18500m,
            PaymentMode = PaymentMode.Upi,
            PaymentReference = "UPI-UTL-001",
            Status = ExpenseStatus.Approved,
            CreatedByUserId = eng.Id,
            ApprovedByUserId = accountant.Id,
            ApprovedAtUtc = DateTime.UtcNow.AddDays(-6)
        };

        var exp2 = new SiteExpense
        {
            CompanyId = company.Id,
            SiteId = siteA.Id,
            ExpenseNumber = "EXP-THN-002",
            ExpenseDate = today.AddDays(-1),
            CostHead = "Machinery & Fuel",
            VendorName = "Majiwada Fuel Station",
            Description = "Diesel for DG backup & concrete vibrator pump",
            Amount = 12000m,
            PaymentMode = PaymentMode.Cash,
            Status = ExpenseStatus.PendingApproval,
            CreatedByUserId = eng.Id
        };

        // 5. Client Invoice & Partial Receipt
        var inv1 = new ClientInvoice
        {
            CompanyId = company.Id,
            SiteId = siteA.Id,
            InvoiceNumber = "INV-THN-2026-001",
            InvoiceDate = today.AddDays(-20),
            DueDate = today.AddDays(10),
            MilestoneTitle = "Milestone 1 — Plinth & Podium Completion",
            BaseAmount = 1500000m,
            GstPercent = 18.00m,
            GstAmount = 270000m,
            TotalAmount = 1770000m,
            ReceivedAmount = 1200000m,
            Status = ClientInvoiceStatus.PartiallyPaid,
            Notes = "First milestone billing submitted to Skyline Developers",
            CreatedByUserId = accountant.Id
        };

        var rcpt1 = new ClientReceipt
        {
            CompanyId = company.Id,
            SiteId = siteA.Id,
            ClientInvoiceId = inv1.Id,
            ReceiptNumber = "RCPT-THN-001",
            ReceivedDate = today.AddDays(-8),
            Amount = 1200000m,
            PaymentMode = PaymentMode.BankTransfer,
            PaymentReference = "NEFT-SKY-90812",
            Notes = "Partial receipt against Milestone 1",
            IdempotencyKey = "seed-rcpt-thn-001",
            RecordedByUserId = accountant.Id
        };

        // 6. Immutable Ledger Entries matching the above events
        var ledger = new[]
        {
            new LedgerEntry
            {
                CompanyId = company.Id, SiteId = siteA.Id, ContractorId = contractor.Id,
                EntryType = LedgerEntryType.AdvancePaid, Amount = 150000m, EntryDate = advance.PaidDate,
                ReferenceType = "ContractorAdvance", ReferenceId = advance.Id, ReferenceNumber = advance.VoucherNumber,
                Description = "Mobilization advance paid to Shree Ganesh RCC Works", RecordedByUserId = accountant.Id
            },
            new LedgerEntry
            {
                CompanyId = company.Id, SiteId = siteA.Id, ContractorId = contractor.Id,
                EntryType = LedgerEntryType.RaBillCertified, Amount = 393000m, EntryDate = bill1.BillDate,
                CostHead = "Contract Work", ReferenceType = "RaBill", ReferenceId = bill1.Id, ReferenceNumber = bill1.BillNumber,
                Description = "Net certified payable on RA-THN-2026-001", RecordedByUserId = accountant.Id
            },
            new LedgerEntry
            {
                CompanyId = company.Id, SiteId = siteA.Id, ContractorId = contractor.Id,
                EntryType = LedgerEntryType.RetentionHeld, Amount = 20000m, EntryDate = bill1.BillDate,
                CostHead = "Contract Work", ReferenceType = "RaBill", ReferenceId = bill1.Id, ReferenceNumber = bill1.BillNumber,
                Description = "5% retention withheld on RA-THN-2026-001", RecordedByUserId = accountant.Id
            },
            new LedgerEntry
            {
                CompanyId = company.Id, SiteId = siteA.Id, ContractorId = contractor.Id,
                EntryType = LedgerEntryType.AdvanceRecovered, Amount = 50000m, EntryDate = bill1.BillDate,
                CostHead = "Contract Work", ReferenceType = "RaBill", ReferenceId = bill1.Id, ReferenceNumber = bill1.BillNumber,
                Description = "Advance recovered against RA-THN-2026-001", RecordedByUserId = accountant.Id
            },
            new LedgerEntry
            {
                CompanyId = company.Id, SiteId = siteA.Id, ContractorId = contractor.Id,
                EntryType = LedgerEntryType.TdsWithheld, Amount = 4000m, EntryDate = bill1.BillDate,
                CostHead = "Contract Work", ReferenceType = "RaBill", ReferenceId = bill1.Id, ReferenceNumber = bill1.BillNumber,
                Description = "1% TDS withheld on RA-THN-2026-001", RecordedByUserId = accountant.Id
            },
            new LedgerEntry
            {
                CompanyId = company.Id, SiteId = siteA.Id, ContractorId = contractor.Id,
                EntryType = LedgerEntryType.ContractorPaymentReleased, Amount = 250000m, EntryDate = payout1.PaidDate,
                ReferenceType = "ContractorPayout", ReferenceId = payout1.Id, ReferenceNumber = payout1.VoucherNumber,
                Description = "Payout tranche 1 for RA-THN-2026-001", RecordedByUserId = accountant.Id
            },
            new LedgerEntry
            {
                CompanyId = company.Id, SiteId = siteA.Id,
                EntryType = LedgerEntryType.SiteExpenseApproved, Amount = 18500m, EntryDate = exp1.ExpenseDate,
                CostHead = exp1.CostHead, ReferenceType = "SiteExpense", ReferenceId = exp1.Id, ReferenceNumber = exp1.ExpenseNumber,
                Description = exp1.Description, RecordedByUserId = accountant.Id
            },
            new LedgerEntry
            {
                CompanyId = company.Id, SiteId = siteA.Id,
                EntryType = LedgerEntryType.ClientInvoiceIssued, Amount = 1770000m, EntryDate = inv1.InvoiceDate,
                ReferenceType = "ClientInvoice", ReferenceId = inv1.Id, ReferenceNumber = inv1.InvoiceNumber,
                Description = inv1.MilestoneTitle, RecordedByUserId = accountant.Id
            },
            new LedgerEntry
            {
                CompanyId = company.Id, SiteId = siteA.Id,
                EntryType = LedgerEntryType.ClientReceiptReceived, Amount = 1200000m, EntryDate = rcpt1.ReceivedDate,
                ReferenceType = "ClientReceipt", ReferenceId = rcpt1.Id, ReferenceNumber = rcpt1.ReceiptNumber,
                Description = "Partial NEFT receipt for INV-THN-2026-001", RecordedByUserId = accountant.Id
            }
        };

        db.ContractorAdvances.Add(advance);
        db.RaBills.AddRange(bill1, bill2);
        db.ContractorPayouts.Add(payout1);
        db.SiteExpenses.AddRange(exp1, exp2);
        db.ClientInvoices.Add(inv1);
        db.ClientReceipts.Add(rcpt1);
        db.LedgerEntries.AddRange(ledger);

        await db.SaveChangesAsync(ct);
    }

    public static async Task SeedPhase4Async(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SiteLedgerDbContext>();

        var company = await db.Companies.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.CompanyCode == "APEX-BUILD", ct);
        if (company is null) return;

        if (await db.Materials.IgnoreQueryFilters().AnyAsync(m => m.CompanyId == company.Id, ct))
            return;

        var siteA = await db.Sites.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.CompanyId == company.Id && s.SiteCode == "SITE-THN-01", ct);
        var contractor = await db.Contractors.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.CompanyId == company.Id && c.ContractorCode == "CON-001", ct);
        if (siteA is null || contractor is null) return;

        var users = await db.Users.IgnoreQueryFilters()
            .Where(u => u.CompanyId == company.Id)
            .ToListAsync(ct);

        var pm = users.FirstOrDefault(u => u.Role == UserRole.ProjectManager);
        var eng = users.FirstOrDefault(u => u.Role == UserRole.SiteEngineer);
        if (pm is null || eng is null) return;

        var cement = new Material
        {
            CompanyId = company.Id,
            MaterialCode = "MAT-CEM-OPC53",
            Name = "OPC 53 Grade Cement (50kg Bag)",
            Category = "Cement",
            Unit = "Bags",
            ReorderLevel = 100m,
            StandardRate = 385m,
            HsnCode = "25232910"
        };
        var steel = new Material
        {
            CompanyId = company.Id,
            MaterialCode = "MAT-STL-FE550D",
            Name = "TMT Steel Fe550D 12mm",
            Category = "Steel",
            Unit = "MT",
            ReorderLevel = 5m,
            StandardRate = 64500m,
            HsnCode = "72142090"
        };
        var sand = new Material
        {
            CompanyId = company.Id,
            MaterialCode = "MAT-SND-CRS",
            Name = "M-Sand / Crushed River Sand",
            Category = "Aggregates",
            Unit = "Cu.M.",
            ReorderLevel = 15m,
            StandardRate = 1850m,
            HsnCode = "25051019"
        };
        var aac = new Material
        {
            CompanyId = company.Id,
            MaterialCode = "MAT-BLK-AAC150",
            Name = "150mm AAC Blocks",
            Category = "Masonry",
            Unit = "Nos",
            ReorderLevel = 500m,
            StandardRate = 58m,
            HsnCode = "68101190"
        };

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Submitted PR created by ENG-101 (ready for Maker-Checker testing)
        var pr1 = new MaterialRequisition
        {
            CompanyId = company.Id,
            SiteId = siteA.Id,
            RequisitionNumber = "PR-THN-2026-001",
            RequestDate = today.AddDays(-2),
            RequiredByDate = today.AddDays(4),
            Purpose = "Upcoming 2nd floor slab pour & column starters",
            Status = MaterialRequisitionStatus.Submitted,
            RequestedByUserId = eng.Id,
            SubmittedAtUtc = DateTime.UtcNow.AddDays(-2),
            Lines =
            [
                new MaterialRequisitionLine { CompanyId = company.Id, MaterialId = cement.Id, RequestedQuantity = 250m, Notes = "Prefer fresh batch" },
                new MaterialRequisitionLine { CompanyId = company.Id, MaterialId = sand.Id, RequestedQuantity = 20m }
            ]
        };

        // Partially received PO (80 bags of cement still open; GST % is illustrative/configurable)
        var poLineCement = new PurchaseOrderLine
        {
            CompanyId = company.Id,
            MaterialId = cement.Id,
            OrderedQuantity = 300m,
            ReceivedQuantity = 220m,
            UnitRate = 380m
        };
        var poLineSteel = new PurchaseOrderLine
        {
            CompanyId = company.Id,
            MaterialId = steel.Id,
            OrderedQuantity = 6m,
            ReceivedQuantity = 6m,
            UnitRate = 64000m
        };

        var subTotal = (300m * 380m) + (6m * 64000m); // 4,98,000
        var gstAmount = Math.Round(subTotal * 18m / 100m, 2, MidpointRounding.AwayFromZero); // 89,640

        var po1 = new PurchaseOrder
        {
            CompanyId = company.Id,
            SiteId = siteA.Id,
            PoNumber = "PO-THN-2026-001",
            OrderDate = today.AddDays(-18),
            ExpectedDeliveryDate = today.AddDays(-12),
            SupplierName = "Sahyadri BuildMart Thane",
            SupplierPhone = "9822200010",
            SupplierGstNumber = "27AADCS7788K1Z1",
            GstPercent = 18.00m,
            SubTotalAmount = subTotal,
            GstAmount = gstAmount,
            TotalAmount = subTotal + gstAmount,
            Status = PurchaseOrderStatus.PartiallyReceived,
            Notes = "Deliver in staggered batches as space permits",
            CreatedByUserId = pm.Id,
            IssuedAtUtc = DateTime.UtcNow.AddDays(-18),
            Lines = [poLineCement, poLineSteel]
        };

        var grn1 = new GoodsReceiptNote
        {
            CompanyId = company.Id,
            SiteId = siteA.Id,
            PurchaseOrderId = po1.Id,
            GrnNumber = "GRN-THN-2026-001",
            ReceivedDate = today.AddDays(-14),
            SupplierName = po1.SupplierName,
            ChallanNumber = "CH-8841",
            VehicleNumber = "MH-04-DK-4412",
            Remarks = "Batch 1 unloaded at Tower A store shed",
            IdempotencyKey = "seed-grn-thn-001",
            ReceivedByUserId = eng.Id,
            Lines =
            [
                new GoodsReceiptLine { CompanyId = company.Id, PurchaseOrderLineId = poLineCement.Id, MaterialId = cement.Id, ReceivedQuantity = 220m, UnitRate = 380m, BatchOrLot = "OPC-W48" },
                new GoodsReceiptLine { CompanyId = company.Id, PurchaseOrderLineId = poLineSteel.Id, MaterialId = steel.Id, ReceivedQuantity = 6m, UnitRate = 64000m, BatchOrLot = "STL-2026-A" }
            ]
        };

        var con1 = new MaterialConsumption
        {
            CompanyId = company.Id,
            SiteId = siteA.Id,
            MaterialId = cement.Id,
            ContractorId = contractor.Id,
            ConsumptionNumber = "CON-THN-2026-001",
            ConsumptionDate = today.AddDays(-5),
            Quantity = 145m,
            WorkZoneOrFloor = "Tower A — 1st Floor Podium",
            Purpose = "Column concreting & podium beam casting",
            IdempotencyKey = "seed-con-thn-001",
            RecordedByUserId = eng.Id
        };
        var con2 = new MaterialConsumption
        {
            CompanyId = company.Id,
            SiteId = siteA.Id,
            MaterialId = steel.Id,
            ContractorId = contractor.Id,
            ConsumptionNumber = "CON-THN-2026-002",
            ConsumptionDate = today.AddDays(-3),
            Quantity = 0.500m,
            WorkZoneOrFloor = "Tower A — 2nd Floor Columns",
            Purpose = "Column starter reinforcement cages",
            IdempotencyKey = "seed-con-thn-002",
            RecordedByUserId = eng.Id
        };

        // Cement: 220 - 145 = 75 Bags (below 100 reorder threshold -> live low-stock alert)
        // Steel:  6.0 - 0.5 = 5.5 MT (above 5.0 reorder threshold)
        var balCement = new SiteStockBalance
        {
            CompanyId = company.Id,
            SiteId = siteA.Id,
            MaterialId = cement.Id,
            QuantityOnHand = 75m,
            AverageUnitCost = 380m
        };
        var balSteel = new SiteStockBalance
        {
            CompanyId = company.Id,
            SiteId = siteA.Id,
            MaterialId = steel.Id,
            QuantityOnHand = 5.5m,
            AverageUnitCost = 64000m
        };

        var ledger = new[]
        {
            new StockLedgerEntry
            {
                CompanyId = company.Id, SiteId = siteA.Id, MaterialId = cement.Id,
                MovementType = StockMovementType.GrnReceipt, QuantityDelta = 220m, BalanceAfter = 220m,
                UnitCost = 380m, MovementDate = grn1.ReceivedDate, ReferenceType = "GoodsReceiptNote",
                ReferenceId = grn1.Id, ReferenceNumber = grn1.GrnNumber, Remarks = "Challan CH-8841",
                RecordedByUserId = eng.Id
            },
            new StockLedgerEntry
            {
                CompanyId = company.Id, SiteId = siteA.Id, MaterialId = steel.Id,
                MovementType = StockMovementType.GrnReceipt, QuantityDelta = 6m, BalanceAfter = 6m,
                UnitCost = 64000m, MovementDate = grn1.ReceivedDate, ReferenceType = "GoodsReceiptNote",
                ReferenceId = grn1.Id, ReferenceNumber = grn1.GrnNumber, Remarks = "Challan CH-8841",
                RecordedByUserId = eng.Id
            },
            new StockLedgerEntry
            {
                CompanyId = company.Id, SiteId = siteA.Id, MaterialId = cement.Id,
                MovementType = StockMovementType.Consumption, QuantityDelta = -145m, BalanceAfter = 75m,
                UnitCost = 380m, MovementDate = con1.ConsumptionDate, ReferenceType = "MaterialConsumption",
                ReferenceId = con1.Id, ReferenceNumber = con1.ConsumptionNumber, Remarks = con1.Purpose,
                RecordedByUserId = eng.Id
            },
            new StockLedgerEntry
            {
                CompanyId = company.Id, SiteId = siteA.Id, MaterialId = steel.Id,
                MovementType = StockMovementType.Consumption, QuantityDelta = -0.500m, BalanceAfter = 5.5m,
                UnitCost = 64000m, MovementDate = con2.ConsumptionDate, ReferenceType = "MaterialConsumption",
                ReferenceId = con2.Id, ReferenceNumber = con2.ConsumptionNumber, Remarks = con2.Purpose,
                RecordedByUserId = eng.Id
            }
        };

        db.Materials.AddRange(cement, steel, sand, aac);
        db.MaterialRequisitions.Add(pr1);
        db.PurchaseOrders.Add(po1);
        db.GoodsReceiptNotes.Add(grn1);
        db.MaterialConsumptions.AddRange(con1, con2);
        db.SiteStockBalances.AddRange(balCement, balSteel);
        db.StockLedgerEntries.AddRange(ledger);

        await db.SaveChangesAsync(ct);
    }
}