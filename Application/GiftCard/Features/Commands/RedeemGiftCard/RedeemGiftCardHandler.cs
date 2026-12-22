using Application.GiftCard.Features.Shared;
using Application.GiftCard.Options;
using Application.GiftCard.Services;
using Application.Security.Contracts;
using Domain.GiftCard.Enums;
using Domain.GiftCard.Interfaces;
using Domain.User.ValueObjects;
using Domain.Wallet.Enums;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.GiftCard.Features.Commands.RedeemGiftCard;

public sealed class RedeemGiftCardHandler(
    IGiftCardRepository giftCardRepository,
    GiftCardCodeService codeService,
    IRateLimitService rateLimitService,
    ICurrentUserService currentUserService,
    IMediator mediator,
    IDistributedLock distributedLock,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider,
    IOptions<GiftCardOptions> options)
    : ICommandHandler<RedeemGiftCardCommand, RedeemGiftCardResultDto>
{
    private const string UniformError = "کد هدیه نامعتبر یا غیرقابل استفاده است.";
    private readonly GiftCardOptions _options = options.Value;

    public async Task<ServiceResult<RedeemGiftCardResultDto>> Handle(
        RedeemGiftCardCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.GiftCards))
            return ServiceResult<RedeemGiftCardResultDto>.Failure(UniformError);

        if (!currentUserService.UserId.HasValue)
            return ServiceResult<RedeemGiftCardResultDto>.Unauthorized("کاربر احراز هویت نشده است.");

        var userId = UserId.From(currentUserService.UserId.Value);
        var userKey = $"giftcard:redeem:user:{userId.Value:N}";
        var ipKey = $"giftcard:redeem:ip:{currentUserService.IpAddress ?? "unknown"}";

        var userLimit = await rateLimitService.IsLimitedAsync(
            userKey, _options.RedeemRateLimitAttempts, _options.RedeemRateLimitWindowMinutes);
        var ipLimit = await rateLimitService.IsLimitedAsync(
            ipKey, _options.RedeemRateLimitAttempts, _options.RedeemRateLimitWindowMinutes);

        if (userLimit.IsLimited || ipLimit.IsLimited)
            return ServiceResult<RedeemGiftCardResultDto>.Failure(
                "تعداد تلاش برای استفاده از کد هدیه بیش از حد مجاز است. لطفاً بعداً تلاش کنید.",
                ErrorType.RateLimitExceeded);

        if (!GiftCardCodeService.IsValidFormat(request.Code))
            return ServiceResult<RedeemGiftCardResultDto>.Failure(UniformError);

        var hash = codeService.Hash(request.Code);
        await using var lockHandle = await distributedLock.AcquireAsync(
            $"giftcard:redeem:{hash}", TimeSpan.FromSeconds(15), ct);
        if (lockHandle is null || !lockHandle.IsAcquired)
            return ServiceResult<RedeemGiftCardResultDto>.Conflict(
                "عملیات دیگری روی این کارت هدیه در حال انجام است. لطفاً مجدداً تلاش کنید.");

        var card = await giftCardRepository.GetByCodeHashAsync(hash, ct);
        if (card is null)
            return ServiceResult<RedeemGiftCardResultDto>.Failure(UniformError);

        var now = dateTimeProvider.UtcNow;
        if (card.Status == GiftCardStatus.Issued && card.IsExpired(now))
        {
            card.Expire(now);
            giftCardRepository.Update(card);
            return ServiceResult<RedeemGiftCardResultDto>.Failure(UniformError);
        }

        if (card.Status != GiftCardStatus.Issued)
            return ServiceResult<RedeemGiftCardResultDto>.Failure(UniformError);

        card.Redeem(userId, now);
        giftCardRepository.Update(card);

        var creditResult = await mediator.Send(
            new Wallet.Features.Commands.CreditWallet.CreditWalletCommand(
                userId.Value,
                card.Amount,
                WalletTransactionType.Credit,
                WalletReferenceType.GiftCard,
                card.Id.Value.ToString(),
                $"giftcard-redeem-{card.Id.Value:N}",
                Description: "اعتبار کارت هدیه"), ct);

        if (creditResult.IsFailure)
            return ServiceResult<RedeemGiftCardResultDto>.Failure(creditResult.Error);

        return ServiceResult<RedeemGiftCardResultDto>.Success(new RedeemGiftCardResultDto
        {
            Amount = card.Amount
        });
    }
}
