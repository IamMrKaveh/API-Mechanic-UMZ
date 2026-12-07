using Application.Wallet.Features.Shared;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Domain.Wallet.Exceptions;
using Domain.Wallet.Interfaces;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Wallet.Features.Commands.DebitWallet;

public class DebitWalletHandler(
    IWalletRepository walletRepository,
    IWalletLedgerRepository ledgerRepository,
    IUserRepository userRepository,
    IAuditService auditService,
    ICurrentUserService currentUserService,
    IDateTimeProvider dateTimeProvider,
    IDistributedLock distributedLock)
    : ICommandHandler<DebitWalletCommand, Unit>
{
    private const string DefaultCurrency = "IRT";
    private static readonly TimeSpan WalletLockExpiry = TimeSpan.FromSeconds(10);

    public async Task<ServiceResult<Unit>> Handle(DebitWalletCommand request, CancellationToken ct)
    {
        var userId = UserId.From(request.UserId);

        await using var lockHandle = await distributedLock.AcquireAsync(
            $"wallet:{userId.Value:N}", WalletLockExpiry, ct);

        if (lockHandle is null || !lockHandle.IsAcquired)
            return ServiceResult<Unit>.Conflict("عملیات دیگری روی کیف پول در حال انجام است. لطفاً مجدداً تلاش کنید.");

        try
        {
            var alreadyProcessed = await walletRepository.HasIdempotencyKeyAsync(userId, request.IdempotencyKey, ct);
            if (alreadyProcessed)
                return ServiceResult<Unit>.Success(Unit.Value);

            if (!await WalletOwnerActivityPolicy.CanStartNewOperationAsync(userRepository, userId, ct))
                return ServiceResult<Unit>.Failure(WalletOwnerActivityPolicy.InactiveOwnerMessage);

            var walletResult = await (walletRepository.GetByUserIdForUpdateAsync(userId, ct)).OrNotFoundAsync("کیف پول یافت نشد.");
            if (walletResult.IsFailure) return walletResult.Error;
            var wallet = walletResult.Value;

            var now = dateTimeProvider.UtcNow;
            var amount = Money.Create(request.Amount, DefaultCurrency);
            var referenceId = string.IsNullOrWhiteSpace(request.ReferenceId)
                ? currentUserService.UserId!.Value.ToString()
                : request.ReferenceId!;

            // The ledger entry is written in the same transaction as the
            // balance change.
            var ledgerEntry = wallet.DebitWithLedger(
                amount,
                request.Description ?? request.TransactionType.ToString(),
                referenceId,
                now,
                request.IdempotencyKey);

            walletRepository.Update(wallet);
            await ledgerRepository.AddAsync(ledgerEntry, ct);

            return ServiceResult<Unit>.Success(Unit.Value);
        }
        catch (InsufficientWalletBalanceException ex)
        {
            return ServiceResult<Unit>.Failure(ex.Message);
        }
        catch (ConcurrencyException)
        {
            await auditService.LogSystemEventAsync(
                "WalletDebitConcurrencyConflict",
                $"تعارض همزمانی در برداشت از کیف پول. IdempotencyKey: {request.IdempotencyKey}",
                ct);
            return ServiceResult<Unit>.Conflict("تعارض همزمانی رخ داد. لطفاً مجدداً تلاش کنید.");
        }
        catch (DomainException ex)
        {
            return ServiceResult<Unit>.Failure(ex.Message, ErrorType.BusinessRule);
        }
    }
}
