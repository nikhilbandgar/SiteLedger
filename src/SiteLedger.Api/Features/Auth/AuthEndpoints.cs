using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Auth;

public sealed record RegisterCompanyRequest(
    string CompanyCode,
    string CompanyName,
    string OwnerFullName,
    string OwnerEmployeeCode,
    string? Email,
    string? Mobile,
    string Password);

public sealed record LoginRequest(string CompanyCode, string Identifier, string Password);
public sealed record RefreshRequest(string RefreshToken);
public sealed record CreateUserRequest(
    string FullName,
    string EmployeeCode,
    string? Email,
    string? Mobile,
    string Password,
    UserRole Role);
public sealed record UpdateUserStatusRequest(bool IsActive);
public sealed record ResetUserPasswordRequest(string NewPassword);

public sealed class RegisterCompanyValidator : AbstractValidator<RegisterCompanyRequest>
{
    public RegisterCompanyValidator()
    {
        RuleFor(x => x.CompanyCode).NotEmpty().MaximumLength(32)
            .Matches("^[a-zA-Z0-9-]+$").WithMessage("Use letters, numbers, or hyphens only.");
        RuleFor(x => x.CompanyName).NotEmpty().MaximumLength(160);
        RuleFor(x => x.OwnerFullName).NotEmpty().MaximumLength(120);
        RuleFor(x => x.OwnerEmployeeCode).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Password).MinimumLength(8).MaximumLength(128);
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x).Must(x => !string.IsNullOrWhiteSpace(x.Email) || !string.IsNullOrWhiteSpace(x.Mobile))
            .WithMessage("Provide at least an email or mobile number.");
    }
}

public sealed class LoginValidator : AbstractValidator<LoginRequest>
{
    public LoginValidator()
    {
        RuleFor(x => x.CompanyCode).NotEmpty();
        RuleFor(x => x.Identifier).NotEmpty();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public sealed class CreateUserValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(120);
        RuleFor(x => x.EmployeeCode).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Password).MinimumLength(8).MaximumLength(128);
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Role).IsInEnum();
    }
}
public sealed class ResetUserPasswordValidator : AbstractValidator<ResetUserPasswordRequest>
{
    public ResetUserPasswordValidator()
    {
        RuleFor(x => x.NewPassword).MinimumLength(8).MaximumLength(128);
    }
}

public static class AuthEndpoints
{
    private static string NormalizeCode(string v) => v.Trim().ToUpperInvariant();
    private static string? NormalizeEmail(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim().ToLowerInvariant();
    private static string? NormalizeMobile(string? v) =>
        string.IsNullOrWhiteSpace(v) ? null : new string(v.Where(char.IsDigit).ToArray());

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/register-company", async (
            RegisterCompanyRequest req,
            IValidator<RegisterCompanyRequest> validator,
            SiteLedgerDbContext db,
            IPasswordHasher<AppUser> hasher,
            TokenService tokens,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            var code = NormalizeCode(req.CompanyCode);
            if (await db.Companies.IgnoreQueryFilters().AnyAsync(c => c.CompanyCode == code, ct))
                return Results.Conflict(new { error = $"Company code '{code}' is already registered." });

            var company = new Company { CompanyCode = code, Name = req.CompanyName.Trim() };
            var settings = new CompanySettings
            {
                CompanyId = company.Id,
                DisplayName = company.Name
            };
            var owner = new AppUser
            {
                CompanyId = company.Id,
                FullName = req.OwnerFullName.Trim(),
                EmployeeCode = NormalizeCode(req.OwnerEmployeeCode),
                Email = NormalizeEmail(req.Email),
                Mobile = NormalizeMobile(req.Mobile),
                PasswordHash = string.Empty,
                Role = UserRole.Owner
            };
            owner.PasswordHash = hasher.HashPassword(owner, req.Password);

            var pair = tokens.IssueTokenPair(owner, company);
            var refreshEntity = new RefreshToken
            {
                CompanyId = company.Id,
                UserId = owner.Id,
                FamilyId = Guid.CreateVersion7(),
                TokenHash = pair.RefreshTokenHash,
                ExpiresAtUtc = pair.RefreshTokenExpiresAtUtc
            };

            db.Companies.Add(company);
            db.CompanySettings.Add(settings);
            db.Users.Add(owner);
            db.RefreshTokens.Add(refreshEntity);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/auth/me", new
            {
                company = new { company.Id, company.CompanyCode, company.Name },
                user = new { owner.Id, owner.FullName, owner.EmployeeCode, owner.Email, owner.Mobile, role = owner.Role.ToString() },
                accessToken = pair.AccessToken,
                accessTokenExpiresAtUtc = pair.AccessTokenExpiresAtUtc,
                refreshToken = pair.RefreshToken
            });
        }).AllowAnonymous();

        group.MapPost("/login", async (
            LoginRequest req,
            IValidator<LoginRequest> validator,
            SiteLedgerDbContext db,
            IPasswordHasher<AppUser> hasher,
            TokenService tokens,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            var code = NormalizeCode(req.CompanyCode);
            var company = await db.Companies.AsNoTracking()
                .FirstOrDefaultAsync(c => c.CompanyCode == code && c.IsActive, ct);

            if (company is null) return Results.Unauthorized();

            var rawId = req.Identifier.Trim();
            var emailId = rawId.ToLowerInvariant();
            var empCodeId = rawId.ToUpperInvariant();
            var mobileId = new string(rawId.Where(char.IsDigit).ToArray());

            var user = await db.Users
                .IgnoreQueryFilters([FilterNames.Tenant])
                .FirstOrDefaultAsync(u =>
                    u.CompanyId == company.Id &&
                    u.IsActive &&
                    (u.Email == emailId ||
                     u.EmployeeCode == empCodeId ||
                     (mobileId.Length >= 8 && u.Mobile == mobileId)), ct);

            if (user is null) return Results.Unauthorized();

            var verify = hasher.VerifyHashedPassword(user, user.PasswordHash, req.Password);
            if (verify == PasswordVerificationResult.Failed)
                return Results.Unauthorized();

            if (verify == PasswordVerificationResult.SuccessRehashNeeded)
                user.PasswordHash = hasher.HashPassword(user, req.Password);

            var pair = tokens.IssueTokenPair(user, company);
            db.RefreshTokens.Add(new RefreshToken
            {
                CompanyId = company.Id,
                UserId = user.Id,
                FamilyId = Guid.CreateVersion7(),
                TokenHash = pair.RefreshTokenHash,
                ExpiresAtUtc = pair.RefreshTokenExpiresAtUtc
            });
            await db.SaveChangesAsync(ct);

            return Results.Ok(new
            {
                company = new { company.Id, company.CompanyCode, company.Name },
                user = new { user.Id, user.FullName, user.EmployeeCode, user.Email, user.Mobile, role = user.Role.ToString() },
                accessToken = pair.AccessToken,
                accessTokenExpiresAtUtc = pair.AccessTokenExpiresAtUtc,
                refreshToken = pair.RefreshToken
            });
        }).AllowAnonymous();

        group.MapPost("/refresh", async (
            RefreshRequest req,
            SiteLedgerDbContext db,
            TokenService tokens,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.RefreshToken))
                return Results.Unauthorized();

            var hash = TokenService.HashRefreshToken(req.RefreshToken.Trim());
            var stored = await db.RefreshTokens
                .IgnoreQueryFilters([FilterNames.Tenant])
                .Include(t => t.User)
                .ThenInclude(u => u.Company)
                .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

            if (stored is null || stored.User.IsDeleted || !stored.User.IsActive || !stored.User.Company.IsActive)
                return Results.Unauthorized();

            // Reuse detection: replaying a revoked token invalidates the entire family
            if (stored.RevokedAtUtc is not null)
            {
                await db.RefreshTokens
                    .IgnoreQueryFilters([FilterNames.Tenant])
                    .Where(t => t.FamilyId == stored.FamilyId && t.RevokedAtUtc == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAtUtc, DateTime.UtcNow), ct);
                return Results.Unauthorized();
            }

            if (stored.ExpiresAtUtc <= DateTime.UtcNow)
                return Results.Unauthorized();

            var pair = tokens.IssueTokenPair(stored.User, stored.User.Company);
            stored.RevokedAtUtc = DateTime.UtcNow;
            stored.ReplacedByTokenHash = pair.RefreshTokenHash;

            db.RefreshTokens.Add(new RefreshToken
            {
                CompanyId = stored.CompanyId,
                UserId = stored.UserId,
                FamilyId = stored.FamilyId,
                TokenHash = pair.RefreshTokenHash,
                ExpiresAtUtc = pair.RefreshTokenExpiresAtUtc
            });
            await db.SaveChangesAsync(ct);

            return Results.Ok(new
            {
                accessToken = pair.AccessToken,
                accessTokenExpiresAtUtc = pair.AccessTokenExpiresAtUtc,
                refreshToken = pair.RefreshToken
            });
        }).AllowAnonymous();

        group.MapPost("/logout", async (
            RefreshRequest req,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            if (!string.IsNullOrWhiteSpace(req.RefreshToken))
            {
                var hash = TokenService.HashRefreshToken(req.RefreshToken.Trim());
                var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
                if (stored is not null)
                {
                    await db.RefreshTokens
                        .Where(t => t.FamilyId == stored.FamilyId && t.RevokedAtUtc == null)
                        .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAtUtc, DateTime.UtcNow), ct);
                }
            }
            return Results.NoContent();
        }).RequireAuthorization();

        group.MapGet("/me", async (
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            var user = await db.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == tenant.UserId, ct);
            if (user is null) return Results.Unauthorized();

            var sites = await access.FilterAccessibleSites(db.Sites.AsNoTracking())
                .OrderBy(s => s.SiteCode)
                .Select(s => new { s.Id, s.SiteCode, s.Name, status = s.Status.ToString() })
                .ToListAsync(ct);

            return Results.Ok(new
            {
                user.Id,
                user.CompanyId,
                user.FullName,
                user.EmployeeCode,
                user.Email,
                user.Mobile,
                role = user.Role.ToString(),
                accessibleSites = sites
            });
        }).RequireAuthorization();

        group.MapGet("/users", async (SiteLedgerDbContext db, CancellationToken ct) =>
        {
            var users = await db.Users.AsNoTracking()
                .OrderBy(u => u.EmployeeCode)
                .Select(u => new
                {
                    u.Id,
                    u.FullName,
                    u.EmployeeCode,
                    u.Email,
                    u.Mobile,
                    role = u.Role.ToString(),
                    u.IsActive
                })
                .ToListAsync(ct);
            return Results.Ok(users);
        }).RequireAuthorization(PolicyNames.Management);

        group.MapPost("/users", async (
            CreateUserRequest req,
            IValidator<CreateUserRequest> validator,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            IPasswordHasher<AppUser> hasher,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            var empCode = NormalizeCode(req.EmployeeCode);
            var email = NormalizeEmail(req.Email);
            var mobile = NormalizeMobile(req.Mobile);

            var duplicate = await db.Users.IgnoreQueryFilters([FilterNames.SoftDelete]).AnyAsync(u =>
                u.EmployeeCode == empCode ||
                (email != null && u.Email == email) ||
                (mobile != null && u.Mobile == mobile), ct);

            if (duplicate)
                return Results.Conflict(new { error = "Employee code, email, or mobile already exists in this company." });

            var user = new AppUser
            {
                CompanyId = tenant.CompanyId!.Value,
                FullName = req.FullName.Trim(),
                EmployeeCode = empCode,
                Email = email,
                Mobile = mobile,
                PasswordHash = string.Empty,
                Role = req.Role
            };
            user.PasswordHash = hasher.HashPassword(user, req.Password);

            db.Users.Add(user);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/auth/users/{user.Id}", new
            {
                user.Id,
                user.FullName,
                user.EmployeeCode,
                user.Email,
                user.Mobile,
                role = user.Role.ToString(),
                user.IsActive
            });
        }).RequireAuthorization(PolicyNames.OwnerOnly);
        group.MapPatch("/users/{userId:guid}/status", async (
            Guid userId,
            UpdateUserStatusRequest req,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            CancellationToken ct) =>
        {
            if (userId == tenant.UserId && !req.IsActive)
                return Results.Conflict(new { error = "You cannot deactivate your own account." });

            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (user is null) return Results.NotFound();

            user.IsActive = req.IsActive;
            await db.SaveChangesAsync(ct);

            if (!req.IsActive)
            {
                await db.RefreshTokens
                    .Where(t => t.UserId == user.Id && t.RevokedAtUtc == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAtUtc, DateTime.UtcNow), ct);
            }

            return Results.Ok(new { user.Id, user.EmployeeCode, user.IsActive });
        }).RequireAuthorization(PolicyNames.OwnerOnly);

        group.MapPost("/users/{userId:guid}/reset-password", async (
            Guid userId,
            ResetUserPasswordRequest req,
            IValidator<ResetUserPasswordRequest> validator,
            SiteLedgerDbContext db,
            IPasswordHasher<AppUser> hasher,
            CancellationToken ct) =>
        {
            var err = await ValidationExtensions.ValidateRequestAsync(req, validator, ct);
            if (err is not null) return err;

            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (user is null) return Results.NotFound();

            user.PasswordHash = hasher.HashPassword(user, req.NewPassword);
            await db.SaveChangesAsync(ct);

            await db.RefreshTokens
                .Where(t => t.UserId == user.Id && t.RevokedAtUtc == null)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAtUtc, DateTime.UtcNow), ct);

            return Results.Ok(new { user.Id, user.EmployeeCode });
        }).RequireAuthorization(PolicyNames.OwnerOnly);

        return app;
    }
}