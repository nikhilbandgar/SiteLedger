using SiteLedger.Api.Domain;

namespace SiteLedger.Api.Infrastructure;

public static class FilterNames
{
    public const string Tenant = "TenantFilter";
    public const string SoftDelete = "SoftDeleteFilter";
}

public interface ITenantContext
{
    Guid? CompanyId { get; }
    Guid? UserId { get; }
    UserRole? Role { get; }
    bool IsAuthenticated { get; }
    void Set(Guid companyId, Guid userId, UserRole role);
}

public sealed class TenantContext : ITenantContext
{
    public Guid? CompanyId { get; private set; }
    public Guid? UserId { get; private set; }
    public UserRole? Role { get; private set; }
    public bool IsAuthenticated => CompanyId.HasValue && UserId.HasValue && Role.HasValue;

    public void Set(Guid companyId, Guid userId, UserRole role)
    {
        CompanyId = companyId;
        UserId = userId;
        Role = role;
    }
}

public static class PolicyNames
{
    public const string OwnerOnly = "OwnerOnly";
    public const string Management = "Management";
    public const string FinanceOrOwner = "FinanceOrOwner";
    public const string FieldWrite = "FieldWrite";
    public const string FinanceView = "FinanceView";
    public const string StoreWrite = nameof(StoreWrite);
}