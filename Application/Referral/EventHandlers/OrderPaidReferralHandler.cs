using Application.Referral.Options;
using Domain.Order.Events;
using Domain.Referral.Enums;
using Domain.Referral.Interfaces;
using Domain.User.Interfaces;
using Domain.Wallet.Aggregates;
using Domain.Wallet.Enums;
using Domain.Wallet.Interfaces;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;
using SharedContracts.FeatureManagement;

namespace Application.Referral.EventHandlers;

public sealed class OrderPaidReferralHandler(
    IReferralRepository referralRepository,
    IUserRepository userRepository,
    IWalletRepository walletRepository,
    IWalletFraudAlertRepository fraudAlertRepository,
    IMediator mediator,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider,
    IOptions<ReferralOptions> options)
    : INotificationHandler<DomainEventNotification<OrderPaidEvent>>
{
    private readonly ReferralOptions _options = options.Value;

    public async Task Handle(DomainEventNotification<OrderPaidEvent> notification, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ReferralProgram))
            return;

        var evt = notification.DomainEvent;
        var relation = await referralRepository.GetByRefereeUserIdAsync(evt.UserId, ct);
        if (relation is null || relation.Status != ReferralStatus.Pending || relation.QualifiedOrderId is not null)
            return;

        var now = dateTimeProvider.UtcNow;
        var referrer = await userRepository.GetByIdAsync(relation.ReferrerUserId, ct);
        var referee = await userRepository.GetByIdAsync(relation.RefereeUserId, ct);

        if (referrer is null || referee is null)
        {
            relation.Reject(now);
            referralRepository.Update(relation);
            await unitOfWork.SaveChangesAsync(ct);
            return;
        }

        var samePhone = referrer.PhoneNumber is not null
            && referee.PhoneNumber is not null
            && referrer.PhoneNumber.Value == referee.PhoneNumber.Value;
        var loop = await referralRepository.HasRelationBetweenAsync(referee.Id, referrer.Id, ct);

        if (samePhone || loop)
        {
            relation.Hold(samePhone ? "SamePhone" : "ReferralLoop", now);
            referralRepository.Update(relation);

            var wallet = await walletRepository.GetByUserIdAsync(referrer.Id, ct);
            if (wallet is not null)
            {
                var alert = WalletFraudAlert.Raise(
                    wallet.Id,
                    referrer.Id,
                    samePhone ? "ReferralSamePhone" : "ReferralLoop",
                    FraudAlertSeverity.Medium,
                    "ارجاع مشکوک به تقلب شناسایی و پاداش آن معلق شد.",
                    now);
                await fraudAlertRepository.AddAsync(alert, ct);
            }

            await unitOfWork.SaveChangesAsync(ct);
            return;
        }

        var monthStart = now.AddDays(-30);
        if (await referralRepository.CountRewardedSinceAsync(referrer.Id, monthStart, ct) >= _options.MonthlyCap)
        {
            relation.Hold("MonthlyCapExceeded", now);
            referralRepository.Update(relation);
            await unitOfWork.SaveChangesAsync(ct);
            return;
        }

        var referrerResult = await mediator.Send(new Wallet.Features.Commands.CreditWallet.CreditWalletCommand(
            referrer.Id.Value,
            _options.RewardReferrer,
            WalletTransactionType.Credit,
            WalletReferenceType.Referral,
            evt.OrderId.Value.ToString(),
            $"referral-referrer-{evt.OrderId.Value:N}",
            Description: "پاداش ارجاع دوستان"), ct);

        var refereeResult = await mediator.Send(new Wallet.Features.Commands.CreditWallet.CreditWalletCommand(
            referee.Id.Value,
            _options.RewardReferee,
            WalletTransactionType.Credit,
            WalletReferenceType.Referral,
            evt.OrderId.Value.ToString(),
            $"referral-referee-{evt.OrderId.Value:N}",
            Description: "پاداش ثبت‌نام با کد ارجاع"), ct);

        if (referrerResult.IsFailure || refereeResult.IsFailure)
            throw new InvalidOperationException("ثبت پاداش ارجاع ناموفق بود و برای تلاش مجدد بازگردانده می‌شود.");

        relation.MarkRewarded(evt.OrderId, _options.RewardReferrer, _options.RewardReferee, now);
        referralRepository.Update(relation);
        await unitOfWork.SaveChangesAsync(ct);
    }
}
