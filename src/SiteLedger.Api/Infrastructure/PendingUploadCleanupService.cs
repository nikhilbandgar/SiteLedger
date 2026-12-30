using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;

namespace SiteLedger.Api.Infrastructure;

public sealed class PendingUploadCleanupService(
    IServiceScopeFactory scopeFactory,
    ILogger<PendingUploadCleanupService> logger) : BackgroundService
{
    private static readonly TimeSpan InitialDelay = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);
    private static readonly TimeSpan StaleThreshold = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(InitialDelay, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(Interval);

        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<SiteLedgerDbContext>();

                var cutoff = DateTime.UtcNow - StaleThreshold;
                var deleted = await db.SiteDocuments
                    .IgnoreQueryFilters()
                    .Where(d =>
                        d.UploadStatus == DocumentUploadStatus.PendingUpload &&
                        d.CreatedAtUtc < cutoff)
                    .ExecuteDeleteAsync(stoppingToken);

                if (deleted > 0)
                {
                    logger.LogInformation("Removed {Count} stale PendingUpload document records older than {Cutoff:u}.", deleted, cutoff);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error while cleaning up stale PendingUpload document records.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}