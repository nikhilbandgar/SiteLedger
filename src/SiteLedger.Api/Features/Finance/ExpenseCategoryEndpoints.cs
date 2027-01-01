using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Finance;

public sealed record UpsertExpenseCategoryRequest(
    string Name,
    string? Description,
    bool IsActive = true);

public sealed class UpsertExpenseCategoryValidator : AbstractValidator<UpsertExpenseCategoryRequest>
{
    public UpsertExpenseCategoryValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(300);
    }
}

public static class ExpenseCategoryEndpoints
{
    public static IEndpointRouteBuilder MapExpenseCategoryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/expense-categories")
            .WithTags("Expense Categories")
            .RequireAuthorization();

        group.MapGet("/", async (bool? activeOnly, SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var query = db.ExpenseCategories.AsNoTracking();
            if (activeOnly == true) query = query.Where(c => c.IsActive);

            var items = await query
                .OrderBy(c => c.Name)
                .Select(c => new { c.Id, c.Name, c.Description, c.IsActive, c.CreatedAtUtc })
                .ToListAsync(ct);

            return Results.Ok(items);
        });

        group.MapPost("/", async (
            UpsertExpenseCategoryRequest req,
            IValidator<UpsertExpenseCategoryRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            var name = req.Name.Trim();
            if (await db.ExpenseCategories.AnyAsync(c => c.Name.ToLower() == name.ToLower(), ct))
                return Results.Conflict(new { error = $"Category '{name}' already exists." });

            var category = new ExpenseCategory
            {
                CompanyId = tenant.CompanyId!.Value,
                Name = name,
                Description = req.Description?.Trim(),
                IsActive = req.IsActive
            };
            db.ExpenseCategories.Add(category);

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg && pg.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                return Results.Conflict(new { error = $"Category '{name}' already exists." });
            }

            return Results.Created($"/api/expense-categories/{category.Id}", new { category.Id, category.Name, category.IsActive });
        }).RequireAuthorization(PolicyNames.FinanceOrOwner);

        group.MapPut("/{id:guid}", async (
            Guid id,
            UpsertExpenseCategoryRequest req,
            IValidator<UpsertExpenseCategoryRequest> validator,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            var category = await db.ExpenseCategories.FirstOrDefaultAsync(c => c.Id == id, ct);
            if (category is null) return Results.NotFound();

            var name = req.Name.Trim();
            if (await db.ExpenseCategories.AnyAsync(c => c.Id != id && c.Name.ToLower() == name.ToLower(), ct))
                return Results.Conflict(new { error = $"Category '{name}' already exists." });

            category.Name = name;
            category.Description = req.Description?.Trim();
            category.IsActive = req.IsActive;
            category.UpdatedAtUtc = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);
            return Results.Ok(new { category.Id, category.Name, category.IsActive });
        }).RequireAuthorization(PolicyNames.FinanceOrOwner);

        group.MapDelete("/{id:guid}", async (Guid id, SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var category = await db.ExpenseCategories.FirstOrDefaultAsync(c => c.Id == id, ct);
            if (category is null) return Results.NotFound();

            category.IsDeleted = true;
            category.DeletedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization(PolicyNames.OwnerOnly);

        return app;
    }
}