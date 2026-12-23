using Application.Tax.Services;
using Domain.Order.Events;
using Domain.Order.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Tax.EventHandlers;

public sealed class OrderPaidInvoiceHandler(
    IInvoiceIssuingService invoiceIssuingService,
    IFeatureManager featureManager)
    : INotificationHandler<DomainEventNotification<OrderPaidEvent>>
{
    public async Task Handle(
        DomainEventNotification<OrderPaidEvent> notification,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.TaxInvoice))
            return;

        await invoiceIssuingService.IssueForOrderAsync(notification.DomainEvent.OrderId.Value, ct);
    }
}

public sealed class OrderCancelledCreditNoteHandler(
    IInvoiceIssuingService invoiceIssuingService,
    IFeatureManager featureManager)
    : INotificationHandler<DomainEventNotification<OrderCancelledEvent>>
{
    public async Task Handle(
        DomainEventNotification<OrderCancelledEvent> notification,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.TaxInvoice))
            return;

        if (!notification.DomainEvent.WasPaid)
            return;

        await invoiceIssuingService.IssueCreditNoteAsync(
            notification.DomainEvent.OrderId.Value,
            notification.DomainEvent.CancellationReason,
            ct);
    }
}

public sealed class OrderReturnedCreditNoteHandler(
    IInvoiceIssuingService invoiceIssuingService,
    IFeatureManager featureManager)
    : INotificationHandler<DomainEventNotification<OrderStatusChangedEvent>>
{
    public async Task Handle(
        DomainEventNotification<OrderStatusChangedEvent> notification,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.TaxInvoice))
            return;

        if (notification.DomainEvent.NewStatus != OrderStatusValue.Returned)
            return;

        await invoiceIssuingService.IssueCreditNoteAsync(
            notification.DomainEvent.OrderId.Value,
            "بازگشت سفارش",
            ct);
    }
}
