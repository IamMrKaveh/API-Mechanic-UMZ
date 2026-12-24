using Application.Risk.Contracts;
using Domain.Order.Events;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Risk.EventHandlers;

public sealed class OrderCreatedRiskHandler(
    IOrderRiskService riskService,
    IFeatureManager featureManager)
    : INotificationHandler<DomainEventNotification<OrderCreatedEvent>>
{
    public async Task Handle(DomainEventNotification<OrderCreatedEvent> notification, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.RiskScoring))
            return;

        await riskService.AssessOrderAsync(notification.DomainEvent.OrderId.Value, ct);
    }
}
