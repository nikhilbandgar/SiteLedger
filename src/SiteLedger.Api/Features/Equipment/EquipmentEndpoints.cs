using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Equipment;

public sealed record UpsertEquipmentRequest(
    string? EquipmentCode,
    string Name,
    string Category,
    string? MakeModel,
    string? RegistrationNumber,
    string? OwnershipType,
    Guid? RentalVendorId,
    string? RentalVendorName,
    DateOnly? PurchaseDate,
    decimal PurchaseCost,
    decimal HourlyRate,
    decimal DailyRentalRate,
    string? Status,
    decimal CurrentMeterHours,
    DateOnly? LastServiceDate,
    DateOnly? NextServiceDueDate,
    decimal? NextServiceDueHours,
    string? Notes);

public sealed record DeployEquipmentRequest(
    Guid SiteId,
    DateOnly DeployedFrom,
    string? OperatorName,
    decimal? DailyRateSnapshot,
    string? Notes);

public sealed record DemobilizeEquipmentRequest(
    DateOnly DeployedTo,
    string? Notes);

public sealed record CreateUsageLogRequest(
    Guid EquipmentId,
    Guid SiteId,
    DateOnly LogDate,
    decimal? StartMeterHours,
    decimal? EndMeterHours,
    decimal RunningHours,
    decimal IdleHours,
    decimal FuelLiters,
    decimal FuelRatePerLiter,
    decimal? UsageOrRentalCostOverride,
    string? OperatorName,
    string? WorkDescription);

public sealed record CreateMaintenanceRequest(
    Guid EquipmentId,
    Guid? SiteId,
    string? MaintenanceType,
    string? Status,
    DateOnly ServiceDate,
    DateOnly? CompletedDate,
    decimal? MeterHoursAtService,
    DateOnly? NextDueDate,
    decimal? NextDueHours,
    string? WorkshopOrVendor,
    decimal Cost,
    string Description);

public sealed record CompleteMaintenanceRequest(
    DateOnly CompletedDate,
    decimal Cost,
    decimal? MeterHoursAtService,
    DateOnly? NextDueDate,
    decimal? NextDueHours,
    string? WorkshopOrVendor,
    string? Description);

public static class EquipmentEndpoints
{
    private static readonly string[] ManageRoles =
    [
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.ProjectManager),
        nameof(UserRole.PurchaseManager),
        nameof(UserRole.Storekeeper)
    ];

    private static readonly string[] LogRoles =
    [
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.ProjectManager),
        nameof(UserRole.SiteEngineer),
        nameof(UserRole.Storekeeper)
    ];

    private static decimal Round2(decimal v) =>
        Math.Round(v, 2, MidpointRounding.AwayFromZero);

    private static string? Clean(string? v) =>
        string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private static bool TryParseEnum<TEnum>(string? raw, TEnum fallback, out TEnum parsed)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            parsed = fallback;
            return true;
        }
        return Enum.TryParse(raw.Trim(), ignoreCase: true, out parsed) && Enum.IsDefined(parsed);
    }

    private static async Task<int> GetNextSeqAsync(
        IQueryable<string> existing, string stem, CancellationToken ct)
    {
        var codes = await existing.Where(c => c.StartsWith(stem)).ToListAsync(ct);
        var max = 0;
        foreach (var c in codes)
        {
            if (c.Length > stem.Length && int.TryParse(c[stem.Length..], out var n) && n > max)
                max = n;
        }
        return max + 1;
    }

    public static IEndpointRouteBuilder MapEquipmentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/equipment")
            .WithTags("Equipment & Machinery")
            .RequireAuthorization();

        // 1. KPI Summary
        group.MapGet("/summary", async (Guid? siteId, SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow.AddMinutes(330));

            var eqQ = db.Equipments.AsNoTracking().Where(e => !e.IsDeleted && e.IsActive);
            if (siteId.HasValue) eqQ = eqQ.Where(e => e.CurrentSiteId == siteId.Value);

            var fleet = await eqQ.Select(e => new
            {
                e.Id,
                e.OwnershipType,
                e.Status,
                e.CurrentMeterHours,
                e.NextServiceDueDate,
                e.NextServiceDueHours
            }).ToListAsync(ct);

            var logQ = db.EquipmentUsageLogs.AsNoTracking().AsQueryable();
            if (siteId.HasValue) logQ = logQ.Where(l => l.SiteId == siteId.Value);

            var logTotals = await logQ.GroupBy(_ => 1).Select(g => new
            {
                Hours = g.Sum(x => x.RunningHours),
                FuelLiters = g.Sum(x => x.FuelLiters),
                FuelCost = g.Sum(x => x.FuelCost),
                UsageCost = g.Sum(x => x.UsageOrRentalCost)
            }).FirstOrDefaultAsync(ct);

            var maintQ = db.EquipmentMaintenanceLogs.AsNoTracking().AsQueryable();
            if (siteId.HasValue) maintQ = maintQ.Where(m => m.SiteId == siteId.Value);

            var openMaint = await maintQ.CountAsync(
                m => m.Status == EquipmentMaintenanceStatus.Scheduled || m.Status == EquipmentMaintenanceStatus.InProgress, ct);
            var maintCost = await maintQ
                .Where(m => m.Status != EquipmentMaintenanceStatus.Cancelled)
                .SumAsync(m => (decimal?)m.Cost, ct) ?? 0m;

            var serviceDueCount = fleet.Count(e =>
                (e.NextServiceDueDate.HasValue && e.NextServiceDueDate.Value <= today.AddDays(7)) ||
                (e.NextServiceDueHours.HasValue && e.CurrentMeterHours >= e.NextServiceDueHours.Value));

            return Results.Ok(new
            {
                totalFleet = fleet.Count,
                ownedCount = fleet.Count(e => e.OwnershipType == EquipmentOwnershipType.Owned),
                rentedCount = fleet.Count(e => e.OwnershipType == EquipmentOwnershipType.Rented),
                deployedCount = fleet.Count(e => e.Status == EquipmentStatus.Deployed),
                availableCount = fleet.Count(e => e.Status == EquipmentStatus.Available),
                underMaintenanceCount = fleet.Count(e => e.Status == EquipmentStatus.UnderMaintenance),
                serviceDueCount,
                openMaintenanceTickets = openMaint,
                totalRunningHours = Round2(logTotals?.Hours ?? 0m),
                totalFuelLiters = Round2(logTotals?.FuelLiters ?? 0m),
                totalFuelCost = Round2(logTotals?.FuelCost ?? 0m),
                totalUsageOrRentalCost = Round2(logTotals?.UsageCost ?? 0m),
                totalMaintenanceCost = Round2(maintCost),
                totalEquipmentSpend = Round2((logTotals?.FuelCost ?? 0m) + (logTotals?.UsageCost ?? 0m) + maintCost)
            });
        });

        // 2. List Equipment Fleet
        group.MapGet("", async (
            Guid? siteId,
            string? status,
            string? ownershipType,
            string? search,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow.AddMinutes(330));
            var q = db.Equipments.AsNoTracking()
                .Include(e => e.CurrentSite)
                .Where(e => !e.IsDeleted);

            if (siteId.HasValue) q = q.Where(e => e.CurrentSiteId == siteId.Value);

            if (!string.IsNullOrWhiteSpace(status) &&
                Enum.TryParse<EquipmentStatus>(status.Trim(), true, out var st))
                q = q.Where(e => e.Status == st);

            if (!string.IsNullOrWhiteSpace(ownershipType) &&
                Enum.TryParse<EquipmentOwnershipType>(ownershipType.Trim(), true, out var own))
                q = q.Where(e => e.OwnershipType == own);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLowerInvariant();
                q = q.Where(e =>
                    e.EquipmentCode.ToLower().Contains(term) ||
                    e.Name.ToLower().Contains(term) ||
                    e.Category.ToLower().Contains(term) ||
                    (e.RegistrationNumber != null && e.RegistrationNumber.ToLower().Contains(term)));
            }

            var items = await q.OrderBy(e => e.EquipmentCode).ToListAsync(ct);
            var ids = items.Select(e => e.Id).ToList();

            var usageByEq = (await db.EquipmentUsageLogs.AsNoTracking()
                .Where(l => ids.Contains(l.EquipmentId))
                .GroupBy(l => l.EquipmentId)
                .Select(g => new
                {
                    EquipmentId = g.Key,
                    Hours = g.Sum(x => x.RunningHours),
                    FuelCost = g.Sum(x => x.FuelCost),
                    UsageCost = g.Sum(x => x.UsageOrRentalCost)
                })
                .ToListAsync(ct))
                .ToDictionary(x => x.EquipmentId);

            var maintByEq = (await db.EquipmentMaintenanceLogs.AsNoTracking()
                .Where(m => ids.Contains(m.EquipmentId) && m.Status != EquipmentMaintenanceStatus.Cancelled)
                .GroupBy(m => m.EquipmentId)
                .Select(g => new { EquipmentId = g.Key, Cost = g.Sum(x => x.Cost) })
                .ToListAsync(ct))
                .ToDictionary(x => x.EquipmentId, x => x.Cost);

            var rows = items.Select(e =>
            {
                usageByEq.TryGetValue(e.Id, out var u);
                maintByEq.TryGetValue(e.Id, out var mCost);
                var serviceDue =
                    (e.NextServiceDueDate.HasValue && e.NextServiceDueDate.Value <= today.AddDays(7)) ||
                    (e.NextServiceDueHours.HasValue && e.CurrentMeterHours >= e.NextServiceDueHours.Value);

                return new
                {
                    e.Id,
                    e.EquipmentCode,
                    e.Name,
                    e.Category,
                    e.MakeModel,
                    e.RegistrationNumber,
                    ownershipType = e.OwnershipType.ToString(),
                    e.RentalVendorId,
                    e.RentalVendorName,
                    e.PurchaseDate,
                    e.PurchaseCost,
                    e.HourlyRate,
                    e.DailyRentalRate,
                    status = e.Status.ToString(),
                    e.CurrentSiteId,
                    currentSiteCode = e.CurrentSite?.SiteCode,
                    currentSiteName = e.CurrentSite?.Name,
                    e.CurrentMeterHours,
                    e.LastServiceDate,
                    e.NextServiceDueDate,
                    e.NextServiceDueHours,
                    isServiceDue = serviceDue,
                    totalLoggedHours = Round2(u?.Hours ?? 0m),
                    totalFuelCost = Round2(u?.FuelCost ?? 0m),
                    totalUsageOrRentalCost = Round2(u?.UsageCost ?? 0m),
                    totalMaintenanceCost = Round2(mCost),
                    e.Notes,
                    e.IsActive
                };
            });

            return Results.Ok(rows);
        });

        // 3. Create Equipment
        group.MapPost("", async (
            UpsertEquipmentRequest req,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            if (tenant.CompanyId is null || tenant.UserId is null) return Results.Unauthorized();
            if (string.IsNullOrWhiteSpace(req.Name)) return Results.BadRequest(new { error = "Equipment name is required." });
            if (string.IsNullOrWhiteSpace(req.Category)) return Results.BadRequest(new { error = "Category is required." });

            if (!TryParseEnum(req.OwnershipType, EquipmentOwnershipType.Owned, out var own))
                return Results.BadRequest(new { error = "Invalid ownershipType. Use Owned or Rented." });
            if (!TryParseEnum(req.Status, EquipmentStatus.Available, out var st))
                return Results.BadRequest(new { error = "Invalid status." });

            if (req.RentalVendorId.HasValue && !await db.Vendors.AsNoTracking().AnyAsync(v => v.Id == req.RentalVendorId.Value, ct))
                return Results.BadRequest(new { error = "Selected rental vendor not found." });

            var year = DateTime.UtcNow.AddMinutes(330).Year;
            var stem = $"EQP-{year}-";
            var code = string.IsNullOrWhiteSpace(req.EquipmentCode)
                ? $"{stem}{await GetNextSeqAsync(db.Equipments.AsNoTracking().Select(e => e.EquipmentCode), stem, ct):D3}"
                : req.EquipmentCode.Trim().ToUpperInvariant();

            if (await db.Equipments.AsNoTracking().AnyAsync(e => e.EquipmentCode == code, ct))
                return Results.Conflict(new { error = $"Equipment code '{code}' already exists." });

            var eq = new Domain.Equipment
            {
                CompanyId = tenant.CompanyId.Value,
                EquipmentCode = code,
                Name = req.Name.Trim(),
                Category = req.Category.Trim(),
                MakeModel = Clean(req.MakeModel),
                RegistrationNumber = Clean(req.RegistrationNumber)?.ToUpperInvariant(),
                OwnershipType = own,
                RentalVendorId = req.RentalVendorId,
                RentalVendorName = Clean(req.RentalVendorName),
                PurchaseDate = req.PurchaseDate,
                PurchaseCost = Math.Max(0m, Round2(req.PurchaseCost)),
                HourlyRate = Math.Max(0m, Round2(req.HourlyRate)),
                DailyRentalRate = Math.Max(0m, Round2(req.DailyRentalRate)),
                Status = st,
                CurrentMeterHours = Math.Max(0m, Round2(req.CurrentMeterHours)),
                LastServiceDate = req.LastServiceDate,
                NextServiceDueDate = req.NextServiceDueDate,
                NextServiceDueHours = req.NextServiceDueHours,
                Notes = Clean(req.Notes),
                CreatedByUserId = tenant.UserId.Value
            };

            db.Equipments.Add(eq);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/equipment/{eq.Id}", new { eq.Id, eq.EquipmentCode, eq.Name });
        }).RequireAuthorization(p => p.RequireRole(ManageRoles));

        // 4. Update Equipment
        group.MapPut("/{id:guid}", async (
            Guid id,
            UpsertEquipmentRequest req,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var eq = await db.Equipments.FirstOrDefaultAsync(e => e.Id == id && !e.IsDeleted, ct);
            if (eq is null) return Results.NotFound();
            if (string.IsNullOrWhiteSpace(req.Name)) return Results.BadRequest(new { error = "Equipment name is required." });

            if (!TryParseEnum(req.OwnershipType, eq.OwnershipType, out var own))
                return Results.BadRequest(new { error = "Invalid ownershipType." });
            if (!TryParseEnum(req.Status, eq.Status, out var st))
                return Results.BadRequest(new { error = "Invalid status." });

            eq.Name = req.Name.Trim();
            eq.Category = string.IsNullOrWhiteSpace(req.Category) ? eq.Category : req.Category.Trim();
            eq.MakeModel = Clean(req.MakeModel);
            eq.RegistrationNumber = Clean(req.RegistrationNumber)?.ToUpperInvariant();
            eq.OwnershipType = own;
            eq.RentalVendorId = req.RentalVendorId;
            eq.RentalVendorName = Clean(req.RentalVendorName);
            eq.PurchaseDate = req.PurchaseDate;
            eq.PurchaseCost = Math.Max(0m, Round2(req.PurchaseCost));
            eq.HourlyRate = Math.Max(0m, Round2(req.HourlyRate));
            eq.DailyRentalRate = Math.Max(0m, Round2(req.DailyRentalRate));
            eq.Status = st;
            eq.CurrentMeterHours = Math.Max(0m, Round2(req.CurrentMeterHours));
            eq.LastServiceDate = req.LastServiceDate;
            eq.NextServiceDueDate = req.NextServiceDueDate;
            eq.NextServiceDueHours = req.NextServiceDueHours;
            eq.Notes = Clean(req.Notes);
            eq.UpdatedAtUtc = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);
            return Results.Ok(new { eq.Id, eq.EquipmentCode, status = eq.Status.ToString() });
        }).RequireAuthorization(p => p.RequireRole(ManageRoles));

        // 5. Deploy / Mobilize Equipment to a Site
        group.MapPost("/{id:guid}/deploy", async (
            Guid id,
            DeployEquipmentRequest req,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            if (tenant.CompanyId is null || tenant.UserId is null) return Results.Unauthorized();

            var eq = await db.Equipments.FirstOrDefaultAsync(e => e.Id == id && !e.IsDeleted, ct);
            if (eq is null) return Results.NotFound();
            if (eq.Status == EquipmentStatus.Retired)
                return Results.Conflict(new { error = "Retired equipment cannot be deployed." });

            if (!await db.Sites.AsNoTracking().AnyAsync(s => s.Id == req.SiteId && !s.IsDeleted, ct))
                return Results.BadRequest(new { error = "Target site not found." });

            // Close any active deployment
            var openDeps = await db.EquipmentDeployments
                .Where(d => d.EquipmentId == eq.Id && d.DeployedTo == null)
                .ToListAsync(ct);
            foreach (var d in openDeps)
            {
                d.DeployedTo = req.DeployedFrom;
                d.UpdatedAtUtc = DateTime.UtcNow;
            }

            var dep = new EquipmentDeployment
            {
                CompanyId = tenant.CompanyId.Value,
                EquipmentId = eq.Id,
                SiteId = req.SiteId,
                DeployedFrom = req.DeployedFrom,
                OperatorName = Clean(req.OperatorName),
                DailyRateSnapshot = Round2(req.DailyRateSnapshot ?? eq.DailyRentalRate),
                Notes = Clean(req.Notes),
                RecordedByUserId = tenant.UserId.Value
            };

            eq.CurrentSiteId = req.SiteId;
            if (eq.Status != EquipmentStatus.UnderMaintenance)
                eq.Status = EquipmentStatus.Deployed;
            eq.UpdatedAtUtc = DateTime.UtcNow;

            db.EquipmentDeployments.Add(dep);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/equipment/{eq.Id}/deployments/{dep.Id}", new
            {
                dep.Id,
                eq.EquipmentCode,
                eq.CurrentSiteId,
                status = eq.Status.ToString()
            });
        }).RequireAuthorization(p => p.RequireRole(ManageRoles));

        // 6. Demobilize / Return Equipment to Yard
        group.MapPost("/{id:guid}/demobilize", async (
            Guid id,
            DemobilizeEquipmentRequest req,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var eq = await db.Equipments.FirstOrDefaultAsync(e => e.Id == id && !e.IsDeleted, ct);
            if (eq is null) return Results.NotFound();

            var openDeps = await db.EquipmentDeployments
                .Where(d => d.EquipmentId == eq.Id && d.DeployedTo == null)
                .ToListAsync(ct);
            foreach (var d in openDeps)
            {
                d.DeployedTo = req.DeployedTo;
                if (!string.IsNullOrWhiteSpace(req.Notes))
                    d.Notes = string.IsNullOrWhiteSpace(d.Notes) ? req.Notes.Trim() : $"{d.Notes} | {req.Notes.Trim()}";
                d.UpdatedAtUtc = DateTime.UtcNow;
            }

            eq.CurrentSiteId = null;
            if (eq.Status == EquipmentStatus.Deployed)
                eq.Status = EquipmentStatus.Available;
            eq.UpdatedAtUtc = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);
            return Results.Ok(new { eq.Id, eq.EquipmentCode, status = eq.Status.ToString() });
        }).RequireAuthorization(p => p.RequireRole(ManageRoles));

        // 7. List Daily Usage & Fuel Logs
        group.MapGet("/logs", async (
            Guid? siteId,
            Guid? equipmentId,
            DateOnly? from,
            DateOnly? to,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var q = db.EquipmentUsageLogs.AsNoTracking()
                .Include(l => l.Equipment)
                .Include(l => l.Site)
                .AsQueryable();

            if (siteId.HasValue) q = q.Where(l => l.SiteId == siteId.Value);
            if (equipmentId.HasValue) q = q.Where(l => l.EquipmentId == equipmentId.Value);
            if (from.HasValue) q = q.Where(l => l.LogDate >= from.Value);
            if (to.HasValue) q = q.Where(l => l.LogDate <= to.Value);

            var rows = await q
                .OrderByDescending(l => l.LogDate)
                .ThenByDescending(l => l.CreatedAtUtc)
                .Take(200)
                .Select(l => new
                {
                    l.Id,
                    l.LogDate,
                    l.EquipmentId,
                    equipmentCode = l.Equipment.EquipmentCode,
                    equipmentName = l.Equipment.Name,
                    l.SiteId,
                    siteCode = l.Site.SiteCode,
                    siteName = l.Site.Name,
                    l.StartMeterHours,
                    l.EndMeterHours,
                    l.RunningHours,
                    l.IdleHours,
                    l.FuelLiters,
                    l.FuelRatePerLiter,
                    l.FuelCost,
                    l.UsageOrRentalCost,
                    totalDayCost = l.FuelCost + l.UsageOrRentalCost,
                    l.OperatorName,
                    l.WorkDescription
                })
                .ToListAsync(ct);

            return Results.Ok(rows);
        });

        // 8. Record Daily Usage & Fuel Log
        group.MapPost("/logs", async (
            CreateUsageLogRequest req,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            if (tenant.CompanyId is null || tenant.UserId is null) return Results.Unauthorized();

            var eq = await db.Equipments.FirstOrDefaultAsync(e => e.Id == req.EquipmentId && !e.IsDeleted, ct);
            if (eq is null) return Results.BadRequest(new { error = "Equipment not found." });
            if (!await db.Sites.AsNoTracking().AnyAsync(s => s.Id == req.SiteId && !s.IsDeleted, ct))
                return Results.BadRequest(new { error = "Site not found." });

            var runHours = req.RunningHours;
            if (req.StartMeterHours.HasValue && req.EndMeterHours.HasValue)
            {
                if (req.EndMeterHours.Value < req.StartMeterHours.Value)
                    return Results.BadRequest(new { error = "End meter hours cannot be less than start meter hours." });
                if (runHours <= 0m)
                    runHours = req.EndMeterHours.Value - req.StartMeterHours.Value;
            }

            if (runHours < 0m || req.IdleHours < 0m || req.FuelLiters < 0m || req.FuelRatePerLiter < 0m)
                return Results.BadRequest(new { error = "Hours and fuel values cannot be negative." });

            var fuelCost = Round2(req.FuelLiters * req.FuelRatePerLiter);
            decimal usageCost;
            if (req.UsageOrRentalCostOverride.HasValue)
                usageCost = Math.Max(0m, Round2(req.UsageOrRentalCostOverride.Value));
            else if (eq.HourlyRate > 0m)
                usageCost = Round2(runHours * eq.HourlyRate);
            else if (eq.OwnershipType == EquipmentOwnershipType.Rented && eq.DailyRentalRate > 0m)
                usageCost = eq.DailyRentalRate;
            else
                usageCost = 0m;

            var log = new EquipmentUsageLog
            {
                CompanyId = tenant.CompanyId.Value,
                EquipmentId = eq.Id,
                SiteId = req.SiteId,
                LogDate = req.LogDate,
                StartMeterHours = req.StartMeterHours,
                EndMeterHours = req.EndMeterHours,
                RunningHours = Round2(runHours),
                IdleHours = Round2(req.IdleHours),
                FuelLiters = Round2(req.FuelLiters),
                FuelRatePerLiter = Round2(req.FuelRatePerLiter),
                FuelCost = fuelCost,
                UsageOrRentalCost = usageCost,
                OperatorName = Clean(req.OperatorName),
                WorkDescription = Clean(req.WorkDescription),
                RecordedByUserId = tenant.UserId.Value
            };

            if (req.EndMeterHours.HasValue && req.EndMeterHours.Value > eq.CurrentMeterHours)
                eq.CurrentMeterHours = Round2(req.EndMeterHours.Value);
            else if (runHours > 0m)
                eq.CurrentMeterHours = Round2(eq.CurrentMeterHours + runHours);

            eq.UpdatedAtUtc = DateTime.UtcNow;

            db.EquipmentUsageLogs.Add(log);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/equipment/logs/{log.Id}", new
            {
                log.Id,
                log.RunningHours,
                log.FuelCost,
                log.UsageOrRentalCost,
                currentMeterHours = eq.CurrentMeterHours
            });
        }).RequireAuthorization(p => p.RequireRole(LogRoles));

        // 9. List Maintenance Logs
        group.MapGet("/maintenance", async (
            Guid? equipmentId,
            string? status,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var q = db.EquipmentMaintenanceLogs.AsNoTracking()
                .Include(m => m.Equipment)
                .Include(m => m.Site)
                .AsQueryable();

            if (equipmentId.HasValue) q = q.Where(m => m.EquipmentId == equipmentId.Value);
            if (!string.IsNullOrWhiteSpace(status) &&
                Enum.TryParse<EquipmentMaintenanceStatus>(status.Trim(), true, out var st))
                q = q.Where(m => m.Status == st);

            var rows = await q
                .OrderByDescending(m => m.ServiceDate)
                .ThenByDescending(m => m.CreatedAtUtc)
                .Take(200)
                .Select(m => new
                {
                    m.Id,
                    m.EquipmentId,
                    equipmentCode = m.Equipment.EquipmentCode,
                    equipmentName = m.Equipment.Name,
                    m.SiteId,
                    siteCode = m.Site != null ? m.Site.SiteCode : null,
                    maintenanceType = m.MaintenanceType.ToString(),
                    status = m.Status.ToString(),
                    m.ServiceDate,
                    m.CompletedDate,
                    m.MeterHoursAtService,
                    m.NextDueDate,
                    m.NextDueHours,
                    m.WorkshopOrVendor,
                    m.Cost,
                    m.Description
                })
                .ToListAsync(ct);

            return Results.Ok(rows);
        });

        // 10. Log / Schedule Maintenance
        group.MapPost("/maintenance", async (
            CreateMaintenanceRequest req,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            if (tenant.CompanyId is null || tenant.UserId is null) return Results.Unauthorized();
            if (string.IsNullOrWhiteSpace(req.Description))
                return Results.BadRequest(new { error = "Maintenance description is required." });

            if (!TryParseEnum(req.MaintenanceType, EquipmentMaintenanceType.Preventive, out var mType))
                return Results.BadRequest(new { error = "Invalid maintenanceType." });
            if (!TryParseEnum(req.Status, EquipmentMaintenanceStatus.Scheduled, out var mStatus))
                return Results.BadRequest(new { error = "Invalid maintenance status." });

            var eq = await db.Equipments.FirstOrDefaultAsync(e => e.Id == req.EquipmentId && !e.IsDeleted, ct);
            if (eq is null) return Results.BadRequest(new { error = "Equipment not found." });

            var meterAt = req.MeterHoursAtService ?? eq.CurrentMeterHours;
            var log = new EquipmentMaintenanceLog
            {
                CompanyId = tenant.CompanyId.Value,
                EquipmentId = eq.Id,
                SiteId = req.SiteId ?? eq.CurrentSiteId,
                MaintenanceType = mType,
                Status = mStatus,
                ServiceDate = req.ServiceDate,
                CompletedDate = mStatus == EquipmentMaintenanceStatus.Completed ? (req.CompletedDate ?? req.ServiceDate) : req.CompletedDate,
                MeterHoursAtService = Round2(meterAt),
                NextDueDate = req.NextDueDate,
                NextDueHours = req.NextDueHours,
                WorkshopOrVendor = Clean(req.WorkshopOrVendor),
                Cost = Math.Max(0m, Round2(req.Cost)),
                Description = req.Description.Trim(),
                RecordedByUserId = tenant.UserId.Value
            };

            if (mStatus == EquipmentMaintenanceStatus.InProgress)
            {
                eq.Status = EquipmentStatus.UnderMaintenance;
            }
            else if (mStatus == EquipmentMaintenanceStatus.Completed)
            {
                eq.LastServiceDate = log.CompletedDate ?? log.ServiceDate;
                if (req.NextDueDate.HasValue) eq.NextServiceDueDate = req.NextDueDate;
                if (req.NextDueHours.HasValue) eq.NextServiceDueHours = req.NextDueHours;
                if (eq.Status == EquipmentStatus.UnderMaintenance)
                    eq.Status = eq.CurrentSiteId.HasValue ? EquipmentStatus.Deployed : EquipmentStatus.Available;
            }
            eq.UpdatedAtUtc = DateTime.UtcNow;

            db.EquipmentMaintenanceLogs.Add(log);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/equipment/maintenance/{log.Id}", new
            {
                log.Id,
                status = log.Status.ToString(),
                equipmentStatus = eq.Status.ToString()
            });
        }).RequireAuthorization(p => p.RequireRole(LogRoles));

        // 11. Complete Maintenance Ticket
        group.MapPost("/maintenance/{logId:guid}/complete", async (
            Guid logId,
            CompleteMaintenanceRequest req,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var log = await db.EquipmentMaintenanceLogs
                .Include(m => m.Equipment)
                .FirstOrDefaultAsync(m => m.Id == logId, ct);
            if (log is null) return Results.NotFound();
            if (log.Status == EquipmentMaintenanceStatus.Completed)
                return Results.Conflict(new { error = "Maintenance ticket is already completed." });

            log.Status = EquipmentMaintenanceStatus.Completed;
            log.CompletedDate = req.CompletedDate;
            log.Cost = Math.Max(0m, Round2(req.Cost));
            if (req.MeterHoursAtService.HasValue) log.MeterHoursAtService = Round2(req.MeterHoursAtService.Value);
            if (req.NextDueDate.HasValue) log.NextDueDate = req.NextDueDate;
            if (req.NextDueHours.HasValue) log.NextDueHours = req.NextDueHours;
            if (!string.IsNullOrWhiteSpace(req.WorkshopOrVendor)) log.WorkshopOrVendor = req.WorkshopOrVendor.Trim();
            if (!string.IsNullOrWhiteSpace(req.Description)) log.Description = req.Description.Trim();
            log.UpdatedAtUtc = DateTime.UtcNow;

            var eq = log.Equipment;
            eq.LastServiceDate = req.CompletedDate;
            if (req.NextDueDate.HasValue) eq.NextServiceDueDate = req.NextDueDate;
            if (req.NextDueHours.HasValue) eq.NextServiceDueHours = req.NextDueHours;
            if (eq.Status == EquipmentStatus.UnderMaintenance)
                eq.Status = eq.CurrentSiteId.HasValue ? EquipmentStatus.Deployed : EquipmentStatus.Available;
            eq.UpdatedAtUtc = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);
            return Results.Ok(new { log.Id, status = log.Status.ToString(), equipmentStatus = eq.Status.ToString() });
        }).RequireAuthorization(p => p.RequireRole(ManageRoles));

        return app;
    }
}