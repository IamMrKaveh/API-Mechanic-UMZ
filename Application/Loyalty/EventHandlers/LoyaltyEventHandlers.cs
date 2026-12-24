using Application.Loyalty.Contracts;
using Domain.Order.Events;
using Domain.Order.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Loyalty.EventHandlers;

public sealed class OrderPaidLoyaltyHandler(
    ILoyaltyService loyaltyService,
    IFeatureManager featureManager)
    : INotificationHandler<DomainEventNotification<OrderPaidEvent>>
{
    public async Task Handle(DomainEventNotification<OrderPaidEvent> notification, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Loyalty))
            return;

        var @event = notification.DomainEvent;
        await loyaltyService.EarnForOrderAsync(
            @event.OrderId.Value,
            @event.UserId.Value,
            @event.PaidAmount,
            ct);
    }
}

public sealed class OrderCancelledLoyaltyHandler(
    ILoyaltyService loyaltyService,
    IFeatureManager featureManager)
    : INotificationHandler<DomainEventNotification<OrderCancelledEvent>>
{
    public async Task Handle(DomainEventNotification<OrderCancelledEvent> notification, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Loyalty))
            return;

        var @event = notification.DomainEvent;

        await loyaltyService.ReleaseRedemptionAsync(@event.OrderId.Value, ct);

        if (@event.WasPaid)
            await loyaltyService.ReverseForOrderAsync(@event.OrderId.Value, 1m, ct);
    }
}

public sealed class OrderExpiredLoyaltyHandler(
    ILoyaltyService loyaltyService,
    IFeatureManager featureManager)
    : INotificationHandler<DomainEventNotification<OrderExpiredEvent>>
{
    public async Task Handle(DomainEventNotification<OrderExpiredEvent> notification, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Loyalty))
            return;

        await loyaltyService.ReleaseRedemptionAsync(notification.DomainEvent.OrderId.Value, ct);
    }
}

public sealed class OrderReturnedLoyaltyHandler(
    ILoyaltyService loyaltyService,
    IFeatureManager featureManager)
    : INotificationHandler<DomainEventNotification<OrderStatusChangedEvent>>
{
    public async Task Handle(DomainEventNotification<OrderStatusChangedEvent> notification, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Loyalty))
            return;

        if (notification.DomainEvent.NewStatus != OrderStatusValue.Returned)
            return;

        await loyaltyService.ReverseForOrderAsync(notification.DomainEvent.OrderId.Value, 1m, ct);
    }
}
