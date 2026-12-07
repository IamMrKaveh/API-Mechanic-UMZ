using Application.Wallet.Features.Shared;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Domain.Wallet.Exceptions;
using Domain.Wallet.Interfaces;
using Domain.Wallet.ValueObjects;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Wallet.Features.Commands.RequestWalletDebit;

public sealed class RequestWalletDebitHandler(
    IWalletRepository walletRepository,
    IUserRepository userRepository,
    IDistributedLock distributedLock,
    IDateTimeProvider dateTimeProvider,
    ICurrentUserService currentUserService)
    : ICommandHandler<RequestWalletDebitCommand, Guid>
{
    private const string DefaultCurrency = "IRT";
    private static readonly TimeSpan WalletLockExpiry = TimeSpan.FromSeconds(10);

    public async Task<ServiceResult<Guid>> Handle(RequestWalletDebitCommand request, CancellationToken ct)
    {
        var userId = UserId.From(request.UserId);
        var adminId = UserId.From(currentUserService.UserId!.Value);

        await using var lockHandle = await distributedLock.AcquireAsync(
            $"wallet:{userId.Value:N}",
            WalletLockExpiry,
            ct);

        if (lockHandle is null || !lockHandle.IsAcquired)
            return ServiceResult<Guid>.Conflict("عملیات دیگری روی کیف پول در حال انجام است.");

        try
        {
            if (!await WalletOwnerActivityPolicy.CanStartNewOperationAsync(userRepository, userId, ct))
                return ServiceResult<Guid>.Failure(WalletOwnerActivityPolicy.InactiveOwnerMessage);

            var walletResult = await (walletRepository.GetByUserIdForUpdateAsync(userId, ct)).OrNotFoundAsync("کیف پول کاربر یافت نشد.");
            if (walletResult.IsFailure) return walletResult.Error;
            var wallet = walletResult.Value;

            var requestId = WalletDebitRequestId.NewId();
            var amount = Money.Create(request.Amount, DefaultCurrency);

            var now = dateTimeProvider.UtcNow;
            wallet.CreateDebitRequest(
                requestId,
                amount,
                request.Reason,
                request.Description,
                adminId,
                TimeSpan.FromHours(request.ExpiryHours),
                now);

            walletRepository.Update(wallet);

            return ServiceResult<Guid>.Success(requestId.Value);
        }
        catch (InsufficientWalletBalanceException ex)
        {
            return ServiceResult<Guid>.Failure(ex.Message);
        }
        catch (WalletInactiveException)
        {
            return ServiceResult<Guid>.Failure("کیف پول کاربر مسدود است. ابتدا آن را رفع مسدودی کنید.");
        }
        catch (ConcurrencyException)
        {
            return ServiceResult<Guid>.Conflict("تعارض همزمانی رخ داد. لطفاً مجدداً تلاش کنید.");
        }
        catch (DomainException ex)
        {
            return ServiceResult<Guid>.Failure(ex.Message, ErrorType.BusinessRule);
        }
    }
}
