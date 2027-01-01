using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Projects;

public sealed record UpsertProjectRequest(
    string? ProjectCode,
    string Name,
    string? Description,
    string? ClientName,
    string? ClientContactPhone,
    string? ClientEmail,
    string? Location,
    string? Address,
    ProjectStatus Status,
    decimal ApprovedBudget,
    decimal CompletionPercent,
    DateOnly? StartDate,
    DateOnly? TargetEndDate);

public sealed record UpsertMilestoneRequest(
    string Title,
    string? Description,
    DateOnly? DueDate,
    decimal WeightPercent,
    decimal CompletionPercent,
    bool IsCompleted);

public sealed record AssignProjectUserRequest(Guid UserId);

public sealed class UpsertProjectValidator : AbstractValidator<UpsertProjectRequest>
{
    public UpsertProjectValidator()
    {
        RuleFor(x => x.ProjectCode).MaximumLength(32).When(x => !string.IsNullOrWhiteSpace(x.ProjectCode));
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.ClientEmail).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.ClientEmail));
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
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.ApprovedBudget).GreaterThanOrEqualTo(0);
        RuleFor(x => x.CompletionPercent).InclusiveBetween(0m, 100m);
        RuleFor(x => x.TargetEndDate)
            .GreaterThanOrEqualTo(x => x.StartDate)
            .When(x => x.StartDate.HasValue && x.TargetEndDate.HasValue);
    }
}

public sealed class UpsertMilestoneValidator : AbstractValidator<UpsertMilestoneRequest>
{
    public UpsertMilestoneValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.WeightPercent).InclusiveBetween(0m, 100m);
        RuleFor(x => x.CompletionPercent).InclusiveBetween(0m, 100m);
    }
}

public static class ProjectEndpoints
{
    private static string? NormalizePhone(string? v)
    {
        if (string.IsNullOrWhiteSpace(v)) return null;
        var digits = new string(v.Where(char.IsDigit).ToArray());
        return digits.Length == 0 ? null : digits;
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException pg && pg.SqlState == PostgresErrorCodes.UniqueViolation;

    private static async Task<string> GenerateProjectCodeAsync(SiteLedgerDbContext db, CancellationToken ct)
    {
        var year = DateTime.UtcNow.Year;
        var prefix = $"PRJ-{year}-";
        var existing = await db.Projects
            .IgnoreQueryFilters([FilterNames.SoftDelete])
            .AsNoTracking()
            .Where(p => p.ProjectCode.StartsWith(prefix))
            .Select(p => p.ProjectCode)
            .ToListAsync(ct);

        var maxNum = 0;
        foreach (var code in existing)
        {
            if (int.TryParse(code[prefix.Length..], out var n) && n > maxNum)
                maxNum = n;
        }
        return $"{prefix}{(maxNum + 1):D3}";
    }
    private static async Task<decimal> RecalculateProjectProgressAsync(
        SiteLedgerDbContext db,
        Guid projectId,
        CancellationToken ct)
    {
        var milestones = await db.ProjectMilestones
            .AsNoTracking()
            .Where(m => m.ProjectId == projectId)
            .Select(m => new { m.WeightPercent, m.CompletionPercent, m.IsCompleted })
            .ToListAsync(ct);

        decimal progress;
        if (milestones.Count == 0)
        {
            progress = 0m;
        }
        else
        {
            var totalWeight = milestones.Sum(m => m.WeightPercent);
            progress = totalWeight > 0m
                ? milestones.Sum(m => m.WeightPercent * ((m.IsCompleted ? 100m : m.CompletionPercent) / 100m))
                : milestones.Average(m => m.IsCompleted ? 100m : m.CompletionPercent);
        }

        progress = Math.Clamp(Math.Round(progress, 2, MidpointRounding.AwayFromZero), 0m, 100m);

        var project = await db.Projects.FirstOrDefaultAsync(p => p.Id == projectId, ct);
        if (project is not null)
        {
            project.CompletionPercent = progress;
            project.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }

        return progress;
    }

    public static IEndpointRouteBuilder MapProjectEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/projects").WithTags("Projects").RequireAuthorization();

        group.MapGet("/", async (
            ProjectStatus? status,
            string? search,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var query = db.Projects.AsNoTracking();
            if (status.HasValue) query = query.Where(p => p.Status == status.Value);
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(p =>
                    p.ProjectCode.ToLower().Contains(term) ||
                    p.Name.ToLower().Contains(term) ||
                    (p.ClientName != null && p.ClientName.ToLower().Contains(term)));
            }

            var items = await query
                .OrderByDescending(p => p.CreatedAtUtc)
                .Select(p => new
                {
                    p.Id,
                    p.ProjectCode,
                    p.Name,
                    p.Description,
                    p.ClientName,
                    p.ClientContactPhone,
                    p.ClientEmail,
                    p.Location,
                    p.Address,
                    status = p.Status.ToString(),
                    p.ApprovedBudget,
                    p.CompletionPercent,
                    p.StartDate,
                    p.TargetEndDate,
                    siteCount = p.Sites.Count,
                    milestoneCount = p.Milestones.Count,
                    completedMilestoneCount = p.Milestones.Count(m => m.IsCompleted),
                    assignedCount = p.Assignments.Count
                })
                .ToListAsync(ct);

            return Results.Ok(items);
        });

        group.MapGet("/{id:guid}", async (Guid id, SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var project = await db.Projects.AsNoTracking()
                .Where(p => p.Id == id)
                .Select(p => new
                {
                    p.Id,
                    p.ProjectCode,
                    p.Name,
                    p.Description,
                    p.ClientName,
                    p.ClientContactPhone,
                    p.ClientEmail,
                    p.Location,
                    p.Address,
                    status = p.Status.ToString(),
                    p.ApprovedBudget,
                    p.CompletionPercent,
                    p.StartDate,
                    p.TargetEndDate,
                    sites = p.Sites.Select(s => new { s.Id, s.SiteCode, s.Name, status = s.Status.ToString(), s.ApprovedBudget }),
                    milestones = p.Milestones.OrderBy(m => m.DueDate).Select(m => new
                    {
                        m.Id,
                        m.Title,
                        m.Description,
                        m.DueDate,
                        m.WeightPercent,
                        m.CompletionPercent,
                        m.IsCompleted,
                        m.CompletedAtUtc
                    }),
                    assignments = p.Assignments.Select(a => new
                    {
                        a.UserId,
                        a.User.FullName,
                        a.User.EmployeeCode,
                        role = a.User.Role.ToString()
                    })
                })
                .FirstOrDefaultAsync(ct);

            return project is null ? Results.NotFound() : Results.Ok(project);
        });

        group.MapPost("/", async (
            UpsertProjectRequest req,
            IValidator<UpsertProjectRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            var code = string.IsNullOrWhiteSpace(req.ProjectCode)
                ? await GenerateProjectCodeAsync(db, ct)
                : req.ProjectCode.Trim().ToUpperInvariant();

            if (await db.Projects.IgnoreQueryFilters([FilterNames.SoftDelete]).AnyAsync(p => p.ProjectCode == code, ct))
                return Results.Conflict(new { error = $"Project code '{code}' already exists." });

            var project = new Project
            {
                CompanyId = tenant.CompanyId!.Value,
                ProjectCode = code,
                Name = req.Name.Trim(),
                Description = req.Description?.Trim(),
                ClientName = req.ClientName?.Trim(),
                ClientContactPhone = NormalizePhone(req.ClientContactPhone),
                ClientEmail = req.ClientEmail?.Trim(),
                Location = req.Location?.Trim(),
                Address = req.Address?.Trim(),
                Status = req.Status,
                ApprovedBudget = req.ApprovedBudget,
                CompletionPercent = req.CompletionPercent,
                StartDate = req.StartDate,
                TargetEndDate = req.TargetEndDate
            };

            db.Projects.Add(project);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                return Results.Conflict(new { error = $"Project code '{code}' already exists." });
            }

            return Results.Created($"/api/projects/{project.Id}", new
            {
                project.Id,
                project.ProjectCode,
                project.Name,
                status = project.Status.ToString()
            });
        }).RequireAuthorization(PolicyNames.Management);

        group.MapPut("/{id:guid}", async (
            Guid id,
            UpsertProjectRequest req,
            IValidator<UpsertProjectRequest> validator,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            var project = await db.Projects.FirstOrDefaultAsync(p => p.Id == id, ct);
            if (project is null) return Results.NotFound();

            if (!string.IsNullOrWhiteSpace(req.ProjectCode))
            {
                var nextCode = req.ProjectCode.Trim().ToUpperInvariant();
                if (nextCode != project.ProjectCode &&
                    await db.Projects.IgnoreQueryFilters([FilterNames.SoftDelete]).AnyAsync(p => p.ProjectCode == nextCode, ct))
                    return Results.Conflict(new { error = $"Project code '{nextCode}' already exists." });
                project.ProjectCode = nextCode;
            }

            project.Name = req.Name.Trim();
            project.Description = req.Description?.Trim();
            project.ClientName = req.ClientName?.Trim();
            project.ClientContactPhone = NormalizePhone(req.ClientContactPhone);
            project.ClientEmail = req.ClientEmail?.Trim();
            project.Location = req.Location?.Trim();
            project.Address = req.Address?.Trim();
            project.Status = req.Status;
            project.ApprovedBudget = req.ApprovedBudget;
            if (!await db.ProjectMilestones.AnyAsync(m => m.ProjectId == id, ct))
            {
                project.CompletionPercent = req.CompletionPercent;
            }
            project.StartDate = req.StartDate;
            project.TargetEndDate = req.TargetEndDate;
            project.UpdatedAtUtc = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);
            return Results.Ok(new { project.Id, project.ProjectCode, project.Name, status = project.Status.ToString() });
        }).RequireAuthorization(PolicyNames.Management);

        group.MapDelete("/{id:guid}", async (Guid id, SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var project = await db.Projects.FirstOrDefaultAsync(p => p.Id == id, ct);
            if (project is null) return Results.NotFound();

            project.IsDeleted = true;
            project.DeletedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization(PolicyNames.OwnerOnly);

        group.MapPost("/{projectId:guid}/sites/{siteId:guid}", async (
            Guid projectId,
            Guid siteId,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            if (!await db.Projects.AnyAsync(p => p.Id == projectId, ct)) return Results.NotFound();
            var site = await db.Sites.FirstOrDefaultAsync(s => s.Id == siteId, ct);
            if (site is null) return Results.NotFound();

            site.ProjectId = projectId;
            site.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { projectId, siteId });
        }).RequireAuthorization(PolicyNames.Management);

        group.MapPost("/{projectId:guid}/milestones", async (
            Guid projectId,
            UpsertMilestoneRequest req,
            IValidator<UpsertMilestoneRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            if (!await db.Projects.AnyAsync(p => p.Id == projectId, ct)) return Results.NotFound();

            var milestone = new ProjectMilestone
            {
                CompanyId = tenant.CompanyId!.Value,
                ProjectId = projectId,
                Title = req.Title.Trim(),
                Description = req.Description?.Trim(),
                DueDate = req.DueDate,
                WeightPercent = req.WeightPercent,
                CompletionPercent = req.IsCompleted ? 100m : req.CompletionPercent,
                IsCompleted = req.IsCompleted,
                CompletedAtUtc = req.IsCompleted ? DateTime.UtcNow : null
            };
            db.ProjectMilestones.Add(milestone);
            await db.SaveChangesAsync(ct);

            var projectCompletionPercent = await RecalculateProjectProgressAsync(db, projectId, ct);
            return Results.Created($"/api/projects/{projectId}/milestones/{milestone.Id}", new
            {
                milestone.Id,
                milestone.Title,
                projectCompletionPercent
            });
        }).RequireAuthorization(PolicyNames.Management);

        group.MapPut("/{projectId:guid}/milestones/{milestoneId:guid}", async (
            Guid projectId,
            Guid milestoneId,
            UpsertMilestoneRequest req,
            IValidator<UpsertMilestoneRequest> validator,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            var m = await db.ProjectMilestones.FirstOrDefaultAsync(x => x.ProjectId == projectId && x.Id == milestoneId, ct);
            if (m is null) return Results.NotFound();

            m.Title = req.Title.Trim();
            m.Description = req.Description?.Trim();
            m.DueDate = req.DueDate;
            m.WeightPercent = req.WeightPercent;
            m.IsCompleted = req.IsCompleted;
            m.CompletionPercent = req.IsCompleted ? 100m : req.CompletionPercent;
            m.CompletedAtUtc = req.IsCompleted ? (m.CompletedAtUtc ?? DateTime.UtcNow) : null;

            await db.SaveChangesAsync(ct);
            var projectCompletionPercent = await RecalculateProjectProgressAsync(db, projectId, ct);

            return Results.Ok(new
            {
                m.Id,
                m.Title,
                m.IsCompleted,
                m.CompletionPercent,
                projectCompletionPercent
            });
        }).RequireAuthorization(PolicyNames.Management);

        group.MapDelete("/{projectId:guid}/milestones/{milestoneId:guid}", async (
            Guid projectId,
            Guid milestoneId,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var m = await db.ProjectMilestones.FirstOrDefaultAsync(x => x.ProjectId == projectId && x.Id == milestoneId, ct);
            if (m is null) return Results.NotFound();

            m.IsDeleted = true;
            m.DeletedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            await RecalculateProjectProgressAsync(db, projectId, ct);
            return Results.NoContent();
        }).RequireAuthorization(PolicyNames.Management);

        group.MapPost("/{projectId:guid}/assignments", async (
            Guid projectId,
            AssignProjectUserRequest req,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            if (!await db.Projects.AnyAsync(p => p.Id == projectId, ct)) return Results.NotFound();
            if (!await db.Users.AnyAsync(u => u.Id == req.UserId && u.IsActive, ct)) return Results.NotFound();

            var existing = await db.ProjectAssignments
                .IgnoreQueryFilters([FilterNames.SoftDelete])
                .FirstOrDefaultAsync(a => a.ProjectId == projectId && a.UserId == req.UserId, ct);

            if (existing is not null)
            {
                existing.IsDeleted = false;
                existing.DeletedAtUtc = null;
                existing.AssignedAtUtc = DateTime.UtcNow;
                existing.AssignedByUserId = tenant.UserId!.Value;
            }
            else
            {
                db.ProjectAssignments.Add(new ProjectAssignment
                {
                    CompanyId = tenant.CompanyId!.Value,
                    ProjectId = projectId,
                    UserId = req.UserId,
                    AssignedByUserId = tenant.UserId!.Value
                });
            }

            await db.SaveChangesAsync(ct);
            return Results.Ok(new { projectId, req.UserId });
        }).RequireAuthorization(PolicyNames.OwnerOnly);

        group.MapDelete("/{projectId:guid}/assignments/{userId:guid}", async (
            Guid projectId,
            Guid userId,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var existing = await db.ProjectAssignments.FirstOrDefaultAsync(a => a.ProjectId == projectId && a.UserId == userId, ct);
            if (existing is null) return Results.NotFound();

            existing.IsDeleted = true;
            existing.DeletedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization(PolicyNames.OwnerOnly);

        group.MapGet("/assignable-users", async (SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var users = await db.Users.AsNoTracking()
                .Where(u => u.IsActive)
                .OrderBy(u => u.FullName)
                .Select(u => new
                {
                    u.Id,
                    u.FullName,
                    u.EmployeeCode,
                    role = u.Role.ToString()
                })
                .ToListAsync(ct);

            return Results.Ok(users);
        }).RequireAuthorization(PolicyNames.Management);

        return app;
    }
}