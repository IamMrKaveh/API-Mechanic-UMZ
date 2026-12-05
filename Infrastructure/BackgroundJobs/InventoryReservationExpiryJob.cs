using Domain.Inventory.Enums;
using Infrastructure.BackgroundJobs.Options;

namespace Infrastructure.BackgroundJobs;

public sealed class InventoryReservationExpiryJob(
    IServiceScopeFactory scopeFactory,
    IOptions<ReservationExpiryOptions> options,
    IDateTimeProvider dateTimeProvider) : BackgroundService
{
    private const int BatchSize = 100;
    private readonly TimeSpan _interval = TimeSpan.FromMinutes(5);
    private readonly ReservationExpiryOptions _options = options.Value;
    private static readonly TimeSpan LockExpiry = TimeSpan.FromMinutes(10);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using (var startScope = scopeFactory.CreateScope())
        {
            await startScope.ServiceProvider.GetRequiredService<IAuditService>()
                .LogInformationAsync("Inventory Reservation Expiry Service started.", ct);
        }

        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var lockScope = scopeFactory.CreateScope();
                var distributedLock = lockScope.ServiceProvider.GetRequiredService<IDistributedLock>();

                await using var lockHandle = await distributedLock.AcquireAsync(
                    "jobs:inventory-reservation-expiry", LockExpiry, ct);

                if (lockHandle is not null && lockHandle.IsAcquired)
                {
                    await ProcessExpiredReservationsAsync(ct);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                using var errorScope = scopeFactory.CreateScope();
                await errorScope.ServiceProvider.GetRequiredService<IAuditService>()
                    .LogErrorAsync($"Error processing expired inventory reservations: {ex.Message}", ct);
            }

            await Task.Delay(_interval, ct);
        }

        using var stopScope = scopeFactory.CreateScope();
        await stopScope.ServiceProvider.GetRequiredService<IAuditService>()
            .LogInformationAsync("Inventory Reservation Expiry Service stopped.", ct);
    }

    private async Task ProcessExpiredReservationsAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var inventoryService = scope.ServiceProvider.GetRequiredService<IInventoryService>();
        var auditService = scope.ServiceProvider.GetRequiredService<IAuditService>();

        var expiredReferences = await GetExpiredReferencesAsync(scope, ct);
        if (expiredReferences.Count == 0)
            return;

        await auditService.LogInformationAsync(
            $"Found {expiredReferences.Count} expired reservation references to release.", ct);

        foreach (var referenceNumber in expiredReferences)
        {
            try
            {
                var result = await inventoryService.RollbackReservationsAsync(referenceNumber, ct);
                if (!result.IsSuccess)
                {
                    await auditService.LogWarningAsync(
                        $"Failed to release expired reservations for reference {referenceNumber}.", ct);
                }
            }
            catch (Exception ex)
            {
                await auditService.LogErrorAsync(
                    $"Error releasing expired reservations for reference {referenceNumber}: {ex.Message}", ct);
            }
        }
    }

    private async Task<List<string>> GetExpiredReferencesAsync(
        IServiceScope scope,
        CancellationToken ct)
    {
        var context = scope.ServiceProvider.GetRequiredService<Persistence.Context.DBContext>();
        var cutoff = dateTimeProvider.UtcNow.AddMinutes(-_options.ExpiryMinutes);

        var groups = await context.StockLedgerEntries
            .Where(e => e.ReferenceNumber != null)
            .GroupBy(e => e.ReferenceNumber)
            .Select(g => new
            {
                g.Key,
                Reserved = g.Sum(e => e.EventType == StockEventType.Reservation
                    ? -e.QuantityDelta
                    : 0),
                Released = g.Sum(e => e.EventType == StockEventType.ReservationRelease
                    ? e.QuantityDelta
                    : 0),
                Committed = g.Sum(e => e.EventType == StockEventType.ReservationCommit
                    ? -e.QuantityDelta
                    : 0),
                LastAttemptAt = g.Where(e =>
                    e.EventType == StockEventType.Reservation ||
                    e.EventType == StockEventType.ReservationRelease)
                    .Max(e => (DateTime?)e.CreatedAt),
                HasReviewMarker = g.Any(e => e.EventType == StockEventType.ReservationReviewRequired)
            })
            .Where(g =>
                g.Reserved - g.Released - g.Committed > 0 &&
                g.LastAttemptAt < cutoff &&
                !g.HasReviewMarker)
            .OrderBy(g => g.LastAttemptAt)
            .Take(BatchSize)
            .ToListAsync(ct);

        return groups
            .Select(g => g.Key!)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }
}
