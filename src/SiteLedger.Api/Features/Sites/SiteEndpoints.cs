using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Sites;

public sealed record UpsertSiteRequest(
    string SiteCode,
    string Name,
    string? ClientName,
    string? Location,
    SiteStatus Status,
    decimal ApprovedBudget,
    DateOnly? StartDate,
    DateOnly? TargetEndDate,
    string? ClientContactPhone = null);

public sealed record AssignUserRequest(Guid UserId);

public sealed record UpdateCompanySettingsRequest(
    string DisplayName,
    string? TaxRegistrationNumber,
    string? Address,
    string? ContactPhone,
    string CurrencyCode,
    decimal DefaultRetentionPercent,
    decimal DefaultTdsPercent);

public sealed class UpsertSiteValidator : AbstractValidator<UpsertSiteRequest>
{
    public UpsertSiteValidator()
    {
        RuleFor(x => x.SiteCode).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.ApprovedBudget).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.TargetEndDate)
            .GreaterThanOrEqualTo(x => x.StartDate)
            .When(x => x.StartDate.HasValue && x.TargetEndDate.HasValue);
        RuleFor(x => x.ClientContactPhone)
            .MaximumLength(25)
            .Must(v =>
            {
                if (string.IsNullOrWhiteSpace(v)) return true;
                if (!v.All(c => char.IsDigit(c) || c is '+' or '-' or ' ' or '(' or ')')) return false;
                var digits = v.Count(char.IsDigit);
                return digits is >= 10 and <= 15;
            })
            .WithMessage("Enter a valid 10 to 15 digit client contact number.");
    }
}

public static class SiteEndpoints
{
    private static string? NormalizePhone(string? v)
    {
        if (string.IsNullOrWhiteSpace(v)) return null;
        var digits = new string(v.Where(char.IsDigit).ToArray());
        return digits.Length == 0 ? null : digits;
    }

    public static IEndpointRouteBuilder MapSiteEndpoints(this IEndpointRouteBuilder app)
    {
        var settingsGroup = app.MapGroup("/api/company/settings")
            .WithTags("Company Settings")
            .RequireAuthorization();

        settingsGroup.MapGet("/", async (SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var settings = await db.CompanySettings.AsNoTracking().FirstOrDefaultAsync(ct);
            return settings is null ? Results.NotFound() : Results.Ok(settings);
        });

        settingsGroup.MapPut("/", async (
            UpdateCompanySettingsRequest req,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var settings = await db.CompanySettings.FirstOrDefaultAsync(ct);
            if (settings is null) return Results.NotFound();

            settings.DisplayName = req.DisplayName.Trim();
            settings.TaxRegistrationNumber = req.TaxRegistrationNumber?.Trim();
            settings.Address = req.Address?.Trim();
            settings.ContactPhone = req.ContactPhone?.Trim();
            settings.CurrencyCode = req.CurrencyCode.Trim().ToUpperInvariant();
            settings.DefaultRetentionPercent = Math.Clamp(req.DefaultRetentionPercent, 0m, 25m);
            settings.DefaultTdsPercent = Math.Clamp(req.DefaultTdsPercent, 0m, 20m);
            settings.UpdatedAtUtc = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);
            return Results.Ok(settings);
        }).RequireAuthorization(PolicyNames.OwnerOnly);

        var group = app.MapGroup("/api/sites").WithTags("Sites").RequireAuthorization();

        group.MapGet("/", async (
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var items = await access.FilterAccessibleSites(db.Sites.AsNoTracking())
                .OrderByDescending(s => s.CreatedAtUtc)
                .Select(s => new
                {
                    s.Id,
                    s.SiteCode,
                    s.Name,
                    s.ClientName,
                    s.ClientContactPhone,
                    s.Location,
                    status = s.Status.ToString(),
                    s.ApprovedBudget,
                    s.StartDate,
                    s.TargetEndDate,
                    boqItemCount = s.BoqItems.Count,
                    documentCount = s.Documents.Count(d => d.UploadStatus == DocumentUploadStatus.Uploaded)
                })
                .ToListAsync(ct);

            return Results.Ok(items);
        });

        // Demonstrates EF Core 10 Named Query Filters: disables SoftDeleteFilter while keeping TenantFilter active
        group.MapGet("/archived", async (SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var archived = await db.Sites
                .IgnoreQueryFilters([FilterNames.SoftDelete])
                .AsNoTracking()
                .Where(s => s.IsDeleted)
                .OrderByDescending(s => s.DeletedAtUtc)
                .Select(s => new { s.Id, s.SiteCode, s.Name, s.DeletedAtUtc })
                .ToListAsync(ct);

            return Results.Ok(archived);
        }).RequireAuthorization(PolicyNames.OwnerOnly);

        group.MapGet("/{id:guid}", async (
            Guid id,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(id, ct))
                return Results.NotFound();

            var site = await db.Sites.AsNoTracking()
                .Where(s => s.Id == id)
                .Select(s => new
                {
                    s.Id,
                    s.SiteCode,
                    s.Name,
                    s.ClientName,
                    s.ClientContactPhone,
                    s.Location,
                    status = s.Status.ToString(),
                    s.ApprovedBudget,
                    s.StartDate,
                    s.TargetEndDate,
                    assignedUsers = s.UserAssignments.Select(a => new
                    {
                        a.UserId,
                        a.User.FullName,
                        a.User.EmployeeCode,
                        role = a.User.Role.ToString()
                    })
                })
                .FirstOrDefaultAsync(ct);

            return site is null ? Results.NotFound() : Results.Ok(site);
        });

        group.MapPost("/", async (
            UpsertSiteRequest req,
            IValidator<UpsertSiteRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            var code = req.SiteCode.Trim().ToUpperInvariant();
            if (await db.Sites.IgnoreQueryFilters([FilterNames.SoftDelete]).AnyAsync(s => s.SiteCode == code, ct))
                return Results.Conflict(new { error = $"Site code '{code}' already exists in this company." });

            var site = new Site
            {
                CompanyId = tenant.CompanyId!.Value,
                SiteCode = code,
                Name = req.Name.Trim(),
                ClientName = req.ClientName?.Trim(),
                ClientContactPhone = NormalizePhone(req.ClientContactPhone),
                Location = req.Location?.Trim(),
                Status = req.Status,
                ApprovedBudget = req.ApprovedBudget,
                StartDate = req.StartDate,
                TargetEndDate = req.TargetEndDate
            };

            db.Sites.Add(site);

            if (tenant.Role == UserRole.ProjectManager)
            {
                db.UserSiteAssignments.Add(new UserSiteAssignment
                {
                    CompanyId = tenant.CompanyId!.Value,
                    UserId = tenant.UserId!.Value,
                    SiteId = site.Id,
                    AssignedByUserId = tenant.UserId!.Value
                });
            }

            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/sites/{site.Id}", new { site.Id, site.SiteCode, site.Name, status = site.Status.ToString() });
        }).RequireAuthorization(PolicyNames.Management);

        group.MapPut("/{id:guid}", async (
            Guid id,
            UpsertSiteRequest req,
            IValidator<UpsertSiteRequest> validator,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (!await access.CanAccessSiteAsync(id, ct))
                return Results.NotFound();

            var site = await db.Sites.FirstOrDefaultAsync(s => s.Id == id, ct);
            if (site is null) return Results.NotFound();

            site.SiteCode = req.SiteCode.Trim().ToUpperInvariant();
            site.Name = req.Name.Trim();
            site.ClientName = req.ClientName?.Trim();
            site.ClientContactPhone = NormalizePhone(req.ClientContactPhone);
            site.Location = req.Location?.Trim();
            site.Status = req.Status;
            site.ApprovedBudget = req.ApprovedBudget;
            site.StartDate = req.StartDate;
            site.TargetEndDate = req.TargetEndDate;
            site.UpdatedAtUtc = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);
            return Results.Ok(new { site.Id, site.SiteCode, site.Name, status = site.Status.ToString() });
        }).RequireAuthorization(PolicyNames.Management);

        group.MapDelete("/{id:guid}", async (Guid id, SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var site = await db.Sites.FirstOrDefaultAsync(s => s.Id == id, ct);
            if (site is null) return Results.NotFound();

            site.IsDeleted = true;
            site.DeletedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization(PolicyNames.OwnerOnly);

        group.MapPost("/{id:guid}/restore", async (Guid id, SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var site = await db.Sites
                .IgnoreQueryFilters([FilterNames.SoftDelete])
                .FirstOrDefaultAsync(s => s.Id == id && s.IsDeleted, ct);
            if (site is null) return Results.NotFound();

            site.IsDeleted = false;
            site.DeletedAtUtc = null;
            site.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { site.Id, site.SiteCode, site.Name });
        }).RequireAuthorization(PolicyNames.OwnerOnly);

        group.MapPost("/{siteId:guid}/assignments", async (
            Guid siteId,
            AssignUserRequest req,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var siteExists = await db.Sites.AnyAsync(s => s.Id == siteId, ct);
            var userExists = await db.Users.AnyAsync(u => u.Id == req.UserId && u.IsActive, ct);
            if (!siteExists || !userExists) return Results.NotFound();

            var existing = await db.UserSiteAssignments
                .IgnoreQueryFilters([FilterNames.SoftDelete])
                .FirstOrDefaultAsync(a => a.SiteId == siteId && a.UserId == req.UserId, ct);

            if (existing is not null)
            {
                existing.IsDeleted = false;
                existing.DeletedAtUtc = null;
                existing.AssignedAtUtc = DateTime.UtcNow;
                existing.AssignedByUserId = tenant.UserId!.Value;
            }
            else
            {
                db.UserSiteAssignments.Add(new UserSiteAssignment
                {
                    CompanyId = tenant.CompanyId!.Value,
                    SiteId = siteId,
                    UserId = req.UserId,
                    AssignedByUserId = tenant.UserId!.Value
                });
            }

            await db.SaveChangesAsync(ct);
            return Results.Ok(new { siteId, req.UserId });
        }).RequireAuthorization(PolicyNames.OwnerOnly);

        group.MapDelete("/{siteId:guid}/assignments/{userId:guid}", async (
            Guid siteId,
            Guid userId,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var existing = await db.UserSiteAssignments
                .FirstOrDefaultAsync(a => a.SiteId == siteId && a.UserId == userId, ct);
            if (existing is null) return Results.NotFound();

            existing.IsDeleted = true;
            existing.DeletedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization(PolicyNames.OwnerOnly);

        return app;
    }
}