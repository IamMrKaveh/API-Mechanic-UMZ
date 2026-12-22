using Domain.Order.Events;
using Domain.Referral.Enums;
using Domain.Referral.Interfaces;
using Domain.Wallet.Enums;
using Domain.Wallet.Interfaces;
using Microsoft.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;
using SharedContracts.FeatureManagement;

namespace Application.Referral.EventHandlers;

public sealed class OrderCancelledReferralHandler(
    IReferralRepository referralRepository,
    IWalletRepository walletRepository,
    IWalletLedgerRepository ledgerRepository,
    IDistributedLock distributedLock,
    IAuditService auditService,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<OrderCancelledEvent>>
{
    public async Task Handle(DomainEventNotification<OrderCancelledEvent> notification, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ReferralProgram))
            return;

        var evt = notification.DomainEvent;
        if (!evt.WasPaid)
            return;

        var relation = await referralRepository.GetByQualifiedOrderIdAsync(evt.OrderId, ct);
        if (relation is null || relation.Status != ReferralStatus.Rewarded)
            return;

        var now = dateTimeProvider.UtcNow;
        await ReverseAsync(relation.ReferrerUserId, relation.RewardAmount, evt.OrderId.Value, now, ct);
        await ReverseAsync(relation.RefereeUserId, relation.RefereeRewardAmount, evt.OrderId.Value, now, ct);

        relation.Reject(now);
        referralRepository.Update(relation);
        await unitOfWork.SaveChangesAsync(ct);
    }

    private async Task ReverseAsync(
        Domain.User.ValueObjects.UserId userId,
        decimal amount,
        Guid orderId,
        DateTime now,
        CancellationToken ct)
    {
        await using var lockHandle = await distributedLock.AcquireAsync(
            $"wallet:{userId.Value:N}", TimeSpan.FromSeconds(10), ct);
        if (lockHandle is null || !lockHandle.IsAcquired)
            throw new InvalidOperationException("کیف پول برای برگشت پاداش ارجاع در دسترس نیست.");

        var idempotencyKey = $"referral-reversal-{orderId:N}-{userId.Value:N}";
        if (await walletRepository.HasIdempotencyKeyAsync(userId, idempotencyKey, ct))
            return;

        var wallet = await walletRepository.GetByUserIdForUpdateAsync(userId, ct);
        if (wallet is null || wallet.Balance.Amount < amount)
        {
            await auditService.LogWarningAsync(
                $"بازگرداندن پاداش ارجاع برای کاربر {userId.Value} ممکن نبود (موجودی کافی نیست).", ct);
            return;
        }

        var money = Money.Create(amount, wallet.Balance.Currency);
        var entry = wallet.DebitWithLedger(
            money,
            "برگشت پاداش ارجاع به دلیل لغو سفارش",
            orderId.ToString(),
            now,
            idempotencyKey);
        walletRepository.Update(wallet);
        await ledgerRepository.AddAsync(entry, ct);
    }
}
