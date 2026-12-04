using Application.Payment.Contracts;
using Application.Payment.Features.Shared;
using SharedKernel.Exceptions;

namespace Infrastructure.BackgroundJobs;

public sealed class PaymentReconciliationJob(
    IServiceScopeFactory scopeFactory,
    IDateTimeProvider dateTimeProvider) : BackgroundService
{
    private static readonly TimeSpan ReconciliationInterval = TimeSpan.FromHours(6);
    private static readonly TimeSpan ReconciliationWindow = TimeSpan.FromHours(12);
    private static readonly TimeSpan LockExpiry = TimeSpan.FromHours(1);
    private const int BatchSize = 100;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using (var startScope = scopeFactory.CreateScope())
        {
            await startScope.ServiceProvider.GetRequiredService<IAuditService>()
                .LogInformationAsync("Payment Reconciliation Service started.", ct);
        }

        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var lockScope = scopeFactory.CreateScope();
                var distributedLock = lockScope.ServiceProvider.GetRequiredService<IDistributedLock>();

                await using var lockHandle = await distributedLock.AcquireAsync(
                    "jobs:payment-reconciliation", LockExpiry, ct);

                if (lockHandle is not null && lockHandle.IsAcquired)
                {
                    await RunReconciliationAsync(ct);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                using var errorScope = scopeFactory.CreateScope();
                await errorScope.ServiceProvider.GetRequiredService<IAuditService>()
                    .LogErrorAsync($"Error during payment reconciliation: {ex.Message}", ct);
            }

            await Task.Delay(ReconciliationInterval, ct);
        }

        using var stopScope = scopeFactory.CreateScope();
        await stopScope.ServiceProvider.GetRequiredService<IAuditService>()
            .LogInformationAsync("Payment Reconciliation Service stopped.", ct);
    }

    private async Task RunReconciliationAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DBContext>();
        var gatewayFactory = scope.ServiceProvider.GetRequiredService<IPaymentGatewayFactory>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var auditService = scope.ServiceProvider.GetRequiredService<IAuditService>();

        var threshold = dateTimeProvider.UtcNow.Subtract(ReconciliationWindow);
        var totalReconciled = 0;
        var totalFailed = 0;
        var totalManualReview = 0;

        // Exceptions and manual-review rows are skipped only for this run. Transient
        // failures remain Pending and can succeed on the next scheduled run.
        var skippedTransactionIds = new List<Domain.Payment.ValueObjects.PaymentTransactionId>();

        // Recover rows written as Failed by older reconciliation code. A gateway
        // success never pays these rows automatically; an operator must review them.
        var previouslyFailed = await dbContext.PaymentTransactions
            .Where(t =>
                t.Status == Domain.Payment.ValueObjects.PaymentStatus.Failed &&
                t.ErrorMessage != null &&
                t.ErrorMessage.StartsWith("Reconciliation:") &&
                !t.IsVerificationInProgress)
            .OrderBy(t => t.CreatedAt)
            .Take(BatchSize)
            .ToListAsync(ct);

        foreach (var tx in previouslyFailed)
        {
            try
            {
                var gateway = gatewayFactory.GetGateway(tx.Gateway.Value);
                var verifyValue = await gateway.VerifyAsync(tx.Authority.Value, tx.Amount, ct);

                if (verifyValue.IsVerified)
                {
                    var reason = verifyValue.RefId is > 0
                        ? $"Reconciliation: the gateway confirmed this previously failed transaction (RefId {verifyValue.RefId.Value}); manual review is required."
                        : "Reconciliation: the gateway confirmed this previously failed transaction but returned no valid RefId; manual review is required.";

                    tx.MarkAsNeedsManualReview(dateTimeProvider.UtcNow, reason);
                    totalManualReview++;
                    skippedTransactionIds.Add(tx.Id);
                }
            }
            catch (TransientGatewayException ex)
            {
                skippedTransactionIds.Add(tx.Id);
                await auditService.LogWarningAsync(
                    $"[Reconciliation] Transient error while rechecking failed transaction {tx.Id.Value}: {ex.Message}", ct);
            }
            catch (PermanentGatewayException)
            {
                // The original definitive rejection still stands.
            }
            catch (ExternalServiceException ex)
            {
                skippedTransactionIds.Add(tx.Id);
                await auditService.LogWarningAsync(
                    $"[Reconciliation] Inconclusive gateway response for failed transaction {tx.Id.Value}: {ex.Message}", ct);
            }
            catch (Exception ex)
            {
                skippedTransactionIds.Add(tx.Id);
                await auditService.LogErrorAsync(
                    $"[Reconciliation] Failed to recheck transaction {tx.Id.Value}: {ex.Message}", ct);
            }
        }

        if (totalManualReview > 0)
            await unitOfWork.SaveChangesAsync(ct);

        const int MaxIterations = 50;
        var iteration = 0;

        while (iteration++ < MaxIterations)
        {
            var skipIds = skippedTransactionIds.ToList();

            var batch = await dbContext.PaymentTransactions
                .Where(t =>
                    t.Status == Domain.Payment.ValueObjects.PaymentStatus.Pending &&
                    t.CreatedAt <= threshold &&
                    !t.IsVerificationInProgress &&
                    !skipIds.Contains(t.Id))
                .OrderBy(t => t.CreatedAt)
                .Take(BatchSize)
                .ToListAsync(ct);

            if (batch.Count == 0)
                break;

            if (batch.Count < BatchSize)
                iteration = MaxIterations;

            var batchReconciled = 0;
            var batchFailed = 0;
            var batchManualReview = 0;

            foreach (var tx in batch)
            {
                try
                {
                    var gateway = gatewayFactory.GetGateway(tx.Gateway.Value);
                    var verifyValue = await gateway.VerifyAsync(tx.Authority.Value, tx.Amount, ct);

                    if (verifyValue.IsVerified && verifyValue.RefId.HasValue && verifyValue.RefId.Value > 0)
                    {
                        tx.MarkAsSuccess(verifyValue.RefId.Value, dateTimeProvider.UtcNow, verifyValue.Fee);
                        batchReconciled++;

                        await auditService.LogWarningAsync(
                            $"[Reconciliation] Transaction {tx.Id.Value} was PAID but showed Pending. Fixed.", ct);
                    }
                    else if (verifyValue.IsVerified)
                    {
                        tx.MarkAsNeedsManualReview(
                            dateTimeProvider.UtcNow,
                            "Reconciliation: the gateway reported a successful code without a valid RefId; manual review is required.");
                        batchManualReview++;
                        skippedTransactionIds.Add(tx.Id);
                    }
                    else
                    {
                        tx.MarkAsFailed(dateTimeProvider.UtcNow, "Reconciliation: پرداخت تأیید نشد.");
                        batchFailed++;
                    }
                }
                catch (TransientGatewayException ex)
                {
                    skippedTransactionIds.Add(tx.Id);
                    await auditService.LogWarningAsync(
                        $"[Reconciliation] Transient gateway error for transaction {tx.Id.Value}; retry is scheduled: {ex.Message}", ct);
                }
                catch (PermanentGatewayException ex)
                {
                    tx.MarkAsFailed(dateTimeProvider.UtcNow, $"Reconciliation: {ex.Message}");
                    batchFailed++;
                }
                catch (ExternalServiceException ex)
                {
                    skippedTransactionIds.Add(tx.Id);
                    await auditService.LogWarningAsync(
                        $"[Reconciliation] Inconclusive gateway response for transaction {tx.Id.Value}: {ex.Message}", ct);
                }
                catch (Exception ex)
                {
                    skippedTransactionIds.Add(tx.Id);
                    await auditService.LogErrorAsync(
                        $"[Reconciliation] Failed to check transaction {tx.Id.Value}: {ex.Message}", ct);
                }
            }

            if (batchReconciled > 0 || batchFailed > 0 || batchManualReview > 0)
                await unitOfWork.SaveChangesAsync(ct);

            totalReconciled += batchReconciled;
            totalFailed += batchFailed;
            totalManualReview += batchManualReview;
        }

        await auditService.LogInformationAsync(
            $"[Reconciliation] Complete. Reconciled={totalReconciled}, Failed={totalFailed}, ManualReview={totalManualReview}, Skipped={skippedTransactionIds.Count}", ct);
    }
}
