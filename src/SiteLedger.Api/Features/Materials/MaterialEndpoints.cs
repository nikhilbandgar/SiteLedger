using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Materials;

public sealed record UpsertMaterialRequest(
    string MaterialCode,
    string Name,
    string Category,
    string Unit,
    decimal ReorderLevel,
    decimal StandardRate,
    string? HsnCode,
    bool IsActive = true);

public sealed class UpsertMaterialValidator : AbstractValidator<UpsertMaterialRequest>
{
    public UpsertMaterialValidator()
    {
        RuleFor(x => x.MaterialCode).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Unit).NotEmpty().MaximumLength(24);
        RuleFor(x => x.ReorderLevel).GreaterThanOrEqualTo(0);
        RuleFor(x => x.StandardRate).GreaterThanOrEqualTo(0);
        RuleFor(x => x.HsnCode).MaximumLength(20);
    }
}

public static class MaterialEndpoints
{
    public static IEndpointRouteBuilder MapMaterialEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/materials")
            .WithTags("Materials Master")
            .RequireAuthorization();

        group.MapGet("/", async (
            string? category,
            string? search,
            bool? activeOnly,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var query = db.Materials.AsNoTracking();
            if (activeOnly == true) query = query.Where(m => m.IsActive);
            if (!string.IsNullOrWhiteSpace(category)) query = query.Where(m => m.Category == category.Trim());
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(m =>
                    m.Name.ToLower().Contains(term) ||
                    m.MaterialCode.ToLower().Contains(term) ||
                    m.Category.ToLower().Contains(term));
            }

            var items = await query
                .OrderBy(m => m.Category)
                .ThenBy(m => m.MaterialCode)
                .Select(m => new
                {
                    m.Id,
                    m.MaterialCode,
                    m.Name,
                    m.Category,
                    m.Unit,
                    m.ReorderLevel,
                    m.StandardRate,
                    m.HsnCode,
                    m.IsActive
                })
                .ToListAsync(ct);

            return Results.Ok(items);
        });

        group.MapPost("/", async (
            UpsertMaterialRequest req,
            IValidator<UpsertMaterialRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            var code = req.MaterialCode.Trim().ToUpperInvariant();
            if (await db.Materials.IgnoreQueryFilters([FilterNames.SoftDelete])
                .AnyAsync(m => m.MaterialCode == code, ct))
            {
                return Results.Conflict(new { error = $"Material code '{code}' already exists." });
            }

            var mat = new Material
            {
                CompanyId = tenant.CompanyId!.Value,
                MaterialCode = code,
                Name = req.Name.Trim(),
                Category = req.Category.Trim(),
                Unit = req.Unit.Trim(),
                ReorderLevel = req.ReorderLevel,
                StandardRate = req.StandardRate,
                HsnCode = req.HsnCode?.Trim(),
                IsActive = req.IsActive
            };

            db.Materials.Add(mat);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/materials/{mat.Id}", new { mat.Id, mat.MaterialCode, mat.Name, mat.Unit });
        }).RequireAuthorization(PolicyNames.Management);

        group.MapPut("/{id:guid}", async (
            Guid id,
            UpsertMaterialRequest req,
            IValidator<UpsertMaterialRequest> validator,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            var mat = await db.Materials.FirstOrDefaultAsync(m => m.Id == id, ct);
            if (mat is null) return Results.NotFound();

            var code = req.MaterialCode.Trim().ToUpperInvariant();
            if (mat.MaterialCode != code &&
                await db.Materials.IgnoreQueryFilters([FilterNames.SoftDelete]).AnyAsync(m => m.MaterialCode == code, ct))
            {
                return Results.Conflict(new { error = $"Material code '{code}' already exists." });
            }

            mat.MaterialCode = code;
            mat.Name = req.Name.Trim();
            mat.Category = req.Category.Trim();
            mat.Unit = req.Unit.Trim();
            mat.ReorderLevel = req.ReorderLevel;
            mat.StandardRate = req.StandardRate;
            mat.HsnCode = req.HsnCode?.Trim();
            mat.IsActive = req.IsActive;
            mat.UpdatedAtUtc = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);
            return Results.Ok(new { mat.Id, mat.MaterialCode, mat.Name, mat.IsActive });
        }).RequireAuthorization(PolicyNames.Management);

        group.MapDelete("/{id:guid}", async (Guid id, SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var mat = await db.Materials.FirstOrDefaultAsync(m => m.Id == id, ct);
            if (mat is null) return Results.NotFound();

            mat.IsDeleted = true;
            mat.DeletedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization(PolicyNames.OwnerOnly);

        return app;
    }
}