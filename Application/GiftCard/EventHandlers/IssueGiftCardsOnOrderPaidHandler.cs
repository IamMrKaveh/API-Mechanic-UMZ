using Application.GiftCard.Options;
using Application.GiftCard.Services;
using Application.Notification.Contracts;
using GiftCardEntity = global::Domain.GiftCard.Aggregates.GiftCard;
using Domain.GiftCard.Interfaces;
using Domain.Notification.ValueObjects;
using Domain.Order.Events;
using Domain.Order.Interfaces;
using Domain.Product.Interfaces;
using Domain.User.Interfaces;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.GiftCard.EventHandlers;

public sealed class IssueGiftCardsOnOrderPaidHandler(
    IGiftCardRepository giftCardRepository,
    IOrderRepository orderRepository,
    IProductRepository productRepository,
    IUserRepository userRepository,
    INotificationService notificationService,
    IEmailService emailService,
    GiftCardCodeService codeService,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider,
    IOptions<GiftCardOptions> options)
    : INotificationHandler<DomainEventNotification<OrderPaidEvent>>
{
    private readonly GiftCardOptions _options = options.Value;

    public async Task Handle(DomainEventNotification<OrderPaidEvent> notification, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.GiftCards))
            return;

        var evt = notification.DomainEvent;
        if (await giftCardRepository.ExistsForOrderAsync(evt.OrderId, ct))
            return;

        var order = await orderRepository.FindByIdAsync(evt.OrderId, ct);
        if (order is null)
            return;

        var user = await userRepository.GetByIdAsync(order.UserId, ct);
        var now = dateTimeProvider.UtcNow;
        var expiresAt = now.AddDays(_options.ValidityDays);

        foreach (var item in order.OrderItems)
        {
            var product = await productRepository.GetByIdAsync(item.ProductId, ct);
            if (product is null || !product.IsGiftCard)
                continue;

            for (var unit = 0; unit < item.Quantity; unit++)
            {
                var rawCode = codeService.Generate();
                var card = GiftCardEntity.Issue(
                    codeService.Hash(rawCode),
                    order.Id,
                    item.ProductId,
                    item.UnitPrice.Amount,
                    now,
                    expiresAt);
                await giftCardRepository.AddAsync(card, ct);

                if (user is null)
                    continue;

                var message = $"کد کارت هدیه شما: {rawCode} (مبلغ {card.Amount:N0}، اعتبار تا {expiresAt:yyyy/MM/dd})";
                await notificationService.CreateNotificationAsync(
                    user.Id,
                    "کارت هدیه شما صادر شد",
                    message,
                    NotificationType.GiftCard.Value,
                    "/dashboard/wallet",
                    card.Id.Value,
                    nameof(GiftCardEntity),
                    ct);

                if (await notificationService.IsChannelEnabledAsync(user.Id, NotificationChannel.Email, ct)
                    && !user.Email.Value.EndsWith("@temp.local", StringComparison.OrdinalIgnoreCase))
                {
                    await emailService.SendEmailAsync(
                        user.Email.Value,
                        "کارت هدیه شما در لِدکا",
                        message,
                        ct);
                }
            }
        }

        await unitOfWork.SaveChangesAsync(ct);
    }
}
