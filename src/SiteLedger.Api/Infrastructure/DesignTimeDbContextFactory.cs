using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SiteLedger.Api.Infrastructure;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<SiteLedgerDbContext>
{
    public SiteLedgerDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<SiteLedgerDbContext>()
            .UseNpgsql("Host=localhost;Database=siteledgerdb;Username=postgres;Password=postgres")
            .Options;

        return new SiteLedgerDbContext(options, new TenantContext());
    }
}