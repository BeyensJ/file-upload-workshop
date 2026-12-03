using FileStorage.Application.Files;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FileStorage.Infrastructure.BackgroundJobs;

/// <summary>
/// Sweeps PendingUpload aggregates that were initiated (Presigned URL generated)
/// but never confirmed within 30 minutes, preventing stale DB records and orphaned S3 blobs.
/// </summary>
internal sealed class AbandonedUploadCleanupService(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<AbandonedUploadCleanupService> logger) : BackgroundService
{
    private static readonly TimeSpan SweepInterval = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan MaxPendingAge = TimeSpan.FromMinutes(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(SweepInterval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await SweepAbandonedUploadsAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Error while sweeping abandoned uploads.");
            }
        }
    }

    private async Task SweepAbandonedUploadsAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IStoredFileRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var now = timeProvider.GetUtcNow();
        var cutoff = now - MaxPendingAge;

        var abandoned = await repository.ListAbandonedUploadsAsync(cutoff, ct);
        if (abandoned.Count == 0)
        {
            return;
        }

        foreach (var file in abandoned)
        {
            file.MarkAsDeleted(now);
        }

        await unitOfWork.SaveChangesAsync(ct);
        logger.LogInformation("Swept {Count} abandoned PendingUpload records.", abandoned.Count);
    }
}
