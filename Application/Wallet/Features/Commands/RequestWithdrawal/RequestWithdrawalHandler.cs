using Application.Wallet.Features.Shared;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Domain.Wallet.Aggregates;
using Domain.Wallet.Enums;
using Domain.Wallet.Exceptions;
using Domain.Wallet.Interfaces;
using Domain.Wallet.ValueObjects;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Wallet.Features.Commands.RequestWithdrawal;

public sealed class RequestWithdrawalHandler(
    IWalletRepository walletRepository,
    IUserRepository userRepository,
    IWalletWithdrawalRepository withdrawalRepository,
    IAuditService auditService,
    IDateTimeProvider dateTimeProvider,
    ICurrentUserService currentUserService)
    : ICommandHandler<RequestWithdrawalCommand, Guid>
{
    private const int MaxPendingPerUser = 5;

    public async Task<ServiceResult<Guid>> Handle(
        RequestWithdrawalCommand request,
        CancellationToken ct)
    {
        UserId userId;
        IbanNumber iban;
        Money amount;

        try
        {
            userId = UserId.From(currentUserService.UserId!.Value);
        }
        catch (DomainException)
        {
            return ServiceResult<Guid>.Validation("شناسه کاربر نامعتبر است.");
        }

        try
        {
            amount = Money.Create(request.Amount);
        }
        catch (DomainException ex)
        {
            return ServiceResult<Guid>.Validation(ex.Message);
        }
        catch (ArgumentException ex)
        {
            return ServiceResult<Guid>.Validation(ex.Message);
        }

        try
        {
            iban = IbanNumber.Create(request.Iban);
        }
        catch (DomainException ex)
        {
            return ServiceResult<Guid>.Validation(ex.Message);
        }

        var accountHolder = request.AccountHolder?.Trim() ?? string.Empty;
        if (accountHolder.Length < 3)
            return ServiceResult<Guid>.Validation("نام صاحب حساب باید حداقل ۳ کاراکتر باشد.");

        var description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description!.Trim();

        try
        {
            if (!await WalletOwnerActivityPolicy.CanStartNewOperationAsync(userRepository, userId, ct))
                return ServiceResult<Guid>.Failure(WalletOwnerActivityPolicy.InactiveOwnerMessage);

            var pendingCount = await withdrawalRepository
                .CountByUserAndStatusAsync(userId, WalletWithdrawalStatus.Pending, ct);

            if (pendingCount >= MaxPendingPerUser)
                return ServiceResult<Guid>.Conflict(
                    $"شما بیش از {MaxPendingPerUser} درخواست برداشت در انتظار بررسی دارید.");

            var now = dateTimeProvider.UtcNow;
            var wallet = await walletRepository.GetByUserIdForUpdateAsync(userId, ct);
            if (wallet is null)
            {
                wallet = Domain.Wallet.Aggregates.Wallet.Create(userId, now);
                await walletRepository.AddAsync(wallet, ct);
            }

            if (!wallet.IsActive)
                return ServiceResult<Guid>.Failure("کیف پول شما غیرفعال است.");

            if (wallet.AvailableBalance.IsLessThan(amount))
                return ServiceResult<Guid>.Validation(
                    $"موجودی قابل برداشت کافی نیست. موجودی فعلی: {wallet.AvailableBalance.Amount:N0} تومان.");

            var reservationId = WalletReservationId.NewId();
            wallet.CreateReservation(reservationId, amount, "withdrawal-request", now);

            var withdrawal = WalletWithdrawalRequest.Create(
                userId,
                amount,
                iban,
                accountHolder,
                reservationId,
                now,
                description);

            walletRepository.Update(wallet);
            await withdrawalRepository.AddAsync(withdrawal, ct);

            return ServiceResult<Guid>.Success(withdrawal.Id.Value);
        }
        catch (InsufficientWalletBalanceException ex)
        {
            return ServiceResult<Guid>.Validation(ex.Message);
        }
        catch (WalletInactiveException)
        {
            return ServiceResult<Guid>.Failure("کیف پول شما غیرفعال است.");
        }
        catch (ConcurrencyException)
        {
            await auditService.LogSystemEventAsync(
                "WithdrawalRequestConcurrencyConflict",
                $"تعارض همزمانی در ثبت درخواست برداشت کاربر {currentUserService.UserId.Value}",
                ct);
            return ServiceResult<Guid>.Conflict("تعارض همزمانی رخ داد. لطفاً مجدداً تلاش کنید.");
        }
        catch (DomainException ex)
        {
            return ServiceResult<Guid>.Validation(ex.Message);
        }
        catch (Exception ex)
        {
            await auditService.LogErrorAsync(
                $"[Withdrawal] Unexpected error for user {currentUserService.UserId.Value}: {ex.Message}",
                ct);
            return ServiceResult<Guid>.Failure("خطا در ثبت درخواست برداشت.");
        }
    }
}
