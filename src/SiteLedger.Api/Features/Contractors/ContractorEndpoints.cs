using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Contractors;

public sealed record UpsertContractorRequest(
    string ContractorCode,
    string Name,
    string TradeSpecialty,
    string? ContactPerson,
    string? Phone,
    string? TaxRegistrationNumber,
    string? PanNumber,
    string? Address,
    bool IsActive = true);

public sealed class UpsertContractorValidator : AbstractValidator<UpsertContractorRequest>
{
    public UpsertContractorValidator()
    {
        RuleFor(x => x.ContractorCode).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.TradeSpecialty).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Phone).MaximumLength(24);
        RuleFor(x => x.TaxRegistrationNumber).MaximumLength(40);
        RuleFor(x => x.PanNumber).MaximumLength(20);
    }
}

public static class ContractorEndpoints
{
    public static IEndpointRouteBuilder MapContractorEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/contractors")
            .WithTags("Contractors")
            .RequireAuthorization();

        group.MapGet("/", async (
            bool? activeOnly,
            string? search,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var query = db.Contractors.AsNoTracking();

            if (activeOnly == true)
                query = query.Where(c => c.IsActive);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(c =>
                    c.Name.ToLower().Contains(term) ||
                    c.ContractorCode.ToLower().Contains(term) ||
                    c.TradeSpecialty.ToLower().Contains(term));
            }

            var items = await query
                .OrderBy(c => c.ContractorCode)
                .Select(c => new
                {
                    c.Id,
                    c.ContractorCode,
                    c.Name,
                    c.TradeSpecialty,
                    c.ContactPerson,
                    c.Phone,
                    c.TaxRegistrationNumber,
                    c.PanNumber,
                    c.Address,
                    c.IsActive,
                    workOrderCount = c.WorkOrders.Count
                })
                .ToListAsync(ct);

            return Results.Ok(items);
        });

        group.MapGet("/{id:guid}", async (Guid id, SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var contractor = await db.Contractors.AsNoTracking()
                .Where(c => c.Id == id)
                .Select(c => new
                {
                    c.Id,
                    c.ContractorCode,
                    c.Name,
                    c.TradeSpecialty,
                    c.ContactPerson,
                    c.Phone,
                    c.TaxRegistrationNumber,
                    c.PanNumber,
                    c.Address,
                    c.IsActive,
                    c.CreatedAtUtc
                })
                .FirstOrDefaultAsync(ct);

            return contractor is null ? Results.NotFound() : Results.Ok(contractor);
        });

        group.MapPost("/", async (
            UpsertContractorRequest req,
            IValidator<UpsertContractorRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            var code = req.ContractorCode.Trim().ToUpperInvariant();
            if (await db.Contractors.IgnoreQueryFilters([FilterNames.SoftDelete])
                .AnyAsync(c => c.ContractorCode == code, ct))
            {
                return Results.Conflict(new { error = $"Contractor code '{code}' already exists." });
            }

            var contractor = new Contractor
            {
                CompanyId = tenant.CompanyId!.Value,
                ContractorCode = code,
                Name = req.Name.Trim(),
                TradeSpecialty = req.TradeSpecialty.Trim(),
                ContactPerson = req.ContactPerson?.Trim(),
                Phone = req.Phone?.Trim(),
                TaxRegistrationNumber = req.TaxRegistrationNumber?.Trim().ToUpperInvariant(),
                PanNumber = req.PanNumber?.Trim().ToUpperInvariant(),
                Address = req.Address?.Trim(),
                IsActive = req.IsActive
            };

            db.Contractors.Add(contractor);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/contractors/{contractor.Id}", new
            {
                contractor.Id,
                contractor.ContractorCode,
                contractor.Name,
                contractor.TradeSpecialty,
                contractor.IsActive
            });
        }).RequireAuthorization(PolicyNames.Management);

        group.MapPut("/{id:guid}", async (
            Guid id,
            UpsertContractorRequest req,
            IValidator<UpsertContractorRequest> validator,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            var contractor = await db.Contractors.FirstOrDefaultAsync(c => c.Id == id, ct);
            if (contractor is null) return Results.NotFound();

            var code = req.ContractorCode.Trim().ToUpperInvariant();
            if (contractor.ContractorCode != code &&
                await db.Contractors.IgnoreQueryFilters([FilterNames.SoftDelete])
                    .AnyAsync(c => c.ContractorCode == code, ct))
            {
                return Results.Conflict(new { error = $"Contractor code '{code}' already exists." });
            }

            contractor.ContractorCode = code;
            contractor.Name = req.Name.Trim();
            contractor.TradeSpecialty = req.TradeSpecialty.Trim();
            contractor.ContactPerson = req.ContactPerson?.Trim();
            contractor.Phone = req.Phone?.Trim();
            contractor.TaxRegistrationNumber = req.TaxRegistrationNumber?.Trim().ToUpperInvariant();
            contractor.PanNumber = req.PanNumber?.Trim().ToUpperInvariant();
            contractor.Address = req.Address?.Trim();
            contractor.IsActive = req.IsActive;
            contractor.UpdatedAtUtc = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);
            return Results.Ok(new { contractor.Id, contractor.ContractorCode, contractor.Name, contractor.IsActive });
        }).RequireAuthorization(PolicyNames.Management);

        group.MapDelete("/{id:guid}", async (Guid id, SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var contractor = await db.Contractors.FirstOrDefaultAsync(c => c.Id == id, ct);
            if (contractor is null) return Results.NotFound();

            contractor.IsDeleted = true;
            contractor.DeletedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization(PolicyNames.OwnerOnly);

        return app;
    }
}