using Domain.Wallet.Enums;
using Infrastructure.BackgroundJobs.Options;

namespace Infrastructure.BackgroundJobs;

public sealed class WalletDebitRequestExpiryJob(
    IServiceScopeFactory scopeFactory,
    IOptions<WalletDebitRequestExpiryOptions> options,
    IDateTimeProvider dateTimeProvider) : BackgroundService
{
    private readonly WalletDebitRequestExpiryOptions _options = options.Value;
    private readonly TimeSpan _checkInterval = TimeSpan.FromMinutes(options.Value.CheckIntervalMinutes);
    private readonly TimeSpan _lockExpiry = TimeSpan.FromMinutes(options.Value.LockExpiryMinutes);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var lockScope = scopeFactory.CreateScope();
                var distributedLock = lockScope.ServiceProvider.GetRequiredService<IDistributedLock>();

                await using var lockHandle = await distributedLock.AcquireAsync(
                    "jobs:wallet-debit-request-expiry", _lockExpiry, ct);

                if (lockHandle is not null && lockHandle.IsAcquired)
                    await ProcessExpiredRequestsAsync(ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                using var errorScope = scopeFactory.CreateScope();
                await errorScope.ServiceProvider.GetRequiredService<IAuditService>()
                    .LogSystemEventAsync(
                        "WalletDebitRequestExpiryError",
                        $"خطا در سرویس انقضای درخواست کسر کیف پول: {ex.Message}",
                        ct);
            }

            await Task.Delay(_checkInterval, ct);
        }
    }

    private async Task ProcessExpiredRequestsAsync(CancellationToken ct)
    {
        var now = dateTimeProvider.UtcNow;
        List<ExpiredDebitRequest> expiredRequests;

        using (var queryScope = scopeFactory.CreateScope())
        {
            var context = queryScope.ServiceProvider.GetRequiredService<DBContext>();
            expiredRequests = await context.Set<Domain.Wallet.Entities.WalletDebitRequest>()
                .AsNoTracking()
                .IgnoreQueryFilters()
                .Where(request => request.Status == WalletDebitRequestStatus.Pending && request.ExpiresAt <= now)
                .OrderBy(request => request.ExpiresAt)
                .Take(_options.BatchSize)
                .Select(request => new ExpiredDebitRequest(
                    request.Id.Value,
                    request.OwnerId.Value))
                .ToListAsync(ct);
        }

        var processed = 0;
        foreach (var expiredRequest in expiredRequests)
        {
            try
            {
                using var itemScope = scopeFactory.CreateScope();
                var provider = itemScope.ServiceProvider;
                var distributedLock = provider.GetRequiredService<IDistributedLock>();
                var auditService = provider.GetRequiredService<IAuditService>();

                await using var walletLock = await distributedLock.AcquireAsync(
                    $"wallet:{expiredRequest.OwnerId:N}",
                    _lockExpiry,
                    ct);

                if (walletLock is null || !walletLock.IsAcquired)
                    continue;

                var context = provider.GetRequiredService<DBContext>();
                var unitOfWork = provider.GetRequiredService<IUnitOfWork>();
                var wasProcessed = await unitOfWork.ExecuteTransactionAsync(async cancellationToken =>
                {
                    var wallet = await context.Wallets
                        .IgnoreQueryFilters()
                        .Include(w => w.DebitRequests)
                        .Include(w => w.Reservations.Where(
                            reservation => reservation.Status == WalletReservationStatus.Active))
                        .FirstOrDefaultAsync(
                            w => w.OwnerId == Domain.User.ValueObjects.UserId.From(expiredRequest.OwnerId),
                            cancellationToken);

                    if (wallet is null)
                        return false;

                    var request = wallet.DebitRequests.FirstOrDefault(
                        item => item.Id.Value == expiredRequest.RequestId);
                    if (request is null ||
                        request.Status != WalletDebitRequestStatus.Pending ||
                        request.ExpiresAt > now)
                    {
                        return false;
                    }

                    wallet.ExpireDebitRequest(Domain.Wallet.ValueObjects.WalletDebitRequestId.From(
                        expiredRequest.RequestId), now);
                    await unitOfWork.SaveChangesAsync(cancellationToken);
                    return true;
                }, result => result, ct);

                if (!wasProcessed)
                    continue;

                processed++;
                await auditService.LogInformationAsync(
                    $"Wallet debit request {expiredRequest.RequestId:N} expired and its reservation was settled.",
                    ct);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                using var errorScope = scopeFactory.CreateScope();
                await errorScope.ServiceProvider.GetRequiredService<IAuditService>()
                    .LogSystemEventAsync(
                        "WalletDebitRequestExpiryItemError",
                        $"خطا در انقضای درخواست کسر {expiredRequest.RequestId:N}: {ex.Message}",
                        ct);
            }
        }

        using var completionScope = scopeFactory.CreateScope();
        await completionScope.ServiceProvider.GetRequiredService<IAuditService>()
            .LogInformationAsync(
                $"Wallet Debit Request Expiry completed. Processed={processed}, Candidates={expiredRequests.Count}",
                ct);
    }

    private sealed record ExpiredDebitRequest(Guid RequestId, Guid OwnerId);
}
