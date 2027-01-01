using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Access;

public sealed record UpsertPermissionItem(
    UserRole Role,
    string ModuleKey,
    bool CanCreate,
    bool CanRead,
    bool CanUpdate,
    bool CanDelete);

public sealed record SavePermissionsRequest(List<UpsertPermissionItem> Items);

public static class RbacEndpoints
{
    public static IEndpointRouteBuilder MapRbacEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/rbac").WithTags("Access & Permissions").RequireAuthorization();

        group.MapGet("/roles", () =>
        {
            var roles = Enum.GetValues<UserRole>()
                .Select(r => new { value = (int)r, name = r.ToString() });
            return Results.Ok(roles);
        });

        group.MapGet("/permissions", async (UserRole? role, SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var query = db.ModulePermissions.AsNoTracking();
            if (role.HasValue) query = query.Where(p => p.Role == role.Value);

            var rows = await query
                .OrderBy(p => p.Role)
                .ThenBy(p => p.ModuleKey)
                .Select(p => new
                {
                    p.Id,
                    role = p.Role.ToString(),
                    roleValue = (int)p.Role,
                    p.ModuleKey,
                    p.CanCreate,
                    p.CanRead,
                    p.CanUpdate,
                    p.CanDelete,
                    p.UpdatedAtUtc
                })
                .ToListAsync(ct);

            return Results.Ok(rows);
        }).RequireAuthorization(PolicyNames.OwnerOnly);

        group.MapGet("/my-permissions", async (ITenantContext tenant, SiteLedgerDbContext db, CancellationToken ct) =>
        {
            if (tenant.Role is null) return Results.Unauthorized();

            var rows = await db.ModulePermissions.AsNoTracking()
                .Where(p => p.Role == tenant.Role.Value)
                .OrderBy(p => p.ModuleKey)
                .Select(p => new
                {
                    p.ModuleKey,
                    p.CanCreate,
                    p.CanRead,
                    p.CanUpdate,
                    p.CanDelete
                })
                .ToListAsync(ct);

            return Results.Ok(new { role = tenant.Role.Value.ToString(), permissions = rows });
        });

        group.MapPut("/permissions", async (
            SavePermissionsRequest req,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            if (req.Items is null || req.Items.Count == 0)
                return Results.BadRequest(new { error = "Provide at least one permission entry." });

            var existing = await db.ModulePermissions.ToListAsync(ct);
            var lookup = existing.ToDictionary(x => (x.Role, x.ModuleKey.ToLowerInvariant()));

            foreach (var item in req.Items)
            {
                var key = item.ModuleKey.Trim().ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(key)) continue;

                if (lookup.TryGetValue((item.Role, key), out var row))
                {
                    row.CanCreate = item.CanCreate;
                    row.CanRead = item.CanRead;
                    row.CanUpdate = item.CanUpdate;
                    row.CanDelete = item.CanDelete;
                    row.UpdatedByUserId = tenant.UserId;
                    row.UpdatedAtUtc = DateTime.UtcNow;
                }
                else
                {
                    db.ModulePermissions.Add(new ModulePermission
                    {
                        CompanyId = tenant.CompanyId!.Value,
                        Role = item.Role,
                        ModuleKey = key,
                        CanCreate = item.CanCreate,
                        CanRead = item.CanRead,
                        CanUpdate = item.CanUpdate,
                        CanDelete = item.CanDelete,
                        UpdatedByUserId = tenant.UserId
                    });
                }
            }

            await db.SaveChangesAsync(ct);
            return Results.Ok(new { updated = req.Items.Count });
        }).RequireAuthorization(PolicyNames.OwnerOnly);

        group.MapGet("/modules", () =>
        {
            var modules = new[]
            {
              new { key = "dashboard", label = "Dashboard" },
              new { key = "projects", label = "Project Management" },
              new { key = "sites", label = "Site Management" },
              new { key = "expenses", label = "Expense Management" },
              new { key = "inventory", label = "Material & Inventory" },
              new { key = "procurement", label = "Vendor & Purchase" },
              new { key = "contractors", label = "Contractors & RA Bills" },
              new { key = "employees", label = "Employees & Attendance" },
              new { key = "finance", label = "Billing & Finance" },
              new { key = "reports", label = "Reports & Analytics" },
              new { key = "documents", label = "Documents" },
              new { key = "approvals", label = "Notifications & Approvals" },
              new { key = "access", label = "Users & Permissions" }
          };
            return Results.Ok(modules);
        });

        return app;
    }
}