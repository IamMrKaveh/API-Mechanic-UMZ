using Application.Wallet.Features.Shared;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Domain.Wallet.Enums;
using Domain.Wallet.Interfaces;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Wallet.Features.Commands.CreditWallet;

public class CreditWalletHandler(
    IWalletRepository walletRepository,
    IWalletLedgerRepository ledgerRepository,
    IUserRepository userRepository,
    IDistributedLock distributedLock,
    IAuditService auditService,
    IDateTimeProvider dateTimeProvider,
    ICurrentUserService currentUserService)
    : ICommandHandler<CreditWalletCommand, Unit>
{
    private const string AutoUnfreezeReason = "[ADMIN-CREDIT-AUTO-UNFREEZE]";
    private static readonly TimeSpan WalletLockExpiry = TimeSpan.FromSeconds(10);

    public async Task<ServiceResult<Unit>> Handle(CreditWalletCommand request, CancellationToken ct)
    {
        var userId = UserId.From(request.UserId);

        await using var lockHandle = await distributedLock.AcquireAsync(
            $"wallet:{userId.Value:N}",
            WalletLockExpiry,
            ct);

        if (lockHandle is null || !lockHandle.IsAcquired)
            return ServiceResult<Unit>.Conflict("عملیات دیگری روی کیف پول در حال انجام است. لطفاً مجدداً تلاش کنید.");

        try
        {
            var alreadyProcessed = await walletRepository.HasIdempotencyKeyAsync(userId, request.IdempotencyKey, ct);
            if (alreadyProcessed)
                return ServiceResult<Unit>.Success(Unit.Value);

            if (request.TransactionType != WalletTransactionType.Refund &&
                !await WalletOwnerActivityPolicy.CanStartNewOperationAsync(userRepository, userId, ct))
            {
                return ServiceResult<Unit>.Failure(WalletOwnerActivityPolicy.InactiveOwnerMessage);
            }

            var now = dateTimeProvider.UtcNow;
            var wallet = await walletRepository.GetByUserIdForUpdateAsync(userId, ct);
            if (wallet is null)
            {
                wallet = Domain.Wallet.Aggregates.Wallet.Create(userId, now);
                await walletRepository.AddAsync(wallet, ct);
            }

            var autoUnfrozen = false;
            UserId? adminIdForUnfreeze = null;

            if (wallet.IsActive is false && currentUserService.IsAdmin)
            {
                adminIdForUnfreeze = UserId.From(currentUserService.UserId!.Value);
                wallet.Unfreeze(adminIdForUnfreeze, AutoUnfreezeReason, now);
                autoUnfrozen = true;
            }

            // Credits are denominated in the wallet's own currency (wallets
            // are created in IRR by UserCreatedEventHandler); hardcoding IRT
            // here made every admin credit on an IRR wallet fail with a
            // currency-mismatch 500.
            var amount = Money.Create(request.Amount, wallet.Balance.Currency);
            var effectiveDescription = BuildEffectiveDescription(request);

            // The ledger entry is written in the same transaction as the
            // balance change, so the idempotency guard reads a row that is
            // already there and the ledger can never lag behind the balance.
            var ledgerEntry = wallet.CreditWithLedger(
                amount,
                effectiveDescription,
                request.ReferenceId,
                now,
                request.IdempotencyKey,
                request.CorrelationId);

            walletRepository.Update(wallet);
            await ledgerRepository.AddAsync(ledgerEntry, ct);

            if (autoUnfrozen && adminIdForUnfreeze is not null)
            {
                await auditService.LogSystemEventAsync(
                    "WalletAutoUnfrozenOnAdminCredit",
                    $"کیف پول کاربر {userId.Value} در حین شارژ ادمینی به‌صورت خودکار رفع مسدودی شد. ادمین: {adminIdForUnfreeze.Value}. علت: {AutoUnfreezeReason}.",
                    ct);
            }

            return ServiceResult<Unit>.Success(Unit.Value);
        }
        catch (ConcurrencyException)
        {
            await auditService.LogSystemEventAsync(
                "WalletCreditConcurrencyConflict",
                $"تعارض همزمانی در شارژ کیف پول کاربر {userId.Value}. IdempotencyKey: {request.IdempotencyKey}.",
                ct);
            return ServiceResult<Unit>.Conflict("تعارض همزمانی رخ داد. لطفاً مجدداً تلاش کنید.");
        }
        catch (DomainException ex)
        {
            return ServiceResult<Unit>.Failure(ex.Message, ErrorType.BusinessRule);
        }
    }

    private static string BuildEffectiveDescription(CreditWalletCommand request)
    {
        var baseDescription = string.IsNullOrWhiteSpace(request.Description)
            ? request.TransactionType.ToString()
            : request.Description!;

        if (request.AdjustmentType is null)
            return baseDescription;

        return baseDescription.Contains("[ADJUSTMENT-TYPE:", StringComparison.Ordinal)
            ? baseDescription
            : $"{baseDescription} | [ADJUSTMENT-TYPE:{request.AdjustmentType.Value}]";
    }
}
