// Infrastructure/SiteAccessService.cs
using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;

namespace SiteLedger.Api.Infrastructure;

public sealed class SiteAccessService(SiteLedgerDbContext db, ITenantContext tenant)
{
    public bool HasCompanyWideSiteAccess =>
        tenant.Role is UserRole.Owner or UserRole.Accountant;

    public async Task<bool> CanAccessSiteAsync(Guid siteId, CancellationToken ct)
    {
        if (!tenant.IsAuthenticated) return false;

        var siteExists = await db.Sites.AsNoTracking().AnyAsync(s => s.Id == siteId, ct);
        if (!siteExists) return false;

        if (HasCompanyWideSiteAccess) return true;

        return await db.UserSiteAssignments.AsNoTracking()
            .AnyAsync(a => a.UserId == tenant.UserId && a.SiteId == siteId, ct);
    }

    public IQueryable<Site> FilterAccessibleSites(IQueryable<Site> query)
    {
        if (HasCompanyWideSiteAccess) return query;

        var userId = tenant.UserId ?? Guid.Empty;
        return query.Where(s => s.UserAssignments.Any(a => a.UserId == userId));
    }
}