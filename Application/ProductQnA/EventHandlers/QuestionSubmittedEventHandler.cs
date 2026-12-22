using Domain.Notification.ValueObjects;
using Domain.ProductQnA.Events;
using Domain.User.ValueObjects;
using Domain.User.Interfaces;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.ProductQnA.EventHandlers;

public sealed class QuestionSubmittedEventHandler(
    IUserRepository userRepository,
    INotificationService notificationService,
    IFeatureManager featureManager)
    : INotificationHandler<DomainEventNotification<QuestionSubmittedEvent>>
{
    public async Task Handle(
        DomainEventNotification<QuestionSubmittedEvent> notification,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ProductQnA))
            return;

        var evt = notification.DomainEvent;
        var adminIds = await userRepository.ListAdminUserIdsAsync(ct);
        foreach (var adminId in adminIds)
        {
            await notificationService.CreateNotificationAsync(
                UserId.From(adminId),
                "پرسش جدید محصول",
                $"پرسش جدیدی برای محصول ثبت شد: {evt.Body}",
                NotificationType.SystemAlert.Value,
                "/admin/product-questions",
                evt.QuestionId.Value,
                "ProductQuestion",
                ct);
        }
    }
}
