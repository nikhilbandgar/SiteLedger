// Infrastructure/TokenService.cs
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SiteLedger.Api.Domain;

namespace SiteLedger.Api.Infrastructure;

public sealed record TokenPair(
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    string RefreshToken,
    string RefreshTokenHash,
    DateTime RefreshTokenExpiresAtUtc);

public sealed class TokenService(IOptions<JwtOptions> options)
{
    private readonly JwtOptions _opts = options.Value;
    private readonly JsonWebTokenHandler _handler = new();

    public TokenPair IssueTokenPair(AppUser user, Company company)
    {
        var now = DateTime.UtcNow;
        var accessExpires = now.AddMinutes(_opts.AccessTokenMinutes);
        var refreshExpires = now.AddDays(_opts.RefreshTokenDays);

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_opts.SigningKey));
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _opts.Issuer,
            Audience = _opts.Audience,
            Expires = accessExpires,
            Claims = new Dictionary<string, object>
            {
                ["sub"] = user.Id.ToString(),
                ["company_id"] = user.CompanyId.ToString(),
                ["company_code"] = company.CompanyCode,
                ["emp_code"] = user.EmployeeCode,
                ["name"] = user.FullName,
                ["role"] = user.Role.ToString(),
                ["jti"] = Guid.CreateVersion7().ToString()
            },
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        };

        var accessToken = _handler.CreateToken(descriptor);
        var rawRefresh = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');

        return new TokenPair(
            accessToken,
            accessExpires,
            rawRefresh,
            HashRefreshToken(rawRefresh),
            refreshExpires);
    }

    public static string HashRefreshToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexStringLower(bytes);
    }
}