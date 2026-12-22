using Domain.GiftCard.Enums;
using Domain.GiftCard.Interfaces;
using Domain.Order.Events;
using Domain.User.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.GiftCard.EventHandlers;

public sealed class VoidGiftCardsOnOrderCancelledHandler(
    IGiftCardRepository giftCardRepository,
    IAuditService auditService,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager)
    : INotificationHandler<DomainEventNotification<OrderCancelledEvent>>
{
    public async Task Handle(DomainEventNotification<OrderCancelledEvent> notification, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.GiftCards))
            return;

        var cards = await giftCardRepository.ListByOrderAsync(notification.DomainEvent.OrderId, ct);
        foreach (var card in cards)
        {
            if (card.Status == GiftCardStatus.Issued)
            {
                card.Void(DateTime.UtcNow);
                giftCardRepository.Update(card);
            }
            else if (card.Status == GiftCardStatus.Redeemed)
            {
                await auditService.LogWarningAsync(
                    $"GiftCardRedeemedOnCancelledOrder: card {card.Id.Value} for order {card.OrderId.Value} was already redeemed; no negative balance applied.",
                    ct);
            }
        }

        await unitOfWork.SaveChangesAsync(ct);
    }
}
